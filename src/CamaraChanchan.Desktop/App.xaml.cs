using System.Windows;
using CamaraChanchan.Core.Contracts;
using CamaraChanchan.Desktop.ViewModels;
using CamaraChanchan.Infrastructure.Telemetry;
using CamaraChanchan.Video.Capture;
using Microsoft.Extensions.DependencyInjection;

namespace CamaraChanchan.Desktop;

public partial class App : Application
{
    private readonly ServiceProvider _serviceProvider;

    public App()
    {
        var services = new ServiceCollection();
        ConfigureServices(services);
        _serviceProvider = services.BuildServiceProvider();
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        // Servicios de video e infraestructura
        services.AddSingleton<ICapturadorCamara, OpenCvCapturadorCamara>();
        services.AddSingleton<IMonitorGpu, WindowsGpuMonitor>();

        // ViewModels
        services.AddSingleton<MainViewModel>();

        // Ventanas
        services.AddSingleton<MainWindow>();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider.Dispose();
        base.OnExit(e);
    }
}