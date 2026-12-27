using System.Windows;
using CamaraChanchan.Core.Contracts;
using CamaraChanchan.Desktop.Services;
using CamaraChanchan.Desktop.ViewModels;
using CamaraChanchan.Infrastructure.Automation;
using CamaraChanchan.Infrastructure.Persistence;
using CamaraChanchan.Infrastructure.Telemetry;
using CamaraChanchan.Video.AI;
using CamaraChanchan.Video.Capture;
using CamaraChanchan.Video.Files;
using CamaraChanchan.Video.Pipeline;
using CamaraChanchan.Video.VirtualCamera;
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
        // Servicios de video, IA, cámara virtual, archivos e infraestructura
        services.AddSingleton<ICapturadorCamara, OpenCvCapturadorCamara>();
        services.AddSingleton<ISegmentadorFondo, OnnxDirectMlSegmentadorFondo>();
        services.AddSingleton<IPipelineVideo, MotorPipelineVideo>();
        services.AddSingleton<ISalidaCamaraVirtual, SalidaCamaraVirtualWindows>();
        services.AddSingleton<IProcesadorArchivoVideo, ProcesadorArchivoMp4>();
        services.AddSingleton<IMonitorGpu, WindowsGpuMonitor>();
        services.AddSingleton<IAlmacenPerfil, AlmacenPerfilJson>();
        services.AddSingleton<IGestorAtajosGlobales, GestorAtajosGlobalesWindows>();
        services.AddSingleton<IServidorAutomatizacionLocal, ServidorAutomatizacionHttp>();
        services.AddSingleton<IDialogoArchivos, DialogoArchivosWindows>();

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
        var vm = _serviceProvider.GetService<MainViewModel>();
        vm?.PrepararCierre();

        _serviceProvider.GetService<IGestorAtajosGlobales>()?.LiberarAtajos();
        _serviceProvider.GetService<IServidorAutomatizacionLocal>()?.Detener();
        _serviceProvider.GetService<ICapturadorCamara>()?.DetenerAsync().GetAwaiter().GetResult();
        _serviceProvider.GetService<ISalidaCamaraVirtual>()?.Detener();
        _serviceProvider.GetService<IMonitorGpu>()?.Detener();

        _serviceProvider.Dispose();
        base.OnExit(e);
    }
}