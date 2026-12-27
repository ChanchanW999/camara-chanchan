using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using CamaraChanchan.Core.Contracts;
using CamaraChanchan.Core.Enums;
using CamaraChanchan.Core.Models;

namespace CamaraChanchan.Video.VirtualCamera;

public sealed class SalidaCamaraVirtualWindows : ISalidaCamaraVirtual
{
    private static readonly IntPtr HkeyClassesRoot = new(unchecked((int)0x80000000));
    private const uint RrfRtRegSz = 0x00000002;

    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Unicode)]
    private delegate int StartVirtualCameraDelegate(string friendlyName, out IntPtr handle);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void StopVirtualCameraDelegate(IntPtr handle);

    private readonly Lock _lock = new();

    private FileStream? _archivoStream;
    private MemoryMappedFile? _mmf;
    private MemoryMappedViewAccessor? _accessor;
    private byte[] _bufferBgra = [];
    private int _slotActual;
    private long _cuadrosPublicados;

    private IntPtr _vcamDllHandle;
    private IntPtr _vcamSessionHandle;
    private StopVirtualCameraDelegate? _stopVirtualCamera;
    private bool _disposed;

    public EstadoCamaraVirtual EstadoActual { get; private set; } = EstadoCamaraVirtual.Detenida;
    public bool EstaActiva => EstadoActual is EstadoCamaraVirtual.Activa or EstadoCamaraVirtual.PuenteSinProveedor;
    public long CuadrosPublicados => Volatile.Read(ref _cuadrosPublicados);

    public event Action<EstadoCamaraVirtual, string>? EstadoCambiado;

    public bool Iniciar()
    {
        lock (_lock)
        {
            if (_disposed)
                return false;

            if (EstaActiva)
                return true;

            try
            {
                InicializarMemoriaCompartida();
            }
            catch (Exception ex)
            {
                LiberarMemoriaCompartida();
                CambiarEstado(EstadoCamaraVirtual.Error, $"No se pudo crear el puente de memoria: {ex.Message}");
                return false;
            }

            _slotActual = 0;
            Volatile.Write(ref _cuadrosPublicados, 0);

            var rutaDll = ObtenerRutaProveedorComRegistrado();
            if (string.IsNullOrWhiteSpace(rutaDll) || !File.Exists(rutaDll))
            {
                CambiarEstado(
                    EstadoCamaraVirtual.PuenteSinProveedor,
                    "Puente activo · Ejecuta scripts\\registrar-vcam.ps1 como Administrador");
                return true;
            }

            if (IntentarIniciarDispositivoWindows(rutaDll, out var detalleError))
            {
                CambiarEstado(
                    EstadoCamaraVirtual.Activa,
                    $"{ProtocoloCamaraVirtual.NombreAmigable} activa (Windows 11)");
                return true;
            }

            CambiarEstado(
                EstadoCamaraVirtual.PuenteSinProveedor,
                $"Puente activo · Error al iniciar MFCreateVirtualCamera: {detalleError}");
            return true;
        }
    }

    public void Detener()
    {
        lock (_lock)
        {
            if (!EstaActiva && _mmf is null && _vcamSessionHandle == IntPtr.Zero)
                return;

            DetenerDispositivoWindows();

            try
            {
                _accessor?.Write(ProtocoloCamaraVirtual.OffsetEstado, 0);
                _accessor?.Flush();
            }
            catch
            {
                // Ignorar errores al limpiar durante el cierre.
            }

            LiberarMemoriaCompartida();
            CambiarEstado(EstadoCamaraVirtual.Detenida, "Cámara virtual detenida");
        }
    }

    public void PublicarFotograma(FotogramaVideo fotograma)
    {
        if (!EstaActiva)
            return;

        if (fotograma.Ancho <= 0 || fotograma.Alto <= 0 ||
            fotograma.Ancho > ProtocoloCamaraVirtual.AnchoMaximo ||
            fotograma.Alto > ProtocoloCamaraVirtual.AltoMaximo)
        {
            return;
        }

        lock (_lock)
        {
            if (_disposed || _accessor is null || !EstaActiva)
                return;

            var ancho = fotograma.Ancho;
            var alto = fotograma.Alto;
            var strideBgr = fotograma.Stride;
            var strideBgra = ancho * ProtocoloCamaraVirtual.BytesPorPixelBgra;
            var totalBytesBgra = strideBgra * alto;

            if (_bufferBgra.Length < totalBytesBgra)
            {
                _bufferBgra = new byte[totalBytesBgra];
            }

            var origen = fotograma.DatosBgr24;
            var destino = _bufferBgra;

            Parallel.For(0, alto, y =>
            {
                var filaOrigen = y * strideBgr;
                var filaDestino = y * strideBgra;

                for (var x = 0; x < ancho; x++)
                {
                    var iSrc = filaOrigen + (x * 3);
                    var iDst = filaDestino + (x * 4);

                    destino[iDst] = origen[iSrc];
                    destino[iDst + 1] = origen[iSrc + 1];
                    destino[iDst + 2] = origen[iSrc + 2];
                    destino[iDst + 3] = 255;
                }
            });

            var siguienteSlot = _slotActual == 0 ? 1 : 0;
            var offsetSlot = ProtocoloCamaraVirtual.ObtenerOffsetSlot(siguienteSlot);

            _accessor.WriteArray(offsetSlot, _bufferBgra, 0, totalBytesBgra);

            Thread.MemoryBarrier();

            var nuevoNumeroCuadro = Volatile.Read(ref _cuadrosPublicados) + 1;
            var ahoraMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            _accessor.Write(ProtocoloCamaraVirtual.OffsetAncho, ancho);
            _accessor.Write(ProtocoloCamaraVirtual.OffsetAlto, alto);
            _accessor.Write(ProtocoloCamaraVirtual.OffsetStrideBgra, strideBgra);
            _accessor.Write(ProtocoloCamaraVirtual.OffsetSlotActivo, siguienteSlot);
            _accessor.Write(ProtocoloCamaraVirtual.OffsetEstado, 1);
            _accessor.Write(ProtocoloCamaraVirtual.OffsetMarcaTiempoMs, ahoraMs);
            _accessor.Write(ProtocoloCamaraVirtual.OffsetNumeroCuadro, nuevoNumeroCuadro);

            _slotActual = siguienteSlot;
            Volatile.Write(ref _cuadrosPublicados, nuevoNumeroCuadro);
        }
    }

    private bool IntentarIniciarDispositivoWindows(string rutaDll, out string detalleError)
    {
        detalleError = string.Empty;

        try
        {
            if (_vcamDllHandle == IntPtr.Zero)
            {
                if (!NativeLibrary.TryLoad(rutaDll, out _vcamDllHandle))
                {
                    detalleError = "No se pudo cargar la DLL nativa";
                    return false;
                }
            }

            if (!NativeLibrary.TryGetExport(_vcamDllHandle, "VCam_StartVirtualCamera", out var ptrStart) ||
                !NativeLibrary.TryGetExport(_vcamDllHandle, "VCam_StopVirtualCamera", out var ptrStop))
            {
                detalleError = "La DLL no exporta las funciones de control";
                return false;
            }

            var startFn = Marshal.GetDelegateForFunctionPointer<StartVirtualCameraDelegate>(ptrStart);
            _stopVirtualCamera = Marshal.GetDelegateForFunctionPointer<StopVirtualCameraDelegate>(ptrStop);

            var hr = startFn(ProtocoloCamaraVirtual.NombreAmigable, out _vcamSessionHandle);
            if (hr < 0 || _vcamSessionHandle == IntPtr.Zero)
            {
                _vcamSessionHandle = IntPtr.Zero;
                detalleError = $"HRESULT 0x{hr:X8}";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            detalleError = ex.Message;
            return false;
        }
    }

    private void DetenerDispositivoWindows()
    {
        if (_vcamSessionHandle != IntPtr.Zero && _stopVirtualCamera is not null)
        {
            try
            {
                _stopVirtualCamera(_vcamSessionHandle);
            }
            catch
            {
                // Ignorar errores al liberar la sesión COM durante el cierre.
            }

            _vcamSessionHandle = IntPtr.Zero;
        }
    }

    private void InicializarMemoriaCompartida()
    {
        var ruta = ProtocoloCamaraVirtual.ObtenerRutaArchivoCompartido();

        _archivoStream = new FileStream(
            ruta,
            FileMode.OpenOrCreate,
            FileAccess.ReadWrite,
            FileShare.ReadWrite);

        if (_archivoStream.Length < ProtocoloCamaraVirtual.TamanoTotalArchivo)
        {
            _archivoStream.SetLength(ProtocoloCamaraVirtual.TamanoTotalArchivo);
        }

        ConfigurarPermisosFrameServer(ruta);

        _mmf = MemoryMappedFile.CreateFromFile(
            _archivoStream,
            mapName: null,
            capacity: ProtocoloCamaraVirtual.TamanoTotalArchivo,
            access: MemoryMappedFileAccess.ReadWrite,
            inheritability: HandleInheritability.None,
            leaveOpen: false);

        _accessor = _mmf.CreateViewAccessor(0, ProtocoloCamaraVirtual.TamanoTotalArchivo, MemoryMappedFileAccess.ReadWrite);

        _accessor.Write(ProtocoloCamaraVirtual.OffsetMagic, ProtocoloCamaraVirtual.Magic);
        _accessor.Write(ProtocoloCamaraVirtual.OffsetVersion, ProtocoloCamaraVirtual.VersionProtocolo);
        _accessor.Write(ProtocoloCamaraVirtual.OffsetEstado, 0);
        _accessor.Write(ProtocoloCamaraVirtual.OffsetSlotActivo, 0);
        _accessor.Write(ProtocoloCamaraVirtual.OffsetNumeroCuadro, 0L);
        _accessor.Write(ProtocoloCamaraVirtual.OffsetMarcaTiempoMs, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    }

    private static void ConfigurarPermisosFrameServer(string rutaArchivo)
    {
        try
        {
            var info = new FileInfo(rutaArchivo);
            var seguridad = info.GetAccessControl();

            var localService = new SecurityIdentifier(WellKnownSidType.LocalServiceSid, null);
            var allAppPackages = new SecurityIdentifier("S-1-15-2-1");

            seguridad.AddAccessRule(new FileSystemAccessRule(
                localService,
                FileSystemRights.Read,
                AccessControlType.Allow));

            seguridad.AddAccessRule(new FileSystemAccessRule(
                allAppPackages,
                FileSystemRights.Read,
                AccessControlType.Allow));

            info.SetAccessControl(seguridad);
        }
        catch
        {
            // Continuar si una política local restringe ACL.
        }
    }

    private static string? ObtenerRutaProveedorComRegistrado()
    {
        var subClave = $@"CLSID\{{{ProtocoloCamaraVirtual.ClsidProveedorVirtual:D}}}\InprocServer32";
        var tamanoBytes = 1024;
        var buffer = new char[tamanoBytes / 2];

        var res = RegGetValueW(
            HkeyClassesRoot,
            subClave,
            null,
            RrfRtRegSz,
            out _,
            buffer,
            ref tamanoBytes);

        if (res != 0 || tamanoBytes <= 2)
            return null;

        var longitudChars = (tamanoBytes / 2) - 1;
        return new string(buffer, 0, Math.Max(0, longitudChars)).Trim('"');
    }

    private void LiberarMemoriaCompartida()
    {
        _accessor?.Dispose();
        _accessor = null;

        _mmf?.Dispose();
        _mmf = null;

        _archivoStream?.Dispose();
        _archivoStream = null;
    }

    private void CambiarEstado(EstadoCamaraVirtual estado, string mensaje)
    {
        EstadoActual = estado;
        EstadoCambiado?.Invoke(estado, mensaje);
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
                return;

            _disposed = true;
            Detener();

            if (_vcamDllHandle != IntPtr.Zero)
            {
                NativeLibrary.Free(_vcamDllHandle);
                _vcamDllHandle = IntPtr.Zero;
            }
        }
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegGetValueW(
        IntPtr hKey,
        string lpSubKey,
        string? lpValue,
        uint dwFlags,
        out uint pdwType,
        char[] pvData,
        ref int pcbData);
}