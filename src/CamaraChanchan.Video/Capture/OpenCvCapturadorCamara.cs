using System.Diagnostics;
using System.Runtime.InteropServices;
using CamaraChanchan.Core.Contracts;
using CamaraChanchan.Core.Enums;
using CamaraChanchan.Core.Models;
using OpenCvSharp;

namespace CamaraChanchan.Video.Capture;

public sealed class OpenCvCapturadorCamara : ICapturadorCamara
{
    private readonly Lock _estadoLock = new();
    private CancellationTokenSource? _cts;
    private Task? _tareaCaptura;
    private volatile bool _solicitarAjustesNativos;

    private byte[] _bufferReutilizable = [];
    private FotogramaVideo? _fotogramaReutilizable;

    public EstadoCamara EstadoActual { get; private set; } = EstadoCamara.Detenida;

    public event Action<FotogramaVideo>? FotogramaCapturado;
    public event Action<EstadoCamara, string>? EstadoCambiado;
    public event Action<double>? FpsActualizado;

    public IReadOnlyList<DispositivoCamara> ListarDispositivos()
        => DirectShowDeviceEnumerator.ListarDispositivos();

    public async Task<bool> IniciarAsync(
        int indiceDispositivo,
        ConfiguracionVideo configuracion,
        CancellationToken cancellationToken = default)
    {
        await DetenerAsync();

        CambiarEstado(EstadoCamara.Iniciando, $"Iniciando cámara ({configuracion.Etiqueta})...");

        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var token = _cts.Token;
        var tcsInicio = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        _tareaCaptura = Task.Factory.StartNew(
            () => BucleCaptura(indiceDispositivo, configuracion, tcsInicio, token),
            token,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);

        return await tcsInicio.Task;
    }

    public async Task DetenerAsync()
    {
        CancellationTokenSource? ctsLocal;
        Task? tareaLocal;

        lock (_estadoLock)
        {
            ctsLocal = _cts;
            tareaLocal = _tareaCaptura;
            _cts = null;
            _tareaCaptura = null;
        }

        if (ctsLocal is not null)
        {
            await ctsLocal.CancelAsync();
            ctsLocal.Dispose();
        }

        if (tareaLocal is not null)
        {
            try
            {
                await tareaLocal;
            }
            catch (OperationCanceledException)
            {
                // Detención esperada.
            }
        }

        if (EstadoActual is not EstadoCamara.Detenida)
        {
            CambiarEstado(EstadoCamara.Detenida, "Cámara detenida");
            FpsActualizado?.Invoke(0);
        }
    }

    public bool AbrirAjustesNativos()
    {
        if (EstadoActual != EstadoCamara.Activa)
            return false;

        _solicitarAjustesNativos = true;
        return true;
    }

    private void BucleCaptura(
        int indiceDispositivo,
        ConfiguracionVideo configuracion,
        TaskCompletionSource<bool> tcsInicio,
        CancellationToken token)
    {
        using var capture = new VideoCapture(indiceDispositivo, VideoCaptureAPIs.DSHOW);

        if (!capture.IsOpened())
        {
            CambiarEstado(EstadoCamara.Ocupada, "No se pudo abrir la cámara. Puede estar en uso por otra aplicación.");
            tcsInicio.TrySetResult(false);
            return;
        }

        // Configurar MJPG primero desbloquea 30/60 FPS en resoluciones 1080p por USB.
        capture.Set(VideoCaptureProperties.FourCC, VideoWriter.FourCC('M', 'J', 'P', 'G'));
        capture.Set(VideoCaptureProperties.FrameWidth, configuracion.Ancho);
        capture.Set(VideoCaptureProperties.FrameHeight, configuracion.Alto);
        capture.Set(VideoCaptureProperties.Fps, configuracion.Fps);

        using var mat = new Mat();

        // Validar lectura inicial para confirmar que la cámara no está bloqueada por otro proceso.
        var lecturaInicialExitosa = false;
        for (var intento = 0; intento < 10 && !token.IsCancellationRequested; intento++)
        {
            if (capture.Read(mat) && !mat.Empty())
            {
                lecturaInicialExitosa = true;
                break;
            }

            Thread.Sleep(50);
        }

        if (!lecturaInicialExitosa)
        {
            CambiarEstado(EstadoCamara.Ocupada, "Cámara ocupada o sin señal de video.");
            tcsInicio.TrySetResult(false);
            return;
        }

        var anchoReal = mat.Cols;
        var altoReal = mat.Rows;
        CambiarEstado(EstadoCamara.Activa, $"Activa ({anchoReal}×{altoReal})");
        tcsInicio.TrySetResult(true);

        var cronometroFps = Stopwatch.StartNew();
        var cuadrosContados = 0;
        var fallosConsecutivos = 0;

        EmitirCuadro(mat);

        while (!token.IsCancellationRequested)
        {
            if (_solicitarAjustesNativos)
            {
                _solicitarAjustesNativos = false;
                capture.Set(VideoCaptureProperties.Settings, 1);
            }

            if (!capture.Read(mat) || mat.Empty())
            {
                fallosConsecutivos++;
                if (fallosConsecutivos >= 30)
                {
                    CambiarEstado(EstadoCamara.Desconectada, "Se perdió la señal de la cámara física.");
                    break;
                }

                Thread.Sleep(15);
                continue;
            }

            fallosConsecutivos = 0;
            EmitirCuadro(mat);

            cuadrosContados++;
            if (cronometroFps.ElapsedMilliseconds >= 1000)
            {
                var fps = cuadrosContados * 1000.0 / cronometroFps.ElapsedMilliseconds;
                FpsActualizado?.Invoke(fps);
                cuadrosContados = 0;
                cronometroFps.Restart();
            }
        }
    }

    private void EmitirCuadro(Mat mat)
    {
        if (mat.Type() != MatType.CV_8UC3)
            return;

        var stride = (int)mat.Step();
        var totalBytes = stride * mat.Rows;

        if (_bufferReutilizable.Length != totalBytes)
        {
            _bufferReutilizable = new byte[totalBytes];
            _fotogramaReutilizable = new FotogramaVideo
            {
                DatosBgr24 = _bufferReutilizable,
                Ancho = mat.Cols,
                Alto = mat.Rows,
                Stride = stride
            };
        }

        Marshal.Copy(mat.Data, _bufferReutilizable, 0, totalBytes);
        FotogramaCapturado?.Invoke(_fotogramaReutilizable!);
    }

    private void CambiarEstado(EstadoCamara nuevoEstado, string mensaje)
    {
        EstadoActual = nuevoEstado;
        EstadoCambiado?.Invoke(nuevoEstado, mensaje);
    }

    public void Dispose()
    {
        DetenerAsync().GetAwaiter().GetResult();
    }
}