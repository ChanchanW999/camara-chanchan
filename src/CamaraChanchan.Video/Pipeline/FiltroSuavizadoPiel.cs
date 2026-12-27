using System.Runtime.InteropServices;
using OpenCvSharp;

namespace CamaraChanchan.Video.Pipeline;

internal sealed class FiltroSuavizadoPiel : IDisposable
{
    private const int AnchoTrabajoMaximo = 480;

    // Rango estándar de tonos de piel humana en espacio de color YCrCb
    private static readonly Scalar LimiteInferiorPiel = new(40, 133, 77);
    private static readonly Scalar LimiteSuperiorPiel = new(255, 173, 127);

    private Mat _matEntrada = new();
    private Mat _matPeque = new();
    private Mat _matYCrCb = new();
    private Mat _matMascaraPeque = new();
    private Mat _matSuavePeque = new();
    private Mat _matSuaveCompleto = new();
    private Mat _matMascaraCompleta = new();

    private byte[] _bufferSuave = [];
    private byte[] _bufferMascara = [];

    public void Aplicar(byte[] datosBgr24, int ancho, int alto, int stride, int intensidad)
    {
        var intensidadClamped = Math.Clamp(intensidad, 0, 100);
        if (intensidadClamped == 0 || ancho <= 0 || alto <= 0)
            return;

        var totalBytesImagen = stride * alto;
        var totalPixeles = ancho * alto;

        AsegurarBuffers(ancho, alto, totalBytesImagen, totalPixeles);

        // 1. Copiar el fotograma actual a la matriz reutilizable
        Marshal.Copy(datosBgr24, 0, _matEntrada.Data, totalBytesImagen);

        // 2. Reducir a resolución de trabajo para que el filtro bilateral sea ultrarrápido
        var anchoPeque = Math.Min(ancho, AnchoTrabajoMaximo);
        var altoPeque = Math.Max(1, (int)Math.Round(alto * (anchoPeque / (double)ancho)));
        var tamanoPeque = new Size(anchoPeque, altoPeque);

        Cv2.Resize(_matEntrada, _matPeque, tamanoPeque, 0, 0, InterpolationFlags.Area);

        // 3. Construir máscara suave de piel en espacio YCrCb
        Cv2.CvtColor(_matPeque, _matYCrCb, ColorConversionCodes.BGR2YCrCb);
        Cv2.InRange(_matYCrCb, LimiteInferiorPiel, LimiteSuperiorPiel, _matMascaraPeque);
        Cv2.GaussianBlur(_matMascaraPeque, _matMascaraPeque, new Size(9, 9), 0);

        // 4. Filtro bilateral (suaviza textura conservando bordes nítidos de ojos, gafas y labios)
        var sigmaColor = 25.0 + (intensidadClamped * 0.55);
        var sigmaSpace = 20.0 + (intensidadClamped * 0.35);
        Cv2.BilateralFilter(_matPeque, _matSuavePeque, 7, sigmaColor, sigmaSpace);

        // 5. Reescalar máscara y capa suavizada al tamaño real de la cámara
        var tamanoOriginal = new Size(ancho, alto);
        Cv2.Resize(_matSuavePeque, _matSuaveCompleto, tamanoOriginal, 0, 0, InterpolationFlags.Linear);
        Cv2.Resize(_matMascaraPeque, _matMascaraCompleta, tamanoOriginal, 0, 0, InterpolationFlags.Linear);

        Marshal.Copy(_matSuaveCompleto.Data, _bufferSuave, 0, totalBytesImagen);
        Marshal.Copy(_matMascaraCompleta.Data, _bufferMascara, 0, totalPixeles);

        // 6. Mezclar solo zonas de piel con tope natural (~78% máximo para evitar efecto plástico)
        var factorMezcla = (int)Math.Round(intensidadClamped * 200.0 / 100.0);
        var suave = _bufferSuave;
        var mascara = _bufferMascara;

        Parallel.For(0, alto, y =>
        {
            var inicioFilaImg = y * stride;
            var inicioFilaMasc = y * ancho;

            for (var x = 0; x < ancho; x++)
            {
                var valorMascara = mascara[inicioFilaMasc + x];
                if (valorMascara == 0)
                    continue;

                var alpha = (valorMascara * factorMezcla) / 255;
                if (alpha == 0)
                    continue;

                var invAlpha = 255 - alpha;
                var idx = inicioFilaImg + (x * 3);

                datosBgr24[idx] = (byte)((datosBgr24[idx] * invAlpha + suave[idx] * alpha) / 255);
                datosBgr24[idx + 1] = (byte)((datosBgr24[idx + 1] * invAlpha + suave[idx + 1] * alpha) / 255);
                datosBgr24[idx + 2] = (byte)((datosBgr24[idx + 2] * invAlpha + suave[idx + 2] * alpha) / 255);
            }
        });
    }

    private void AsegurarBuffers(int ancho, int alto, int totalBytesImagen, int totalPixeles)
    {
        if (_matEntrada.Rows != alto || _matEntrada.Cols != ancho || _matEntrada.Type() != MatType.CV_8UC3)
        {
            _matEntrada.Dispose();
            _matEntrada = new Mat(alto, ancho, MatType.CV_8UC3);
        }

        if (_bufferSuave.Length != totalBytesImagen)
        {
            _bufferSuave = new byte[totalBytesImagen];
        }

        if (_bufferMascara.Length != totalPixeles)
        {
            _bufferMascara = new byte[totalPixeles];
        }
    }

    public void Dispose()
    {
        _matEntrada.Dispose();
        _matPeque.Dispose();
        _matYCrCb.Dispose();
        _matMascaraPeque.Dispose();
        _matSuavePeque.Dispose();
        _matSuaveCompleto.Dispose();
        _matMascaraCompleta.Dispose();
    }
}