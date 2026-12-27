using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CamaraChanchan.Core.Contracts;
using CamaraChanchan.Core.Enums;
using CamaraChanchan.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CamaraChanchan.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly ICapturadorCamara _capturador;
    private readonly IMonitorGpu _monitorGpu;
    private readonly Lock _bufferLock = new();

    private byte[] _bufferStaging = [];
    private int _stagingAncho;
    private int _stagingAlto;
    private int _stagingStride;
    private int _renderPendiente;

    [ObservableProperty]
    private string _tituloAplicacion = "Cámara Chanchan v1.0";

    [ObservableProperty]
    private string _estadoSistema = "Listo — Selecciona una cámara y presiona Iniciar";

    [ObservableProperty]
    private string _textoFps = "0.0";

    [ObservableProperty]
    private string _textoTelemetriaGpu = "GPU --%  ·  VRAM -- GB";

    [ObservableProperty]
    private DispositivoCamara? _camaraSeleccionada;

    [ObservableProperty]
    private ConfiguracionVideo _resolucionSeleccionada = ConfiguracionVideo.PresetsPredeterminados[0];

    [ObservableProperty]
    private WriteableBitmap? _imagenVistaPrevia;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoBotonInicio))]
    private bool _estaActiva;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EscalaEspejoX))]
    private bool _modoEspejo = true;

    [ObservableProperty]
    private bool _mostrarAvisoEstado = true;

    [ObservableProperty]
    private string _mensajeOverlay = "Cámara detenida";

    public ObservableCollection<DispositivoCamara> Camaras { get; } = [];
    public IReadOnlyList<ConfiguracionVideo> Resoluciones => ConfiguracionVideo.PresetsPredeterminados;

    public string TextoBotonInicio => EstaActiva ? "Detener cámara" : "Iniciar cámara";
    public double EscalaEspejoX => ModoEspejo ? -1.0 : 1.0;

    public MainViewModel(ICapturadorCamara capturador, IMonitorGpu monitorGpu)
    {
        _capturador = capturador;
        _monitorGpu = monitorGpu;

        _capturador.FotogramaCapturado += OnFotogramaCapturado;
        _capturador.EstadoCambiado += OnEstadoCambiado;
        _capturador.FpsActualizado += OnFpsActualizado;

        _monitorGpu.TelemetriaActualizada += OnTelemetriaGpuActualizada;
        _monitorGpu.Iniciar();

        RefrescarCamaras();
    }

    [RelayCommand]
    private void RefrescarCamaras()
    {
        var indiceAnterior = CamaraSeleccionada?.Indice;
        Camaras.Clear();

        foreach (var dispositivo in _capturador.ListarDispositivos())
        {
            Camaras.Add(dispositivo);
        }

        CamaraSeleccionada = Camaras.FirstOrDefault(c => c.Indice == indiceAnterior)
                             ?? Camaras.FirstOrDefault();

        if (Camaras.Count == 0)
        {
            EstadoSistema = "No se detectaron cámaras conectadas";
            MensajeOverlay = "Conecta una cámara y presiona Refrescar";
        }
    }

    [RelayCommand]
    private async Task AlternarCamaraAsync()
    {
        if (EstaActiva)
        {
            await _capturador.DetenerAsync();
            return;
        }

        if (CamaraSeleccionada is null)
        {
            EstadoSistema = "Selecciona primero una cámara física";
            return;
        }

        await _capturador.IniciarAsync(CamaraSeleccionada.Indice, ResolucionSeleccionada);
    }

    [RelayCommand]
    private void AbrirAjustesCamara()
    {
        if (!_capturador.AbrirAjustesNativos())
        {
            EstadoSistema = "Inicia la cámara primero para abrir sus ajustes nativos";
        }
    }

    private void OnFotogramaCapturado(FotogramaVideo fotograma)
    {
        lock (_bufferLock)
        {
            if (_bufferStaging.Length != fotograma.DatosBgr24.Length)
            {
                _bufferStaging = new byte[fotograma.DatosBgr24.Length];
            }

            Buffer.BlockCopy(fotograma.DatosBgr24, 0, _bufferStaging, 0, fotograma.DatosBgr24.Length);
            _stagingAncho = fotograma.Ancho;
            _stagingAlto = fotograma.Alto;
            _stagingStride = fotograma.Stride;
        }

        if (Interlocked.Exchange(ref _renderPendiente, 1) == 0)
        {
            Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Render, RenderizarCuadro);
        }
    }

    private void RenderizarCuadro()
    {
        Interlocked.Exchange(ref _renderPendiente, 0);

        if (!EstaActiva)
            return;

        lock (_bufferLock)
        {
            if (_stagingAncho <= 0 || _stagingAlto <= 0 || _bufferStaging.Length == 0)
                return;

            if (ImagenVistaPrevia is null ||
                ImagenVistaPrevia.PixelWidth != _stagingAncho ||
                ImagenVistaPrevia.PixelHeight != _stagingAlto)
            {
                ImagenVistaPrevia = new WriteableBitmap(
                    _stagingAncho,
                    _stagingAlto,
                    96,
                    96,
                    PixelFormats.Bgr24,
                    null);
            }

            var rect = new Int32Rect(0, 0, _stagingAncho, _stagingAlto);
            ImagenVistaPrevia.WritePixels(rect, _bufferStaging, _stagingStride, 0);
        }
    }

    private void OnEstadoCambiado(EstadoCamara estado, string mensaje)
    {
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            EstadoSistema = mensaje;
            EstaActiva = estado == EstadoCamara.Activa;
            MostrarAvisoEstado = estado != EstadoCamara.Activa;

            if (estado != EstadoCamara.Activa)
            {
                ImagenVistaPrevia = null;
                TextoFps = "0.0";
                MensajeOverlay = estado switch
                {
                    EstadoCamara.Iniciando => "Iniciando señal de cámara...",
                    EstadoCamara.Ocupada => "Cámara ocupada por otra aplicación",
                    EstadoCamara.Desconectada => "Cámara desconectada",
                    _ => "Cámara detenida"
                };
            }
        });
    }

    private void OnFpsActualizado(double fps)
    {
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            TextoFps = $"{fps:0.0}";
        });
    }

    private void OnTelemetriaGpuActualizada(TelemetriaGpu telemetria)
    {
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            TextoTelemetriaGpu = telemetria.Disponible
                ? $"GPU {telemetria.PorcentajeUso:0}%  ·  VRAM {telemetria.VramUsadaGb:0.0} GB"
                : "GPU N/D  ·  VRAM N/D";
        });
    }
}