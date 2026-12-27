using System.IO;
using Microsoft.Win32;

namespace CamaraChanchan.Desktop.Services;

public interface IDialogoArchivos
{
    string? SeleccionarModeloOnnx();
    string? SeleccionarImagenFondo();
    string? SeleccionarVideoFondo();
    string? GuardarCapturaImagen(string nombreSugerido);
    string? SeleccionarVideoEntrada();
    string? GuardarVideoProcesado(string nombreSugerido, string? carpetaInicial = null);
}

public sealed class DialogoArchivosWindows : IDialogoArchivos
{
    public string? SeleccionarModeloOnnx()
    {
        var dialogo = new OpenFileDialog
        {
            Title = "Seleccionar modelo de segmentación ONNX",
            Filter = "Modelos ONNX (*.onnx)|*.onnx"
        };

        return dialogo.ShowDialog() == true ? dialogo.FileName : null;
    }

    public string? SeleccionarImagenFondo()
    {
        var dialogo = new OpenFileDialog
        {
            Title = "Seleccionar imagen de fondo virtual",
            Filter = "Imágenes (*.png;*.jpg;*.jpeg;*.bmp;*.webp)|*.png;*.jpg;*.jpeg;*.bmp;*.webp"
        };

        return dialogo.ShowDialog() == true ? dialogo.FileName : null;
    }

    public string? SeleccionarVideoFondo()
    {
        var dialogo = new OpenFileDialog
        {
            Title = "Seleccionar video de fondo virtual",
            Filter = "Videos (*.mp4;*.mkv;*.mov;*.avi)|*.mp4;*.mkv;*.mov;*.avi"
        };

        return dialogo.ShowDialog() == true ? dialogo.FileName : null;
    }

    public string? GuardarCapturaImagen(string nombreSugerido)
    {
        var carpetaImagenes = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        var dialogo = new SaveFileDialog
        {
            Title = "Guardar captura de Cámara Chanchan",
            Filter = "Imagen PNG (*.png)|*.png|Imagen JPEG (*.jpg)|*.jpg",
            DefaultExt = ".png",
            FileName = nombreSugerido,
            InitialDirectory = Directory.Exists(carpetaImagenes) ? carpetaImagenes : string.Empty
        };

        return dialogo.ShowDialog() == true ? dialogo.FileName : null;
    }

    public string? SeleccionarVideoEntrada()
    {
        var carpetaVideos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        var dialogo = new OpenFileDialog
        {
            Title = "Seleccionar video MP4 para procesar",
            Filter = "Videos (*.mp4;*.mkv;*.mov;*.avi)|*.mp4;*.mkv;*.mov;*.avi",
            InitialDirectory = Directory.Exists(carpetaVideos) ? carpetaVideos : string.Empty
        };

        return dialogo.ShowDialog() == true ? dialogo.FileName : null;
    }

    public string? GuardarVideoProcesado(string nombreSugerido, string? carpetaInicial = null)
    {
        var carpeta = !string.IsNullOrWhiteSpace(carpetaInicial) && Directory.Exists(carpetaInicial)
            ? carpetaInicial
            : Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);

        var dialogo = new SaveFileDialog
        {
            Title = "Guardar video procesado",
            Filter = "Video MP4 (*.mp4)|*.mp4",
            DefaultExt = ".mp4",
            FileName = nombreSugerido,
            InitialDirectory = Directory.Exists(carpeta) ? carpeta : string.Empty
        };

        return dialogo.ShowDialog() == true ? dialogo.FileName : null;
    }
}