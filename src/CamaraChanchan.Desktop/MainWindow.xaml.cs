using System.Windows;
using System.Windows.Interop;
using CamaraChanchan.Core.Contracts;
using CamaraChanchan.Desktop.ViewModels;

namespace CamaraChanchan.Desktop;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly IGestorAtajosGlobales _gestorAtajos;

    public MainWindow(MainViewModel viewModel, IGestorAtajosGlobales gestorAtajos)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _gestorAtajos = gestorAtajos;
        DataContext = viewModel;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var handle = new WindowInteropHelper(this).Handle;
        _gestorAtajos.Inicializar(handle);
        _viewModel.InicializarAtajosGlobales();
    }
}