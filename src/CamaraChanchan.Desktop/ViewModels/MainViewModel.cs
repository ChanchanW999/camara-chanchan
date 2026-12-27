using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CamaraChanchan.Core.Contracts;
using CamaraChanchan.Core.Enums;
using CamaraChanchan.Core.Models;
using CamaraChanchan.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CamaraChanchan.Desktop.ViewModels;

public sealed record OpcionPerfilModelo(PerfilModeloIa Perfil, string Nombre)
{
    public override string ToString() => Nombre;
}

public partial class MainViewModel : ObservableObject
{
    private readonly ICapturadorCamara _capturador;
    private readonly IPipelineVideo _pipeline;
    private readonly ISegmentadorFondo _segmentador;
    private readonly ISalidaCamaraVirtual _salidaVirtual;
    private readonly IMonitorGpu _monitorGpu;
    private readonly IDialogoArchivos _dialogoArchivos;
    private readonly Lock _bufferLock = new();

    private byte[] _bufferStaging = [];
    private int _stagingAncho;
    private int _stagingAlto;
    private int _stagingStride;
    private int _renderPendiente;
    private string? _rutaModeloActual;

    public IReadOnlyList<OpcionPerfilModelo> PerfilesModelo { get; } =
    [
        new(PerfilModeloIa.Automatico, "Automático (por archivo)"),
        new(PerfilModeloIa.ModNet, "MODNet (Estudio · Apache 2.0)"),
        new(PerfilModeloIa.BiRefNet, "BiRefNet (Ultra · MIT)"),
        new(PerfilModeloIa.SelfieSegmenter, "Selfie Segmenter (Rápido)")
    ];

    [ObservableProperty]
    private string _tituloAplicacion = "Cámara Chanchan v1.0";

    [ObservableProperty]
    private string _estadoSistema = "Listo — Selecciona una cámara y presiona Iniciar";

    [ObservableProperty]
    private string _textoFps = "0.0";

    [ObservableProperty]
    private string _textoTelemetriaGpu = "GPU --%  ·  VRAM -- GB";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsSeccionCamara))]
    [NotifyPropertyChangedFor(nameof(EsSeccionEfectos))]
    private string _seccionActiva = "Camara";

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

    // Controles de Cámara Virtual (Windows 11)
    [ObservableProperty]
    private bool _camaraVirtualActiva;

    [ObservableProperty]
    private string _estadoCamaraVirtual = "Salida virtual apagada";

    [ObservableProperty]
    private string _etiquetaCamaraVirtual = "VCAM OFF";

    [ObservableProperty]
    private string _metricasCamaraVirtual = "0 cuadros publicados";

    // Controles de Suavizado de piel
    [ObservableProperty]
    private bool _suavizadoPielActivo;

    [ObservableProperty]
    private int _intensidadSuavizado = 45;

    // Controles de Reemplazo de fondo IA
    [ObservableProperty]
    private bool _reemplazoFondoActivo;

    [ObservableProperty]
    private bool _modeloIaCargado;

    [ObservableProperty]
    private string _estadoModeloIa = "Sin modelo ONNX cargado";

    [ObservableProperty]
    private OpcionPerfilModelo _perfilModeloSeleccionado;

    [ObservableProperty]
    private int _umbralRecorte = 45;

    [ObservableProperty]
    private int _suavizadoBorde = 30;

    [ObservableProperty]
    private TipoFondo _tipoFondoSeleccionado = TipoFondo.Ninguno;

    [ObservableProperty]
    private string? _rutaFondoSeleccionado;

    [ObservableProperty]
    private string _nombreFondoActual = "Ningún fondo seleccionado";

    public ObservableCollection<DispositivoCamara> Camaras { get; } = [];
    public IReadOnlyList<ConfiguracionVideo> Resoluciones => ConfiguracionVideo.PresetsPredeterminados;

    public string TextoBotonInicio => EstaActiva ? "Detener cámara" : "Iniciar cámara";
    public double EscalaEspejoX => ModoEspejo ? -1.0 : 1.0;
    public bool EsSeccionCamara => SeccionActiva == "Camara";
    public bool EsSeccionEfectos => SeccionActiva == "Efectos";

    public MainViewModel(
        ICapturadorCamara capturador,
        IPipelineVideo pipeline,
        ISegmentadorFondo segmentador,
        ISalidaCamaraVirtual salidaVirtual,
        IMonitorGpu monitorGpu,
        IDialogoArchivos dialogoArchivos)
    {
        _capturador = capturador;
        _pipeline = pipeline;
        _segmentador = segmentador;
        _salidaVirtual = salidaVirtual;
        _monitorGpu = monitorGpu;
        _dialogoArchivos = dialogoArchivos;
        _perfilModeloSeleccionado = PerfilesModelo[0];

        _capturador.FotogramaCapturado += OnFotogramaCapturado;
        _capturador.EstadoCambiado += OnEstadoCambiado;
        _capturador.FpsActualizado += OnFpsActualizado;

        _salidaVirtual.EstadoCambiado += OnEstadoCamaraVirtualCambiado;

        _monitorGpu.TelemetriaActualizada += OnTelemetriaGpuActualizada;
        _monitorGpu.Iniciar();

        IntentarAutocargarModelo();
        RefrescarCamaras();
        SincronizarEfectos();
    }

    partial void OnSuavizadoPielActivoChanged(bool value) => SincronizarEfectos();
    partial void OnIntensidadSuavizadoChanged(int value) => SincronizarEfectos();
    partial void OnReemplazoFondoActivoChanged(bool value) => SincronizarEfectos();
    partial void OnUmbralRecorteChanged(int value) => SincronizarEfectos();
    partial void OnSuavizadoBordeChanged(int value) => SincronizarEfectos();

    partial void OnCamaraVirtualActivaChanged(bool value)
    {
        if (value)
        {
            if (!_salidaVirtual.Iniciar())
            {
                CamaraVirtualActiva = false;
            }
        }
        else
        {
            _salidaVirtual.Detener();
        }
    }

    partial void OnPerfilModeloSeleccionadoChanged(OpcionPerfilModelo value)
    {
        if (!string.IsNullOrWhiteSpace(_rutaModeloActual) && File.Exists(_rutaModeloActual))
        {
            CargarModeloDesdeRuta(_rutaModeloActual, value.Perfil);
        }
    }

    private void SincronizarEfectos()
    {
        _pipeline.ActualizarConfiguracion(new ConfiguracionEfectos
        {
            SuavizadoPielActivo = SuavizadoPielActivo,
            IntensidadSuavizado = IntensidadSuavizado,
            ReemplazoFondoActivo = ReemplazoFondoActivo,
            TipoFondo = TipoFondoSeleccionado,
            RutaFondo = RutaFondoSeleccionado,
            UmbralRecorte = UmbralRecorte,
            SuavizadoBorde = SuavizadoBorde
        });
    }

    private void IntentarAutocargarModelo()
    {
        var carpetasCandidatas = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "models"),
            Path.Combine(Environment.CurrentDirectory, "models")
        };

        foreach (var carpeta in carpetasCandidatas)
        {
            if (!Directory.Exists(carpeta))
                continue;

            var archivos = Directory.GetFiles(carpeta, "*.onnx");
            if (archivos.Length == 0)
                continue;

            var mejorModelo = archivos
                .OrderBy(a => ObtenerPrioridadModelo(Path.GetFileName(a)))
                .First();

            CargarModeloDesdeRuta(mejorModelo, PerfilModeloSeleccionado.Perfil);
            return;
        }
    }

    private static int ObtenerPrioridadModelo(string nombreArchivo)
    {
        var n = nombreArchivo.ToLowerInvariant();
        if (n.Contains("modnet")) return 0;
        if (n.Contains("biref")) return 1;
        if (n.Contains("selfie")) return 2;
        return 3;
    }

    private void CargarModeloDesdeRuta(string ruta, PerfilModeloIa perfil)
    {
        if (_segmentador.CargarModelo(ruta, perfil))
        {
            _rutaModeloActual = ruta;
            ModeloIaCargado = true;
            EstadoModeloIa = $"{_segmentador.ProveedorActivo} · {_segmentador.PerfilActivo} · {Path.GetFileName(ruta)}";
            EstadoSistema = $"Modelo IA ({_segmentador.PerfilActivo}) listo en {_segmentador.ProveedorActivo}";
        }
        else
        {
            ModeloIaCargado = false;
            ReemplazoFondoActivo = false;
            EstadoModeloIa = "No se pudo cargar el modelo ONNX";
            EstadoSistema = "Error al cargar el archivo ONNX";
        }
    }

    [RelayCommand]
    private void CargarModeloIa()
    {
        var ruta = _dialogoArchivos.SeleccionarModeloOnnx();
        if (ruta is null)
            return;

        CargarModeloDesdeRuta(ruta, PerfilModeloSeleccionado.Perfil);
    }

    [RelayCommand]
    private void SeleccionarImagenFondo()
    {
        var ruta = _dialogoArchivos.SeleccionarImagenFondo();
        if (ruta is null)
            return;

        TipoFondoSeleccionado = TipoFondo.Imagen;
        RutaFondoSeleccionado = ruta;
        NombreFondoActual = $"Imagen: {Path.GetFileName(ruta)}";

        if (ModeloIaCargado)
        {
            ReemplazoFondoActivo = true;
        }

        SincronizarEfectos();
    }

    [RelayCommand]
    private void SeleccionarVideoFondo()
    {
        var ruta = _dialogoArchivos.SeleccionarVideoFondo();
        if (ruta is null)
            return;

        TipoFondoSeleccionado = TipoFondo.Video;
        RutaFondoSeleccionado = ruta;
        NombreFondoActual = $"Video: {Path.GetFileName(ruta)}";

        if (ModeloIaCargado)
        {
            ReemplazoFondoActivo = true;
        }

        SincronizarEfectos();
    }

    [RelayCommand]
    private void QuitarFondo()
    {
        ReemplazoFondoActivo = false;
        TipoFondoSeleccionado = TipoFondo.Ninguno;
        RutaFondoSeleccionado = null;
        NombreFondoActual = "Ningún fondo seleccionado";
        SincronizarEfectos();
    }

    [RelayCommand]
    private void CambiarSeccion(string seccion)
    {
        SeccionActiva = seccion;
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
        var cuadroFinal = _pipeline.Procesar(fotograma);

        if (_salidaVirtual.EstaActiva)
        {
            _salidaVirtual.PublicarFotograma(cuadroFinal);
        }

        lock (_bufferLock)
        {
            if (_bufferStaging.Length != cuadroFinal.DatosBgr24.Length)
            {
                _bufferStaging = new byte[cuadroFinal.DatosBgr24.Length];
            }

            Buffer.BlockCopy(cuadroFinal.DatosBgr24, 0, _bufferStaging, 0, cuadroFinal.DatosBgr24.Length);
            _stagingAncho = cuadroFinal.Ancho;
            _stagingAlto = cuadroFinal.Alto;
            _stagingStride = cuadroFinal.Stride;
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

    private void OnEstadoCamaraVirtualCambiado(
         CamaraChanchan.Core.Enums.EstadoCamaraVirtual estado,
         string mensaje)
    {
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            EstadoCamaraVirtual = mensaje;
            EstadoSistema = mensaje;
            EtiquetaCamaraVirtual = estado switch
            {
                CamaraChanchan.Core.Enums.EstadoCamaraVirtual.Activa => "VCAM EN VIVO",
                CamaraChanchan.Core.Enums.EstadoCamaraVirtual.PuenteSinProveedor => "VCAM PUENTE",
                CamaraChanchan.Core.Enums.EstadoCamaraVirtual.Error => "VCAM ERROR",
                _ => "VCAM OFF"
            };

            if (estado == CamaraChanchan.Core.Enums.EstadoCamaraVirtual.Detenida)
            {
                MetricasCamaraVirtual = "0 cuadros publicados";
            }
        });
    }

    private void OnFpsActualizado(double fps)
    {
        var cuadrosVcam = _salidaVirtual.CuadrosPublicados;
        var vcamActiva = _salidaVirtual.EstaActiva;

        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            TextoFps = $"{fps:0.0}";
            if (vcamActiva)
            {
                MetricasCamaraVirtual = $"{cuadrosVcam:N0} cuadros publicados en memoria";
            }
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