#include <windows.h>
#include <mfapi.h>
#include <mfvirtualcamera.h>
#include <wrl/client.h>

#include <atomic>
#include <string>

#include "VirtualCameraSource.h"
#pragma comment(lib, "mfplat.lib")
#pragma comment(lib, "mfuuid.lib")
#pragma comment(lib, "mf.lib")
#pragma comment(lib, "mfsensorgroup.lib")
#pragma comment(lib, "ole32.lib")
#pragma comment(lib, "advapi32.lib")
#pragma comment(lib, "shell32.lib")

std::atomic<long> g_dllRefCount{ 0 };
static HMODULE g_hModule = nullptr;

// Debe coincidir exactamente con ProtocoloCamaraVirtual.ClsidProveedorVirtual en C#
static constexpr GUID kClsidCamaraChanchanVirtual =
{ 0x7c3a9e41, 0x5b2d, 0x4f8a,{ 0x9c, 0x1e, 0x8d, 0x6b, 0x4a, 0x2f, 0x01, 0x99 } };

static constexpr wchar_t kClsidString[] = L"{7C3A9E41-5B2D-4F8A-9C1E-8D6B4A2F0199}";

using Microsoft::WRL::ComPtr;

class ClassFactory final : public IClassFactory
{
public:
    ClassFactory() { ++g_dllRefCount; }
    ~ClassFactory() { --g_dllRefCount; }

    STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override
    {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == IID_IClassFactory)
        {
            *ppv = static_cast<IClassFactory*>(this);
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

    STDMETHODIMP CreateInstance(IUnknown* pUnkOuter, REFIID riid, void** ppvObject) override
    {
        if (!ppvObject) return E_POINTER;
        *ppvObject = nullptr;
        if (pUnkOuter) return CLASS_E_NOAGGREGATION;

        ComPtr<CamaraChanchanVCam::Activator> activator;
        activator.Attach(new CamaraChanchanVCam::Activator());
        HRESULT hr = activator->Initialize();
        if (FAILED(hr)) return hr;

        return activator->QueryInterface(riid, ppvObject);
    }

    STDMETHODIMP LockServer(BOOL fLock) override
    {
        if (fLock) ++g_dllRefCount;
        else --g_dllRefCount;
        return S_OK;
    }

private:
    std::atomic<long> m_refCount{ 1 };
};

BOOL APIENTRY DllMain(HMODULE hModule, DWORD ul_reason_for_call, LPVOID)
{
    if (ul_reason_for_call == DLL_PROCESS_ATTACH)
    {
        g_hModule = hModule;
        DisableThreadLibraryCalls(hModule);
    }
    return TRUE;
}

_Use_decl_annotations_
STDAPI DllCanUnloadNow()
{
    return g_dllRefCount.load() == 0 ? S_OK : S_FALSE;
}

_Use_decl_annotations_
STDAPI DllGetClassObject(REFCLSID rclsid, REFIID riid, LPVOID* ppv)
{
    if (!ppv) return E_POINTER;
    *ppv = nullptr;

    if (rclsid != kClsidCamaraChanchanVirtual)
        return CLASS_E_CLASSNOTAVAILABLE;

    ComPtr<ClassFactory> factory;
    factory.Attach(new ClassFactory());
    return factory->QueryInterface(riid, ppv);
}

static HRESULT EscribirValorRegistro(HKEY hRoot, const wchar_t* subKey, const wchar_t* nombre, const wchar_t* valor)
{
    HKEY hKey = nullptr;
    LONG status = RegCreateKeyExW(hRoot, subKey, 0, nullptr, 0, KEY_WRITE, nullptr, &hKey, nullptr);
    if (status != ERROR_SUCCESS) return HRESULT_FROM_WIN32(status);

    const DWORD bytes = static_cast<DWORD>((wcslen(valor) + 1) * sizeof(wchar_t));
    status = RegSetValueExW(hKey, nombre, 0, REG_SZ, reinterpret_cast<const BYTE*>(valor), bytes);
    RegCloseKey(hKey);
    return HRESULT_FROM_WIN32(status);
}

STDAPI DllRegisterServer()
{
    wchar_t rutaDll[MAX_PATH]{};
    if (GetModuleFileNameW(g_hModule, rutaDll, MAX_PATH) == 0)
        return HRESULT_FROM_WIN32(GetLastError());

    const std::wstring clsidKey = std::wstring(L"CLSID\\") + kClsidString;
    const std::wstring inprocKey = clsidKey + L"\\InprocServer32";

    HRESULT hr = EscribirValorRegistro(HKEY_CLASSES_ROOT, clsidKey.c_str(), nullptr, L"Camara Chanchan Virtual Source");
    if (FAILED(hr)) return hr;

    hr = EscribirValorRegistro(HKEY_CLASSES_ROOT, inprocKey.c_str(), nullptr, rutaDll);
    if (FAILED(hr)) return hr;

    return EscribirValorRegistro(HKEY_CLASSES_ROOT, inprocKey.c_str(), L"ThreadingModel", L"Both");
}

STDAPI DllUnregisterServer()
{
    const std::wstring clsidKey = std::wstring(L"CLSID\\") + kClsidString;
    const LONG status = RegDeleteTreeW(HKEY_CLASSES_ROOT, clsidKey.c_str());
    return (status == ERROR_SUCCESS || status == ERROR_FILE_NOT_FOUND)
        ? S_OK
        : HRESULT_FROM_WIN32(status);
}

// =========================================================================
// Puentes planos C invocados desde C# (SalidaCamaraVirtualWindows.cs)
// =========================================================================

struct VCamSession
{
    ComPtr<IMFVirtualCamera> camera;
    bool mfStarted = false;
};

extern "C" HRESULT __stdcall VCam_StartVirtualCamera(const wchar_t* friendlyName, void** outHandle)
{
    if (!outHandle) return E_POINTER;
    *outHandle = nullptr;

    const wchar_t* nombre = (friendlyName && friendlyName[0] != L'\0')
        ? friendlyName
        : L"C\x00E1mara Chanchan Virtual";

    auto* session = new VCamSession();
    HRESULT hr = MFStartup(MF_VERSION, MFSTARTUP_LITE);
    if (FAILED(hr))
    {
        delete session;
        return hr;
    }
    session->mfStarted = true;

    hr = MFCreateVirtualCamera(
        MFVirtualCameraType_SoftwareCameraSource,
        MFVirtualCameraLifetime_Session,
        MFVirtualCameraAccess_CurrentUser,
        nombre,
        kClsidString,
        nullptr,
        0,
        &session->camera);

    if (FAILED(hr))
    {
        MFShutdown();
        delete session;
        return hr;
    }

    hr = session->camera->Start(nullptr);
    if (FAILED(hr))
    {
        session->camera->Remove();
        session->camera.Reset();
        MFShutdown();
        delete session;
        return hr;
    }

    *outHandle = session;
    return S_OK;
}

extern "C" void __stdcall VCam_StopVirtualCamera(void* handle)
{
    if (!handle) return;

    auto* session = static_cast<VCamSession*>(handle);
    if (session->camera)
    {
        session->camera->Stop();
        session->camera->Remove();
        session->camera.Reset();
    }
    if (session->mfStarted)
    {
        MFShutdown();
    }
    delete session;
}