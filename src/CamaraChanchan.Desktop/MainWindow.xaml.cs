using System.Windows;
using CamaraChanchan.Desktop.ViewModels;

namespace CamaraChanchan.Desktop;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}