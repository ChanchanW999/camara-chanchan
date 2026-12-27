using Microsoft.Win32;

namespace CamaraChanchan.Desktop.Services;

public interface IDialogoArchivos
{
    string? SeleccionarModeloOnnx();
    string? SeleccionarImagenFondo();
    string? SeleccionarVideoFondo();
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
}