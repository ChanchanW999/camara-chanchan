#pragma once

#include <windows.h>
#include <shlobj.h>
#include <algorithm>
#include <cstddef>
#include <cstdint>
#include <cstring>
#include <string>

namespace CamaraChanchanVCam
{
    constexpr uint32_t kMagic = 0x43435643u; // "CCVC"
    constexpr int32_t kVersionProtocolo = 1;
    constexpr int32_t kAnchoMaximo = 1920;
    constexpr int32_t kAltoMaximo = 1080;
    constexpr size_t kTamanoCabecera = 64;
    constexpr size_t kTamanoSlot = static_cast<size_t>(kAnchoMaximo) * kAltoMaximo * 4;
    constexpr size_t kTamanoTotal = kTamanoCabecera + (kTamanoSlot * 2);

    struct CabeceraCompartida
    {
        uint32_t magic;
        int32_t version;
        int32_t estado;
        int32_t slotActivo;
        int32_t ancho;
        int32_t alto;
        int32_t strideBgra;
        int32_t reservado;
        int64_t numeroCuadro;
        int64_t marcaTiempoMs;
        uint8_t relleno[16];
    };

    static_assert(sizeof(CabeceraCompartida) == kTamanoCabecera, "La cabecera debe medir exactamente 64 bytes.");
    static_assert(offsetof(CabeceraCompartida, slotActivo) == 12, "Offset slotActivo invalido.");
    static_assert(offsetof(CabeceraCompartida, numeroCuadro) == 32, "Offset numeroCuadro invalido.");

    class SharedFrameReader
    {
    public:
        SharedFrameReader() = default;
        ~SharedFrameReader() { Cerrar(); }

        SharedFrameReader(const SharedFrameReader&) = delete;
        SharedFrameReader& operator=(const SharedFrameReader&) = delete;

        void Cerrar()
        {
            if (m_vista)
            {
                UnmapViewOfFile(m_vista);
                m_vista = nullptr;
            }
            if (m_mapping)
            {
                CloseHandle(m_mapping);
                m_mapping = nullptr;
            }
            if (m_archivo != INVALID_HANDLE_VALUE)
            {
                CloseHandle(m_archivo);
                m_archivo = INVALID_HANDLE_VALUE;
            }
        }

        void LeerComoNv12(uint8_t* dstNv12, int dstW, int dstH)
        {
            if (!dstNv12 || dstW <= 0 || dstH <= 0)
                return;

            if (!m_vista)
            {
                const ULONGLONG ahora = GetTickCount64();
                if (ahora - m_ultimoIntentoMs >= 500)
                {
                    m_ultimoIntentoMs = ahora;
                    IntentarAbrir();
                }
            }

            if (!m_vista)
            {
                RellenarEnEspera(dstNv12, dstW, dstH);
                return;
            }

            const auto* cab = reinterpret_cast<const volatile CabeceraCompartida*>(m_vista);
            const uint32_t magic = cab->magic;
            const int32_t version = cab->version;
            const int32_t estado = cab->estado;
            const int32_t slot = cab->slotActivo;
            const int32_t srcW = cab->ancho;
            const int32_t srcH = cab->alto;
            const int32_t srcStride = cab->strideBgra;

            MemoryBarrier();

            if (magic != kMagic ||
                version != kVersionProtocolo ||
                estado != 1 ||
                srcW <= 0 || srcH <= 0 ||
                srcW > kAnchoMaximo || srcH > kAltoMaximo ||
                srcStride < srcW * 4)
            {
                RellenarEnEspera(dstNv12, dstW, dstH);
                return;
            }

            const size_t offsetSlot = kTamanoCabecera + (slot == 1 ? kTamanoSlot : 0);
            const auto* srcBase = reinterpret_cast<const uint8_t*>(m_vista) + offsetSlot;

            ConvertirBgraANv12(srcBase, srcW, srcH, srcStride, dstNv12, dstW, dstH);
        }

    private:
        HANDLE m_archivo = INVALID_HANDLE_VALUE;
        HANDLE m_mapping = nullptr;
        const void* m_vista = nullptr;
        ULONGLONG m_ultimoIntentoMs = 0;

        static std::wstring ObtenerRutaArchivoCompartido()
        {
            PWSTR rawPath = nullptr;
            std::wstring ruta;
            if (SUCCEEDED(SHGetKnownFolderPath(FOLDERID_ProgramData, 0, nullptr, &rawPath)) && rawPath)
            {
                ruta = rawPath;
                CoTaskMemFree(rawPath);
            }
            else
            {
                ruta = L"C:\\ProgramData";
            }

            ruta += L"\\CamaraChanchan\\vcam_frame.shm";
            return ruta;
        }

        void IntentarAbrir()
        {
            Cerrar();

            const std::wstring ruta = ObtenerRutaArchivoCompartido();
            m_archivo = CreateFileW(
                ruta.c_str(),
                GENERIC_READ,
                FILE_SHARE_READ | FILE_SHARE_WRITE,
                nullptr,
                OPEN_EXISTING,
                FILE_ATTRIBUTE_NORMAL,
                nullptr);

            if (m_archivo == INVALID_HANDLE_VALUE)
                return;

            LARGE_INTEGER tamano{};
            if (!GetFileSizeEx(m_archivo, &tamano) || static_cast<size_t>(tamano.QuadPart) < kTamanoTotal)
            {
                Cerrar();
                return;
            }

            m_mapping = CreateFileMappingW(m_archivo, nullptr, PAGE_READONLY, 0, 0, nullptr);
            if (!m_mapping)
            {
                Cerrar();
                return;
            }

            m_vista = MapViewOfFile(m_mapping, FILE_MAP_READ, 0, 0, kTamanoTotal);
            if (!m_vista)
            {
                Cerrar();
            }
        }

        static inline uint8_t ClampByte(int v)
        {
            return static_cast<uint8_t>(v < 0 ? 0 : (v > 255 ? 255 : v));
        }

        static void RellenarEnEspera(uint8_t* dstNv12, int w, int h)
        {
            // Fondo oscuro neutro (Studio Dark) cuando la camara fisica esta detenida
            const size_t ySize = static_cast<size_t>(w) * h;
            const size_t uvSize = ySize / 2;
            std::memset(dstNv12, 20, ySize);
            std::memset(dstNv12 + ySize, 128, uvSize);
        }

        static void ConvertirBgraANv12(
            const uint8_t* src,
            int srcW,
            int srcH,
            int srcStride,
            uint8_t* dstNv12,
            int dstW,
            int dstH)
        {
            uint8_t* yPlane = dstNv12;
            uint8_t* uvPlane = dstNv12 + (static_cast<size_t>(dstW) * dstH);

            for (int y = 0; y < dstH; ++y)
            {
                const int sy = (y * srcH) / dstH;
                const uint8_t* srcRow = src + (static_cast<size_t>(sy) * srcStride);
                uint8_t* yRow = yPlane + (static_cast<size_t>(y) * dstW);
                const bool esFilaPar = ((y & 1) == 0);
                uint8_t* uvRow = esFilaPar ? (uvPlane + (static_cast<size_t>(y / 2) * dstW)) : nullptr;

                for (int x = 0; x < dstW; ++x)
                {
                    const int sx = (x * srcW) / dstW;
                    const uint8_t* px = srcRow + (static_cast<size_t>(sx) * 4);
                    const int b = px[0];
                    const int g = px[1];
                    const int r = px[2];

                    const int yVal = ((66 * r + 129 * g + 25 * b + 128) >> 8) + 16;
                    yRow[x] = ClampByte(yVal);

                    if (esFilaPar && ((x & 1) == 0))
                    {
                        const int uVal = ((-38 * r - 74 * g + 112 * b + 128) >> 8) + 128;
                        const int vVal = ((112 * r - 94 * g - 18 * b + 128) >> 8) + 128;
                        uvRow[x] = ClampByte(uVal);
                        uvRow[x + 1] = ClampByte(vVal);
                    }
                }
            }
        }
    };
}