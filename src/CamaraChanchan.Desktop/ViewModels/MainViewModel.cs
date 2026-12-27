using CommunityToolkit.Mvvm.ComponentModel;

namespace CamaraChanchan.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    [ObservableProperty]
    private string _tituloAplicacion = "Cámara Chanchan v1.0";

    [ObservableProperty]
    private string _estadoSistema = "Arquitectura lista (.NET 11) — Sin cámara conectada";
}