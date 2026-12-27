using System.Runtime.InteropServices;
using CamaraChanchan.Core.Contracts;
using CamaraChanchan.Core.Enums;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using OpenCvSharp;

namespace CamaraChanchan.Video.AI;

public sealed class OnnxDirectMlSegmentadorFondo : ISegmentadorFondo
{
    private readonly Lock _lock = new();

    private InferenceSession? _session;
    private string _nombreEntrada = string.Empty;
    private int[] _dimsEntrada = [];
    private int _anchoEntrada = 256;
    private int _altoEntrada = 256;
    private bool _esNchw;

    private float[] _tensorEntradaBuffer = [];
    private byte[] _bufferRgbPeque = [];
    private byte[] _bufferMascaraPeque = [];

    private Mat _matEntrada = new();
    private Mat _matPequeBgr = new();
    private Mat _matPequeRgb = new();
    private Mat _matMascaraPeque = new();
    private Mat _matMascaraFinal = new();
    private bool _disposed;

    public bool EstaCargado { get; private set; }
    public string ProveedorActivo { get; private set; } = "Sin modelo";
    public PerfilModeloIa PerfilActivo { get; private set; } = PerfilModeloIa.Automatico;

    public bool CargarModelo(string rutaModeloOnnx, PerfilModeloIa perfil = PerfilModeloIa.Automatico)
    {
        if (string.IsNullOrWhiteSpace(rutaModeloOnnx) || !File.Exists(rutaModeloOnnx))
            return false;

        lock (_lock)
        {
            if (_disposed)
                return false;

            LiberarSesion();

            try
            {
                _session = CrearSesionConDirectMl(rutaModeloOnnx);
                ProveedorActivo = "DirectML (GPU)";
            }
            catch
            {
                try
                {
                    using var opcionesCpu = new SessionOptions
                    {
                        GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
                    };
                    _session = new InferenceSession(rutaModeloOnnx, opcionesCpu);
                    ProveedorActivo = "CPU (respaldo)";
                }
                catch
                {
                    ProveedorActivo = "Error al cargar modelo";
                    PerfilActivo = PerfilModeloIa.Automatico;
                    EstaCargado = false;
                    return false;
                }
            }

            PerfilActivo = perfil == PerfilModeloIa.Automatico
                ? DetectarPerfil(rutaModeloOnnx, _session)
                : perfil;

            ConfigurarMetadatosEntrada(_session, PerfilActivo);
            EstaCargado = true;
            return true;
        }
    }

    public bool GenerarMascaraPersona(byte[] datosBgr24, int ancho, int alto, int stride, byte[] mascaraSalida)
    {
        lock (_lock)
        {
            if (_disposed || !EstaCargado || _session is null)
                return false;

            if (ancho <= 0 || alto <= 0 || mascaraSalida.Length < ancho * alto)
                return false;

            var totalBytes = stride * alto;
            if (_matEntrada.Rows != alto || _matEntrada.Cols != ancho || _matEntrada.Type() != MatType.CV_8UC3)
            {
                _matEntrada.Dispose();
                _matEntrada = new Mat(alto, ancho, MatType.CV_8UC3);
            }

            // 1. Reducir cuadro a la resolución de entrada del modelo ONNX
            Marshal.Copy(datosBgr24, 0, _matEntrada.Data, totalBytes);
            Cv2.Resize(_matEntrada, _matPequeBgr, new Size(_anchoEntrada, _altoEntrada), 0, 0, InterpolationFlags.Linear);
            Cv2.CvtColor(_matPequeBgr, _matPequeRgb, ColorConversionCodes.BGR2RGB);

            var bytesRgbPeque = _anchoEntrada * _altoEntrada * 3;
            if (_bufferRgbPeque.Length != bytesRgbPeque)
            {
                _bufferRgbPeque = new byte[bytesRgbPeque];
            }

            Marshal.Copy(_matPequeRgb.Data, _bufferRgbPeque, 0, bytesRgbPeque);

            // 2. Normalizar según el perfil activo (Selfie [0,1], MODNet [-1,1], BiRefNet ImageNet)
            LlenarTensorEntrada(_bufferRgbPeque, _tensorEntradaBuffer, _anchoEntrada, _altoEntrada, _esNchw, PerfilActivo);

            var tensorEntrada = new DenseTensor<float>(_tensorEntradaBuffer, _dimsEntrada);
            var entradas = new[] { NamedOnnxValue.CreateFromTensor(_nombreEntrada, tensorEntrada) };

            // 3. Ejecutar inferencia en GPU (DirectML)
            using var resultados = _session.Run(entradas);
            var tensorSalida = resultados.First().AsTensor<float>();

            // 4. Extraer máscara de probabilidad pura [0..255] y escalar al tamaño de cámara
            var (altoSalida, anchoSalida) = ExtraerMascara(tensorSalida);
            if (altoSalida <= 0 || anchoSalida <= 0)
                return false;

            if (_matMascaraPeque.Rows != altoSalida || _matMascaraPeque.Cols != anchoSalida || _matMascaraPeque.Type() != MatType.CV_8UC1)
            {
                _matMascaraPeque.Dispose();
                _matMascaraPeque = new Mat(altoSalida, anchoSalida, MatType.CV_8UC1);
            }

            Marshal.Copy(_bufferMascaraPeque, 0, _matMascaraPeque.Data, anchoSalida * altoSalida);
            Cv2.Resize(_matMascaraPeque, _matMascaraFinal, new Size(ancho, alto), 0, 0, InterpolationFlags.Linear);

            Marshal.Copy(_matMascaraFinal.Data, mascaraSalida, 0, ancho * alto);
            return true;
        }
    }

    private static InferenceSession CrearSesionConDirectMl(string rutaModeloOnnx)
    {
        using var opciones = new SessionOptions
        {
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
            EnableMemoryPattern = false,
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL
        };

        opciones.AppendExecutionProvider_DML(0);
        return new InferenceSession(rutaModeloOnnx, opciones);
    }

    private static PerfilModeloIa DetectarPerfil(string rutaModeloOnnx, InferenceSession session)
    {
        var nombreArchivo = Path.GetFileName(rutaModeloOnnx).ToLowerInvariant();

        if (nombreArchivo.Contains("biref"))
            return PerfilModeloIa.BiRefNet;

        if (nombreArchivo.Contains("modnet"))
            return PerfilModeloIa.ModNet;

        if (nombreArchivo.Contains("selfie") || nombreArchivo.Contains("mediapipe"))
            return PerfilModeloIa.SelfieSegmenter;

        // Si el archivo tiene nombre genérico (p. ej. model.onnx), inferir por sus dimensiones
        var dims = session.InputMetadata.First().Value.Dimensions;
        if (dims.Length == 4 && dims[1] == 3)
        {
            var dimEspacial = Math.Max(dims[2], dims[3]);
            if (dimEspacial >= 768)
                return PerfilModeloIa.BiRefNet;

            if (dimEspacial >= 512)
                return PerfilModeloIa.ModNet;
        }

        return PerfilModeloIa.SelfieSegmenter;
    }

    private void ConfigurarMetadatosEntrada(InferenceSession session, PerfilModeloIa perfil)
    {
        var entrada = session.InputMetadata.First();
        _nombreEntrada = entrada.Key;

        var dims = entrada.Value.Dimensions;
        var tamanoDefecto = perfil == PerfilModeloIa.SelfieSegmenter ? 256 : 512;

        if (dims.Length == 4 && dims[1] == 3)
        {
            _esNchw = true;
            _altoEntrada = dims[2] > 0 ? dims[2] : tamanoDefecto;
            _anchoEntrada = dims[3] > 0 ? dims[3] : tamanoDefecto;
            _dimsEntrada = [1, 3, _altoEntrada, _anchoEntrada];
        }
        else if (dims.Length == 4 && dims[3] == 3)
        {
            _esNchw = false;
            _altoEntrada = dims[1] > 0 ? dims[1] : tamanoDefecto;
            _anchoEntrada = dims[2] > 0 ? dims[2] : tamanoDefecto;
            _dimsEntrada = [1, _altoEntrada, _anchoEntrada, 3];
        }
        else
        {
            // Dimensiones completamente dinámicas: MODNet y BiRefNet usan NCHW; Selfie usa NHWC
            _esNchw = perfil != PerfilModeloIa.SelfieSegmenter;
            _altoEntrada = tamanoDefecto;
            _anchoEntrada = tamanoDefecto;
            _dimsEntrada = _esNchw
                ? [1, 3, _altoEntrada, _anchoEntrada]
                : [1, _altoEntrada, _anchoEntrada, 3];
        }

        _tensorEntradaBuffer = new float[3 * _anchoEntrada * _altoEntrada];
    }

    private static void LlenarTensorEntrada(
        byte[] rgb,
        float[] destino,
        int ancho,
        int alto,
        bool esNchw,
        PerfilModeloIa perfil)
    {
        float escalaR, escalaG, escalaB;
        float sesgoR, sesgoG, sesgoB;

        switch (perfil)
        {
            case PerfilModeloIa.ModNet:
                // (pixel - 127.5) / 127.5  ->  [-1, 1]
                escalaR = escalaG = escalaB = 1.0f / 127.5f;
                sesgoR = sesgoG = sesgoB = 1.0f;
                break;

            case PerfilModeloIa.BiRefNet:
                // ((pixel / 255) - mean) / std  (ImageNet)
                escalaR = 1.0f / (255.0f * 0.229f);
                escalaG = 1.0f / (255.0f * 0.224f);
                escalaB = 1.0f / (255.0f * 0.225f);
                sesgoR = 0.485f / 0.229f;
                sesgoG = 0.456f / 0.224f;
                sesgoB = 0.406f / 0.225f;
                break;

            default:
                // pixel / 255  ->  [0, 1]
                escalaR = escalaG = escalaB = 1.0f / 255.0f;
                sesgoR = sesgoG = sesgoB = 0.0f;
                break;
        }

        var totalPixeles = ancho * alto;

        if (esNchw)
        {
            var offsetG = totalPixeles;
            var offsetB = totalPixeles * 2;

            for (var i = 0; i < totalPixeles; i++)
            {
                var src = i * 3;
                destino[i] = (rgb[src] * escalaR) - sesgoR;
                destino[offsetG + i] = (rgb[src + 1] * escalaG) - sesgoG;
                destino[offsetB + i] = (rgb[src + 2] * escalaB) - sesgoB;
            }
        }
        else
        {
            for (var i = 0; i < totalPixeles; i++)
            {
                var src = i * 3;
                destino[src] = (rgb[src] * escalaR) - sesgoR;
                destino[src + 1] = (rgb[src + 1] * escalaG) - sesgoG;
                destino[src + 2] = (rgb[src + 2] * escalaB) - sesgoB;
            }
        }
    }

    private (int Alto, int Ancho) ExtraerMascara(Tensor<float> tensor)
    {
        var dims = tensor.Dimensions;
        var datos = tensor is DenseTensor<float> dense
            ? dense.Buffer.Span
            : tensor.ToArray().AsSpan();

        int alto, ancho, canales;
        bool esNchwSalida;

        if (dims.Length == 4)
        {
            if (dims[1] <= 8 && dims[2] > 8 && dims[3] > 8)
            {
                esNchwSalida = true;
                canales = dims[1];
                alto = dims[2];
                ancho = dims[3];
            }
            else
            {
                esNchwSalida = false;
                alto = dims[1];
                ancho = dims[2];
                canales = dims[3];
            }
        }
        else if (dims.Length == 3)
        {
            esNchwSalida = false;
            alto = dims[1];
            ancho = dims[2];
            canales = 1;
        }
        else
        {
            return (0, 0);
        }

        var totalPixeles = alto * ancho;
        if (_bufferMascaraPeque.Length != totalPixeles)
        {
            _bufferMascaraPeque = new byte[totalPixeles];
        }

        if (canales == 1)
        {
            var pareceLogit = false;
            var pasoMuestra = Math.Max(1, totalPixeles / 64);
            for (var i = 0; i < totalPixeles; i += pasoMuestra)
            {
                if (datos[i] < -0.05f || datos[i] > 1.05f)
                {
                    pareceLogit = true;
                    break;
                }
            }

            for (var i = 0; i < totalPixeles; i++)
            {
                var v = datos[i];
                var prob = pareceLogit ? 1.0f / (1.0f + MathF.Exp(-v)) : Math.Clamp(v, 0.0f, 1.0f);
                _bufferMascaraPeque[i] = (byte)(prob * 255.0f);
            }
        }
        else if (canales == 2)
        {
            for (var i = 0; i < totalPixeles; i++)
            {
                var c0 = esNchwSalida ? datos[i] : datos[i * 2];
                var c1 = esNchwSalida ? datos[totalPixeles + i] : datos[i * 2 + 1];

                float probPersona;
                if (c0 >= 0.0f && c1 >= 0.0f && MathF.Abs((c0 + c1) - 1.0f) < 0.05f)
                {
                    probPersona = Math.Clamp(c1, 0.0f, 1.0f);
                }
                else
                {
                    var max = MathF.Max(c0, c1);
                    var e0 = MathF.Exp(c0 - max);
                    var e1 = MathF.Exp(c1 - max);
                    probPersona = e1 / (e0 + e1);
                }

                _bufferMascaraPeque[i] = (byte)(probPersona * 255.0f);
            }
        }
        else
        {
            for (var i = 0; i < totalPixeles; i++)
            {
                var max = float.NegativeInfinity;
                for (var c = 0; c < canales; c++)
                {
                    var val = esNchwSalida ? datos[c * totalPixeles + i] : datos[i * canales + c];
                    if (val > max) max = val;
                }

                var sumaExp = 0.0f;
                var expFondo = 0.0f;
                for (var c = 0; c < canales; c++)
                {
                    var val = esNchwSalida ? datos[c * totalPixeles + i] : datos[i * canales + c];
                    var e = MathF.Exp(val - max);
                    if (c == 0) expFondo = e;
                    sumaExp += e;
                }

                var probPersona = Math.Clamp(1.0f - (expFondo / sumaExp), 0.0f, 1.0f);
                _bufferMascaraPeque[i] = (byte)(probPersona * 255.0f);
            }
        }

        return (alto, ancho);
    }

    private void LiberarSesion()
    {
        _session?.Dispose();
        _session = null;
        EstaCargado = false;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
                return;

            _disposed = true;
            LiberarSesion();

            _matEntrada.Dispose();
            _matPequeBgr.Dispose();
            _matPequeRgb.Dispose();
            _matMascaraPeque.Dispose();
            _matMascaraFinal.Dispose();
        }
    }
}