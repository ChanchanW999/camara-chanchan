using System.Diagnostics;
using System.Runtime.InteropServices;
using CamaraChanchan.Core.Contracts;
using CamaraChanchan.Core.Enums;
using OpenCvSharp;

namespace CamaraChanchan.Video.Pipeline;

internal sealed class FiltroReemplazoFondo : IDisposable
{
    private const int AnchoTrabajoMascara = 384;
    private readonly ISegmentadorFondo _segmentador;

    private TipoFondo _tipoCargado = TipoFondo.Ninguno;
    private string? _rutaCargada;
    private int _anchoFondoActual;
    private int _altoFondoActual;

    private Mat? _imagenOriginal;
    private VideoCapture? _videoFondo;
    private readonly Mat _matFrameVideo = new();
    private readonly Mat _matFondoAjustado = new();
    private Mat _matMascaraEntrada = new();
    private readonly Mat _matMascaraTrabajo = new();
    private readonly Mat _matMascaraSuave = new();

    private readonly Stopwatch _cronometroVideo = new();
    private double _intervaloVideoMs = 33.33;
    private bool _tieneFrameFondoValido;

    private byte[] _bufferFondo = [];
    private byte[] _mascaraActual = [];
    private byte[] _mascaraTemporal = [];

    public FiltroReemplazoFondo(ISegmentadorFondo segmentador)
    {
        _segmentador = segmentador;
    }

    public void Aplicar(
        byte[] datosBgr24,
        int ancho,
        int alto,
        int stride,
        TipoFondo tipoFondo,
        string? rutaFondo,
        int umbralRecorte,
        int suavizadoBorde)
    {
        if (!_segmentador.EstaCargado || tipoFondo == TipoFondo.Ninguno || string.IsNullOrWhiteSpace(rutaFondo))
            return;

        if (!AsegurarFondoListo(tipoFondo, rutaFondo, ancho, alto, stride))
            return;

        var totalPixeles = ancho * alto;
        if (_mascaraActual.Length != totalPixeles)
        {
            _mascaraActual = new byte[totalPixeles];
            _mascaraTemporal = new byte[totalPixeles];
        }

        // 1. Obtener máscara de silueta desde ONNX DirectML
        if (!_segmentador.GenerarMascaraPersona(datosBgr24, ancho, alto, stride, _mascaraActual))
            return;

        var umbralClamped = Math.Clamp(umbralRecorte, 0, 100);
        var suavizadoClamped = Math.Clamp(suavizadoBorde, 0, 100);

        // 2. Suavizado espacial rápido en baja resolución para eliminar ruido y bordes escalonados
        if (suavizadoClamped > 0)
        {
            SuavizarMascaraEspacial(ancho, alto, totalPixeles, suavizadoClamped);
        }

        // 3. Calcular ventana de corte (Umbral) y banda de transición (Suavizado)
        var centro = 25 + (umbralClamped * 2);                   // 25 .. 225
        var mitadBanda = 4 + ((suavizadoClamped * 60) / 100);    // 4  .. 64
        var limiteBajo = Math.Max(0, centro - mitadBanda);
        var limiteAlto = Math.Min(255, centro + mitadBanda);
        var rango = Math.Max(1, limiteAlto - limiteBajo);

        var mascaraNueva = _mascaraActual;
        var mascaraPrev = _mascaraTemporal;
        var fondo = _bufferFondo;

        Parallel.For(0, alto, y =>
        {
            var inicioFilaImg = y * stride;
            var inicioFilaMasc = y * ancho;

            for (var x = 0; x < ancho; x++)
            {
                var idxMasc = inicioFilaMasc + x;

                // Estabilización temporal (75% cuadro actual + 25% anterior)
                var probEstable = (mascaraNueva[idxMasc] * 3 + mascaraPrev[idxMasc]) >> 2;
                mascaraPrev[idxMasc] = (byte)probEstable;

                int alpha;
                if (probEstable <= limiteBajo)
                {
                    alpha = 0;
                }
                else if (probEstable >= limiteAlto)
                {
                    alpha = 255;
                }
                else
                {
                    alpha = ((probEstable - limiteBajo) * 255) / rango;
                }

                if (alpha == 255)
                    continue;

                var idx = inicioFilaImg + (x * 3);
                if (alpha == 0)
                {
                    datosBgr24[idx] = fondo[idx];
                    datosBgr24[idx + 1] = fondo[idx + 1];
                    datosBgr24[idx + 2] = fondo[idx + 2];
                    continue;
                }

                var invAlpha = 255 - alpha;
                datosBgr24[idx] = (byte)((datosBgr24[idx] * alpha + fondo[idx] * invAlpha) / 255);
                datosBgr24[idx + 1] = (byte)((datosBgr24[idx + 1] * alpha + fondo[idx + 1] * invAlpha) / 255);
                datosBgr24[idx + 2] = (byte)((datosBgr24[idx + 2] * alpha + fondo[idx + 2] * invAlpha) / 255);
            }
        });
    }

    private void SuavizarMascaraEspacial(int ancho, int alto, int totalPixeles, int suavizado)
    {
        if (_matMascaraEntrada.Rows != alto || _matMascaraEntrada.Cols != ancho || _matMascaraEntrada.Type() != MatType.CV_8UC1)
        {
            _matMascaraEntrada.Dispose();
            _matMascaraEntrada = new Mat(alto, ancho, MatType.CV_8UC1);
        }

        Marshal.Copy(_mascaraActual, 0, _matMascaraEntrada.Data, totalPixeles);

        var anchoTrabajo = Math.Min(ancho, AnchoTrabajoMascara);
        var altoTrabajo = Math.Max(1, (int)Math.Round(alto * (anchoTrabajo / (double)ancho)));

        Cv2.Resize(_matMascaraEntrada, _matMascaraTrabajo, new Size(anchoTrabajo, altoTrabajo), 0, 0, InterpolationFlags.Area);

        var kernel = 3 + ((suavizado * 12) / 100);
        if (kernel % 2 == 0) kernel++;

        Cv2.GaussianBlur(_matMascaraTrabajo, _matMascaraTrabajo, new Size(kernel, kernel), 0);
        Cv2.Resize(_matMascaraTrabajo, _matMascaraSuave, new Size(ancho, alto), 0, 0, InterpolationFlags.Linear);

        Marshal.Copy(_matMascaraSuave.Data, _mascaraActual, 0, totalPixeles);
    }

    private bool AsegurarFondoListo(TipoFondo tipo, string ruta, int ancho, int alto, int stride)
    {
        var cambioFuente = _tipoCargado != tipo || !string.Equals(_rutaCargada, ruta, StringComparison.OrdinalIgnoreCase);
        var cambioTamano = _anchoFondoActual != ancho || _altoFondoActual != alto;

        if (cambioFuente)
        {
            LiberarFuenteFondo();
            _tipoCargado = tipo;
            _rutaCargada = ruta;
            _tieneFrameFondoValido = false;

            if (!File.Exists(ruta))
                return false;

            if (tipo == TipoFondo.Imagen)
            {
                var img = Cv2.ImRead(ruta, ImreadModes.Color);
                if (img.Empty())
                {
                    img.Dispose();
                    return false;
                }

                _imagenOriginal = img;
            }
            else if (tipo == TipoFondo.Video)
            {
                var cap = new VideoCapture(ruta);
                if (!cap.IsOpened())
                {
                    cap.Dispose();
                    return false;
                }

                var fps = cap.Get(VideoCaptureProperties.Fps);
                _intervaloVideoMs = fps is > 1.0 and <= 120.0 ? 1000.0 / fps : 33.33;
                _videoFondo = cap;
                _cronometroVideo.Restart();
            }
        }

        var totalBytes = stride * alto;
        if (_bufferFondo.Length != totalBytes)
        {
            _bufferFondo = new byte[totalBytes];
        }

        if (_tipoCargado == TipoFondo.Imagen)
        {
            if (_imagenOriginal is null)
                return false;

            if (cambioFuente || cambioTamano || !_tieneFrameFondoValido)
            {
                AjustarCubriendo(_imagenOriginal, _matFondoAjustado, ancho, alto);
                Marshal.Copy(_matFondoAjustado.Data, _bufferFondo, 0, totalBytes);
                _anchoFondoActual = ancho;
                _altoFondoActual = alto;
                _tieneFrameFondoValido = true;
            }

            return _tieneFrameFondoValido;
        }

        if (_tipoCargado == TipoFondo.Video)
        {
            if (_videoFondo is null)
                return false;

            var tocaAvanzar = !_tieneFrameFondoValido || cambioTamano || _cronometroVideo.Elapsed.TotalMilliseconds >= _intervaloVideoMs;
            if (tocaAvanzar)
            {
                if (!_videoFondo.Read(_matFrameVideo) || _matFrameVideo.Empty())
                {
                    _videoFondo.Set(VideoCaptureProperties.PosFrames, 0);
                    if (!_videoFondo.Read(_matFrameVideo) || _matFrameVideo.Empty())
                        return _tieneFrameFondoValido;
                }

                if (_matFrameVideo.Type() == MatType.CV_8UC3)
                {
                    AjustarCubriendo(_matFrameVideo, _matFondoAjustado, ancho, alto);
                    Marshal.Copy(_matFondoAjustado.Data, _bufferFondo, 0, totalBytes);
                    _anchoFondoActual = ancho;
                    _altoFondoActual = alto;
                    _tieneFrameFondoValido = true;
                }

                _cronometroVideo.Restart();
            }

            return _tieneFrameFondoValido;
        }

        return false;
    }

    private static void AjustarCubriendo(Mat origen, Mat destino, int anchoDestino, int altoDestino)
    {
        var ratioDestino = (double)anchoDestino / altoDestino;
        var ratioOrigen = (double)origen.Cols / origen.Rows;

        Rect roi;
        if (ratioOrigen > ratioDestino)
        {
            var nuevoAncho = Math.Clamp((int)Math.Round(origen.Rows * ratioDestino), 1, origen.Cols);
            var offsetX = (origen.Cols - nuevoAncho) / 2;
            roi = new Rect(offsetX, 0, nuevoAncho, origen.Rows);
        }
        else
        {
            var nuevoAlto = Math.Clamp((int)Math.Round(origen.Cols / ratioDestino), 1, origen.Rows);
            var offsetY = (origen.Rows - nuevoAlto) / 2;
            roi = new Rect(0, offsetY, origen.Cols, nuevoAlto);
        }

        using var recorte = new Mat(origen, roi);
        Cv2.Resize(recorte, destino, new Size(anchoDestino, altoDestino), 0, 0, InterpolationFlags.Linear);
    }

    private void LiberarFuenteFondo()
    {
        _imagenOriginal?.Dispose();
        _imagenOriginal = null;

        _videoFondo?.Dispose();
        _videoFondo = null;
    }

    public void Dispose()
    {
        LiberarFuenteFondo();
        _matFrameVideo.Dispose();
        _matFondoAjustado.Dispose();
        _matMascaraEntrada.Dispose();
        _matMascaraTrabajo.Dispose();
        _matMascaraSuave.Dispose();
    }
}