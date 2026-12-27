#pragma once

#include <windows.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mferror.h>
#include <ks.h>
#include <ksproxy.h>
#include <wrl/client.h>

#include <atomic>
#include <mutex>
#include <vector>

#include "SharedFrameReader.h"

extern std::atomic<long> g_dllRefCount;

namespace CamaraChanchanVCam
{
    using Microsoft::WRL::ComPtr;

    static constexpr GUID kClsidVideoInputDeviceCategory =
    { 0x860bb310, 0x5d01, 0x11d0,{ 0xbd, 0x3b, 0x00, 0xa0, 0xc9, 0x11, 0xce, 0x86 } };

    static constexpr GUID kPinNameVideoCapture =
    { 0xfb6c4281, 0x0353, 0x11d1,{ 0x90, 0x5f, 0x00, 0x00, 0xc0, 0xcc, 0x16, 0xba } };

    // Helper base que delega los 30 metodos de IMFAttributes a un objeto oficial de Media Foundation
    template <typename TInterface>
    class AttributesBase : public TInterface
    {
    protected:
        ComPtr<IMFAttributes> m_attrs;

        HRESULT InitAttributes(UINT32 initialSize = 8)
        {
            return MFCreateAttributes(&m_attrs, initialSize);
        }

    public:
        STDMETHODIMP GetItem(REFGUID guidKey, PROPVARIANT* pValue) override { return m_attrs->GetItem(guidKey, pValue); }
        STDMETHODIMP GetItemType(REFGUID guidKey, MF_ATTRIBUTE_TYPE* pType) override { return m_attrs->GetItemType(guidKey, pType); }
        STDMETHODIMP CompareItem(REFGUID guidKey, REFPROPVARIANT Value, BOOL* pbResult) override { return m_attrs->CompareItem(guidKey, Value, pbResult); }
        STDMETHODIMP Compare(IMFAttributes* pTheirs, MF_ATTRIBUTES_MATCH_TYPE MatchType, BOOL* pbResult) override { return m_attrs->Compare(pTheirs, MatchType, pbResult); }
        STDMETHODIMP GetUINT32(REFGUID guidKey, UINT32* punValue) override { return m_attrs->GetUINT32(guidKey, punValue); }
        STDMETHODIMP GetUINT64(REFGUID guidKey, UINT64* punValue) override { return m_attrs->GetUINT64(guidKey, punValue); }
        STDMETHODIMP GetDouble(REFGUID guidKey, double* pfValue) override { return m_attrs->GetDouble(guidKey, pfValue); }
        STDMETHODIMP GetGUID(REFGUID guidKey, GUID* pguidValue) override { return m_attrs->GetGUID(guidKey, pguidValue); }
        STDMETHODIMP GetStringLength(REFGUID guidKey, UINT32* pcchLength) override { return m_attrs->GetStringLength(guidKey, pcchLength); }
        STDMETHODIMP GetString(REFGUID guidKey, LPWSTR pwszValue, UINT32 cchBufSize, UINT32* pcchLength) override { return m_attrs->GetString(guidKey, pwszValue, cchBufSize, pcchLength); }
        STDMETHODIMP GetAllocatedString(REFGUID guidKey, LPWSTR* ppwszValue, UINT32* pcchLength) override { return m_attrs->GetAllocatedString(guidKey, ppwszValue, pcchLength); }
        STDMETHODIMP GetBlobSize(REFGUID guidKey, UINT32* pcbBlobSize) override { return m_attrs->GetBlobSize(guidKey, pcbBlobSize); }
        STDMETHODIMP GetBlob(REFGUID guidKey, UINT8* pBuf, UINT32 cbBufSize, UINT32* pcbBlobSize) override { return m_attrs->GetBlob(guidKey, pBuf, cbBufSize, pcbBlobSize); }
        STDMETHODIMP GetAllocatedBlob(REFGUID guidKey, UINT8** ppBuf, UINT32* pcbSize) override { return m_attrs->GetAllocatedBlob(guidKey, ppBuf, pcbSize); }
        STDMETHODIMP GetUnknown(REFGUID guidKey, REFIID riid, LPVOID* ppv) override { return m_attrs->GetUnknown(guidKey, riid, ppv); }
        STDMETHODIMP SetItem(REFGUID guidKey, REFPROPVARIANT Value) override { return m_attrs->SetItem(guidKey, Value); }
        STDMETHODIMP DeleteItem(REFGUID guidKey) override { return m_attrs->DeleteItem(guidKey); }
        STDMETHODIMP DeleteAllItems() override { return m_attrs->DeleteAllItems(); }
        STDMETHODIMP SetUINT32(REFGUID guidKey, UINT32 unValue) override { return m_attrs->SetUINT32(guidKey, unValue); }
        STDMETHODIMP SetUINT64(REFGUID guidKey, UINT64 unValue) override { return m_attrs->SetUINT64(guidKey, unValue); }
        STDMETHODIMP SetDouble(REFGUID guidKey, double fValue) override { return m_attrs->SetDouble(guidKey, fValue); }
        STDMETHODIMP SetGUID(REFGUID guidKey, REFGUID guidValue) override { return m_attrs->SetGUID(guidKey, guidValue); }
        STDMETHODIMP SetString(REFGUID guidKey, LPCWSTR wszValue) override { return m_attrs->SetString(guidKey, wszValue); }
        STDMETHODIMP SetBlob(REFGUID guidKey, const UINT8* pBuf, UINT32 cbBufSize) override { return m_attrs->SetBlob(guidKey, pBuf, cbBufSize); }
        STDMETHODIMP SetUnknown(REFGUID guidKey, IUnknown* pUnknown) override { return m_attrs->SetUnknown(guidKey, pUnknown); }
        STDMETHODIMP LockStore() override { return m_attrs->LockStore(); }
        STDMETHODIMP UnlockStore() override { return m_attrs->UnlockStore(); }
        STDMETHODIMP GetCount(UINT32* pcItems) override { return m_attrs->GetCount(pcItems); }
        STDMETHODIMP GetItemByIndex(UINT32 unIndex, GUID* pguidKey, PROPVARIANT* pValue) override { return m_attrs->GetItemByIndex(unIndex, pguidKey, pValue); }
        STDMETHODIMP CopyAllItems(IMFAttributes* pDest) override { return m_attrs->CopyAllItems(pDest); }
    };

    inline HRESULT CrearTipoVideoNv12(UINT32 ancho, UINT32 alto, UINT32 fps, IMFMediaType** ppType)
    {
        ComPtr<IMFMediaType> type;
        HRESULT hr = MFCreateMediaType(&type);
        if (FAILED(hr)) return hr;

        const UINT32 tamanoCuadro = ancho * alto * 3 / 2;
        const UINT64 bitrate = static_cast<UINT64>(tamanoCuadro) * 8 * fps;

        type->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video);
        type->SetGUID(MF_MT_SUBTYPE, MFVideoFormat_NV12);
        type->SetUINT32(MF_MT_INTERLACE_MODE, MFVideoInterlace_Progressive);
        type->SetUINT32(MF_MT_ALL_SAMPLES_INDEPENDENT, TRUE);
        type->SetUINT32(MF_MT_FIXED_SIZE_SAMPLES, TRUE);
        type->SetUINT32(MF_MT_SAMPLE_SIZE, tamanoCuadro);
        type->SetUINT32(MF_MT_DEFAULT_STRIDE, ancho);
        type->SetUINT32(MF_MT_AVG_BITRATE, static_cast<UINT32>(bitrate));
        MFSetAttributeSize(type.Get(), MF_MT_FRAME_SIZE, ancho, alto);
        MFSetAttributeRatio(type.Get(), MF_MT_FRAME_RATE, fps, 1);
        MFSetAttributeRatio(type.Get(), MF_MT_PIXEL_ASPECT_RATIO, 1, 1);

        *ppType = type.Detach();
        return S_OK;
    }

    class MediaSource;

    class MediaStream final : public IMFMediaStream2, public IKsControl
    {
    public:
        MediaStream() { ++g_dllRefCount; }
        ~MediaStream()
        {
            m_reader.Cerrar();
            --g_dllRefCount;
        }

        HRESULT Initialize(IMFMediaSource* source, IMFStreamDescriptor* descriptor)
        {
            m_source = source;
            m_descriptor = descriptor;

            HRESULT hr = MFCreateEventQueue(&m_eventQueue);
            if (FAILED(hr)) return hr;

            hr = MFCreateAttributes(&m_streamAttrs, 8);
            if (FAILED(hr)) return hr;

            m_streamAttrs->SetGUID(MF_DEVICESTREAM_STREAM_CATEGORY, kPinNameVideoCapture);
            m_streamAttrs->SetUINT32(MF_DEVICESTREAM_STREAM_ID, 0);
            m_streamAttrs->SetUINT32(MF_DEVICESTREAM_FRAMESERVER_SHARED, 1);
            m_streamAttrs->SetUINT32(MF_DEVICESTREAM_ATTRIBUTE_FRAMESOURCE_TYPES, 1); // MFFrameSourceTypes_Color
            return S_OK;
        }

        HRESULT GetStreamAttributes(IMFAttributes** ppAttrs)
        {
            if (!ppAttrs) return E_POINTER;
            *ppAttrs = m_streamAttrs.Get();
            if (*ppAttrs) (*ppAttrs)->AddRef();
            return S_OK;
        }

        HRESULT Start(const PROPVARIANT* pvarStartPosition)
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown) return MF_E_SHUTDOWN;

            m_state = MF_STREAM_STATE_RUNNING;
            m_ultimoCuadroMs = 0;

            PROPVARIANT empty{};
            PropVariantInit(&empty);
            return m_eventQueue->QueueEventParamVar(
                MEStreamStarted,
                GUID_NULL,
                S_OK,
                pvarStartPosition ? pvarStartPosition : &empty);
        }

        HRESULT Stop()
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown) return MF_E_SHUTDOWN;

            m_state = MF_STREAM_STATE_STOPPED;
            return m_eventQueue->QueueEventParamVar(MEStreamStopped, GUID_NULL, S_OK, nullptr);
        }

        HRESULT Shutdown()
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown) return S_OK;

            m_shutdown = true;
            m_state = MF_STREAM_STATE_STOPPED;
            m_reader.Cerrar();
            if (m_eventQueue) m_eventQueue->Shutdown();
            m_source.Reset();
            return S_OK;
        }

        // IUnknown
        STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override
        {
            if (!ppv) return E_POINTER;
            if (riid == IID_IUnknown || riid == IID_IMFMediaEventGenerator ||
                riid == IID_IMFMediaStream || riid == IID_IMFMediaStream2)
            {
                *ppv = static_cast<IMFMediaStream2*>(this);
            }
            else if (riid == __uuidof(IKsControl))
            {
                *ppv = static_cast<IKsControl*>(this);
            }
            else
            {
                *ppv = nullptr;
                return E_NOINTERFACE;
            }
            AddRef();
            return S_OK;
        }

        STDMETHODIMP_(ULONG) AddRef() override { return static_cast<ULONG>(++m_refCount); }

        STDMETHODIMP_(ULONG) Release() override
        {
            const long count = --m_refCount;
            if (count == 0) delete this;
            return static_cast<ULONG>(count);
        }

        // IMFMediaEventGenerator (sin retener m_mutex en GetEvent bloqueante)
        STDMETHODIMP GetEvent(DWORD dwFlags, IMFMediaEvent** ppEvent) override
        {
            ComPtr<IMFMediaEventQueue> queue;
            {
                std::lock_guard<std::mutex> lock(m_mutex);
                if (m_shutdown) return MF_E_SHUTDOWN;
                queue = m_eventQueue;
            }
            return queue->GetEvent(dwFlags, ppEvent);
        }

        STDMETHODIMP BeginGetEvent(IMFAsyncCallback* pCallback, IUnknown* punkState) override
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown) return MF_E_SHUTDOWN;
            return m_eventQueue->BeginGetEvent(pCallback, punkState);
        }

        STDMETHODIMP EndGetEvent(IMFAsyncResult* pResult, IMFMediaEvent** ppEvent) override
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown) return MF_E_SHUTDOWN;
            return m_eventQueue->EndGetEvent(pResult, ppEvent);
        }

        STDMETHODIMP QueueEvent(MediaEventType met, REFGUID guidExtendedType, HRESULT hrStatus, const PROPVARIANT* pvValue) override
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown) return MF_E_SHUTDOWN;
            return m_eventQueue->QueueEventParamVar(met, guidExtendedType, hrStatus, pvValue);
        }

        // IMFMediaStream
        STDMETHODIMP GetMediaSource(IMFMediaSource** ppMediaSource) override
        {
            if (!ppMediaSource) return E_POINTER;
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown || !m_source) return MF_E_SHUTDOWN;
            *ppMediaSource = m_source.Get();
            (*ppMediaSource)->AddRef();
            return S_OK;
        }

        STDMETHODIMP GetStreamDescriptor(IMFStreamDescriptor** ppStreamDescriptor) override
        {
            if (!ppStreamDescriptor) return E_POINTER;
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown || !m_descriptor) return MF_E_SHUTDOWN;
            *ppStreamDescriptor = m_descriptor.Get();
            (*ppStreamDescriptor)->AddRef();
            return S_OK;
        }

        STDMETHODIMP RequestSample(IUnknown* pToken) override
        {
            // Ritmo estable de 30 FPS sin bloquear Stop/Shutdown
            ULONGLONG esperarMs = 0;
            {
                std::lock_guard<std::mutex> lock(m_mutex);
                if (m_shutdown) return MF_E_SHUTDOWN;
                if (m_state != MF_STREAM_STATE_RUNNING) return MF_E_INVALIDREQUEST;

                const ULONGLONG ahora = GetTickCount64();
                if (m_ultimoCuadroMs != 0 && (ahora - m_ultimoCuadroMs) < 33)
                {
                    esperarMs = 33 - (ahora - m_ultimoCuadroMs);
                }
            }

            if (esperarMs > 0)
            {
                Sleep(static_cast<DWORD>(esperarMs));
            }

            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown) return MF_E_SHUTDOWN;
            if (m_state != MF_STREAM_STATE_RUNNING) return MF_E_INVALIDREQUEST;

            m_ultimoCuadroMs = GetTickCount64();

            UINT32 ancho = 1920;
            UINT32 alto = 1080;
            ComPtr<IMFMediaTypeHandler> handler;
            ComPtr<IMFMediaType> tipoActual;
            if (SUCCEEDED(m_descriptor->GetMediaTypeHandler(&handler)) &&
                SUCCEEDED(handler->GetCurrentMediaType(&tipoActual)))
            {
                MFGetAttributeSize(tipoActual.Get(), MF_MT_FRAME_SIZE, &ancho, &alto);
            }

            const DWORD tamanoNv12 = static_cast<DWORD>(ancho * alto * 3 / 2);

            ComPtr<IMFSample> sample;
            HRESULT hr = MFCreateSample(&sample);
            if (FAILED(hr)) return hr;

            ComPtr<IMFMediaBuffer> buffer;
            hr = MFCreateMemoryBuffer(tamanoNv12, &buffer);
            if (FAILED(hr)) return hr;

            BYTE* data = nullptr;
            hr = buffer->Lock(&data, nullptr, nullptr);
            if (FAILED(hr)) return hr;

            m_reader.LeerComoNv12(data, static_cast<int>(ancho), static_cast<int>(alto));

            buffer->Unlock();
            buffer->SetCurrentLength(tamanoNv12);

            sample->AddBuffer(buffer.Get());
            sample->SetSampleTime(MFGetSystemTime());
            sample->SetSampleDuration(333333); // ~30 FPS (unidades de 100 ns)

            if (pToken)
            {
                sample->SetUnknown(MFSampleExtension_Token, pToken);
            }

            return m_eventQueue->QueueEventParamUnk(MEMediaSample, GUID_NULL, S_OK, sample.Get());
        }

        // IMFMediaStream2
        STDMETHODIMP SetStreamState(MF_STREAM_STATE value) override
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown) return MF_E_SHUTDOWN;
            if (m_state == value) return S_OK;

            m_state = value;
            PROPVARIANT empty{};
            PropVariantInit(&empty);

            switch (value)
            {
            case MF_STREAM_STATE_RUNNING:
                m_ultimoCuadroMs = 0;
                return m_eventQueue->QueueEventParamVar(MEStreamStarted, GUID_NULL, S_OK, &empty);
            case MF_STREAM_STATE_PAUSED:
                return m_eventQueue->QueueEventParamVar(MEStreamPaused, GUID_NULL, S_OK, &empty);
            case MF_STREAM_STATE_STOPPED:
                return m_eventQueue->QueueEventParamVar(MEStreamStopped, GUID_NULL, S_OK, nullptr);
            default:
                return E_INVALIDARG;
            }
        }

        STDMETHODIMP GetStreamState(MF_STREAM_STATE* value) override
        {
            if (!value) return E_POINTER;
            std::lock_guard<std::mutex> lock(m_mutex);
            *value = m_state;
            return S_OK;
        }

        // IKsControl
        STDMETHODIMP KsProperty(PKSPROPERTY, ULONG, LPVOID, ULONG, ULONG* BytesReturned) override
        {
            if (BytesReturned) *BytesReturned = 0;
            return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND);
        }

        STDMETHODIMP KsMethod(PKSMETHOD, ULONG, LPVOID, ULONG, ULONG* BytesReturned) override
        {
            if (BytesReturned) *BytesReturned = 0;
            return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND);
        }

        STDMETHODIMP KsEvent(PKSEVENT, ULONG, LPVOID, ULONG, ULONG* BytesReturned) override
        {
            if (BytesReturned) *BytesReturned = 0;
            return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND);
        }

    private:
        std::atomic<long> m_refCount{ 1 };
        std::mutex m_mutex;
        ComPtr<IMFMediaSource> m_source;
        ComPtr<IMFStreamDescriptor> m_descriptor;
        ComPtr<IMFMediaEventQueue> m_eventQueue;
        ComPtr<IMFAttributes> m_streamAttrs;
        SharedFrameReader m_reader;
        MF_STREAM_STATE m_state = MF_STREAM_STATE_STOPPED;
        ULONGLONG m_ultimoCuadroMs = 0;
        bool m_shutdown = false;
    };

    class MediaSource final : public IMFMediaSourceEx, public IMFGetService, public IKsControl
    {
    public:
        MediaSource() { ++g_dllRefCount; }
        ~MediaSource() { --g_dllRefCount; }

        HRESULT Initialize(IMFAttributes* activatorAttrs)
        {
            HRESULT hr = MFCreateEventQueue(&m_eventQueue);
            if (FAILED(hr)) return hr;

            hr = MFCreateAttributes(&m_sourceAttrs, 12);
            if (FAILED(hr)) return hr;

            m_sourceAttrs->SetGUID(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE, MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID);
            m_sourceAttrs->SetGUID(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_CATEGORY, kClsidVideoInputDeviceCategory);
            m_sourceAttrs->SetString(MF_DEVSOURCE_ATTRIBUTE_FRIENDLY_NAME, L"C\x00E1mara Chanchan Virtual");

            // Copiar enlace simbolico inyectado por Windows Camera Frame Server
            if (activatorAttrs)
            {
                LPWSTR symLink = nullptr;
                UINT32 len = 0;
                if (SUCCEEDED(activatorAttrs->GetAllocatedString(
                    MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK, &symLink, &len)) && symLink)
                {
                    m_sourceAttrs->SetString(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK, symLink);
                    CoTaskMemFree(symLink);
                }
            }

            // Exponer 1080p y 720p a 30 FPS en NV12 (universal para Zoom, Teams, Meet, OBS y Camara)
            ComPtr<IMFMediaType> tipo1080;
            ComPtr<IMFMediaType> tipo720;
            hr = CrearTipoVideoNv12(1920, 1080, 30, &tipo1080);
            if (FAILED(hr)) return hr;
            hr = CrearTipoVideoNv12(1280, 720, 30, &tipo720);
            if (FAILED(hr)) return hr;

            IMFMediaType* tipos[2] = { tipo1080.Get(), tipo720.Get() };
            ComPtr<IMFStreamDescriptor> streamDesc;
            hr = MFCreateStreamDescriptor(0, 2, tipos, &streamDesc);
            if (FAILED(hr)) return hr;

            streamDesc->SetGUID(MF_DEVICESTREAM_STREAM_CATEGORY, kPinNameVideoCapture);
            streamDesc->SetUINT32(MF_DEVICESTREAM_STREAM_ID, 0);
            streamDesc->SetUINT32(MF_DEVICESTREAM_FRAMESERVER_SHARED, 1);
            streamDesc->SetUINT32(MF_DEVICESTREAM_ATTRIBUTE_FRAMESOURCE_TYPES, 1);

            ComPtr<IMFMediaTypeHandler> handler;
            hr = streamDesc->GetMediaTypeHandler(&handler);
            if (FAILED(hr)) return hr;
            hr = handler->SetCurrentMediaType(tipo1080.Get());
            if (FAILED(hr)) return hr;

            IMFStreamDescriptor* descArray[1] = { streamDesc.Get() };
            hr = MFCreatePresentationDescriptor(1, descArray, &m_presentationDesc);
            if (FAILED(hr)) return hr;
            hr = m_presentationDesc->SelectStream(0);
            if (FAILED(hr)) return hr;

            m_stream.Attach(new MediaStream());
            return m_stream->Initialize(this, streamDesc.Get());
        }

        // IUnknown
        STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override
        {
            if (!ppv) return E_POINTER;
            if (riid == IID_IUnknown || riid == IID_IMFMediaEventGenerator ||
                riid == IID_IMFMediaSource || riid == IID_IMFMediaSourceEx)
            {
                *ppv = static_cast<IMFMediaSourceEx*>(this);
            }
            else if (riid == IID_IMFGetService)
            {
                *ppv = static_cast<IMFGetService*>(this);
            }
            else if (riid == __uuidof(IKsControl))
            {
                *ppv = static_cast<IKsControl*>(this);
            }
            else
            {
                *ppv = nullptr;
                return E_NOINTERFACE;
            }
            AddRef();
            return S_OK;
        }

        STDMETHODIMP_(ULONG) AddRef() override { return static_cast<ULONG>(++m_refCount); }

        STDMETHODIMP_(ULONG) Release() override
        {
            const long count = --m_refCount;
            if (count == 0) delete this;
            return static_cast<ULONG>(count);
        }

        // IMFMediaEventGenerator
        STDMETHODIMP GetEvent(DWORD dwFlags, IMFMediaEvent** ppEvent) override
        {
            ComPtr<IMFMediaEventQueue> queue;
            {
                std::lock_guard<std::mutex> lock(m_mutex);
                if (m_shutdown) return MF_E_SHUTDOWN;
                queue = m_eventQueue;
            }
            return queue->GetEvent(dwFlags, ppEvent);
        }

        STDMETHODIMP BeginGetEvent(IMFAsyncCallback* pCallback, IUnknown* punkState) override
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown) return MF_E_SHUTDOWN;
            return m_eventQueue->BeginGetEvent(pCallback, punkState);
        }

        STDMETHODIMP EndGetEvent(IMFAsyncResult* pResult, IMFMediaEvent** ppEvent) override
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown) return MF_E_SHUTDOWN;
            return m_eventQueue->EndGetEvent(pResult, ppEvent);
        }

        STDMETHODIMP QueueEvent(MediaEventType met, REFGUID guidExtendedType, HRESULT hrStatus, const PROPVARIANT* pvValue) override
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown) return MF_E_SHUTDOWN;
            return m_eventQueue->QueueEventParamVar(met, guidExtendedType, hrStatus, pvValue);
        }

        // IMFMediaSource
        STDMETHODIMP GetCharacteristics(DWORD* pdwCharacteristics) override
        {
            if (!pdwCharacteristics) return E_POINTER;
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown) return MF_E_SHUTDOWN;
            *pdwCharacteristics = MFMEDIASOURCE_IS_LIVE;
            return S_OK;
        }

        STDMETHODIMP CreatePresentationDescriptor(IMFPresentationDescriptor** ppPresentationDescriptor) override
        {
            if (!ppPresentationDescriptor) return E_POINTER;
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown || !m_presentationDesc) return MF_E_SHUTDOWN;
            return m_presentationDesc->Clone(ppPresentationDescriptor);
        }

        STDMETHODIMP Start(
            IMFPresentationDescriptor* pPresentationDescriptor,
            const GUID* pguidTimeFormat,
            const PROPVARIANT* pvarStartPosition) override
        {
            if (pguidTimeFormat && *pguidTimeFormat != GUID_NULL)
                return MF_E_UNSUPPORTED_TIME_FORMAT;

            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown) return MF_E_SHUTDOWN;

            PROPVARIANT empty{};
            PropVariantInit(&empty);
            const PROPVARIANT* pos = pvarStartPosition ? pvarStartPosition : &empty;

            const MediaEventType eventoStream = m_streamAnunciado ? MEUpdatedStream : MENewStream;
            m_streamAnunciado = true;

            HRESULT hr = m_eventQueue->QueueEventParamUnk(
                eventoStream,
                GUID_NULL,
                S_OK,
                static_cast<IMFMediaStream2*>(m_stream.Get()));
            if (FAILED(hr)) return hr;

            hr = m_eventQueue->QueueEventParamVar(MESourceStarted, GUID_NULL, S_OK, pos);
            if (FAILED(hr)) return hr;

            return m_stream->Start(pos);
        }

        STDMETHODIMP Stop() override
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown) return MF_E_SHUTDOWN;

            if (m_stream) m_stream->Stop();
            return m_eventQueue->QueueEventParamVar(MESourceStopped, GUID_NULL, S_OK, nullptr);
        }

        STDMETHODIMP Pause() override { return MF_E_INVALID_STATE_TRANSITION; }

        STDMETHODIMP Shutdown() override
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown) return S_OK;

            m_shutdown = true;
            if (m_stream) m_stream->Shutdown();
            if (m_eventQueue) m_eventQueue->Shutdown();
            return S_OK;
        }

        // IMFMediaSourceEx
        STDMETHODIMP GetSourceAttributes(IMFAttributes** ppAttributes) override
        {
            if (!ppAttributes) return E_POINTER;
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown) return MF_E_SHUTDOWN;
            *ppAttributes = m_sourceAttrs.Get();
            (*ppAttributes)->AddRef();
            return S_OK;
        }

        STDMETHODIMP GetStreamAttributes(DWORD dwStreamIdentifier, IMFAttributes** ppAttributes) override
        {
            if (!ppAttributes) return E_POINTER;
            if (dwStreamIdentifier != 0) return MF_E_INVALIDSTREAMNUMBER;
            std::lock_guard<std::mutex> lock(m_mutex);
            if (m_shutdown || !m_stream) return MF_E_SHUTDOWN;
            return m_stream->GetStreamAttributes(ppAttributes);
        }

        STDMETHODIMP SetD3DManager(IUnknown*) override { return S_OK; }

        // IMFGetService
        STDMETHODIMP GetService(REFGUID, REFIID, LPVOID* ppvObject) override
        {
            if (ppvObject) *ppvObject = nullptr;
            return MF_E_UNSUPPORTED_SERVICE;
        }

        // IKsControl
        STDMETHODIMP KsProperty(PKSPROPERTY, ULONG, LPVOID, ULONG, ULONG* BytesReturned) override
        {
            if (BytesReturned) *BytesReturned = 0;
            return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND);
        }

        STDMETHODIMP KsMethod(PKSMETHOD, ULONG, LPVOID, ULONG, ULONG* BytesReturned) override
        {
            if (BytesReturned) *BytesReturned = 0;
            return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND);
        }

        STDMETHODIMP KsEvent(PKSEVENT, ULONG, LPVOID, ULONG, ULONG* BytesReturned) override
        {
            if (BytesReturned) *BytesReturned = 0;
            return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND);
        }

    private:
        std::atomic<long> m_refCount{ 1 };
        std::mutex m_mutex;
        ComPtr<IMFMediaEventQueue> m_eventQueue;
        ComPtr<IMFAttributes> m_sourceAttrs;
        ComPtr<IMFPresentationDescriptor> m_presentationDesc;
        ComPtr<MediaStream> m_stream;
        bool m_streamAnunciado = false;
        bool m_shutdown = false;
    };

    class Activator final : public AttributesBase<IMFActivate>
    {
    public:
        Activator() { ++g_dllRefCount; }
        ~Activator() { --g_dllRefCount; }

        HRESULT Initialize() { return InitAttributes(12); }

        STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override
        {
            if (!ppv) return E_POINTER;
            if (riid == IID_IUnknown || riid == IID_IMFAttributes || riid == IID_IMFActivate)
            {
                *ppv = static_cast<IMFActivate*>(this);
                AddRef();
                return S_OK;
            }
            *ppv = nullptr;
            return E_NOINTERFACE;
        }

        STDMETHODIMP_(ULONG) AddRef() override { return static_cast<ULONG>(++m_refCount); }

        STDMETHODIMP_(ULONG) Release() override
        {
            const long count = --m_refCount;
            if (count == 0) delete this;
            return static_cast<ULONG>(count);
        }

        STDMETHODIMP ActivateObject(REFIID riid, void** ppv) override
        {
            if (!ppv) return E_POINTER;
            *ppv = nullptr;

            ComPtr<MediaSource> source;
            source.Attach(new MediaSource());
            HRESULT hr = source->Initialize(this);
            if (FAILED(hr)) return hr;

            return source->QueryInterface(riid, ppv);
        }

        STDMETHODIMP ShutdownObject() override { return S_OK; }
        STDMETHODIMP DetachObject() override { return S_OK; }

    private:
        std::atomic<long> m_refCount{ 1 };
    };
}