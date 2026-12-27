using System.Collections.ObjectModel;
using System.Diagnostics;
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
    private readonly IProcesadorArchivoVideo _procesadorArchivo;
    private readonly IMonitorGpu _monitorGpu;
    private readonly IAlmacenPerfil _almacenPerfil;
    private readonly IDialogoArchivos _dialogoArchivos;
    private readonly DispatcherTimer _timerGuardadoPerfil;
    private readonly Lock _bufferLock = new();

    private byte[] _bufferProcesado = [];
    private byte[] _bufferComparador = [];
    private int _stagingAncho;
    private int _stagingAlto;
    private int _stagingStride;
    private int _renderPendiente;
    private bool _renderUsarComparador;

    private string? _rutaModeloActual;
    private bool _cargandoPerfil;
    private bool _usuarioDetuvoManualmente;
    private string? _nombreCamaraReconexion;
    private int _indiceCamaraReconexion;
    private CancellationTokenSource? _reconexionCts;
    private CancellationTokenSource? _procesoArchivoCts;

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
    [NotifyPropertyChangedFor(nameof(EsSeccionArchivos))]
    private string _seccionActiva = "Camara";

    [ObservableProperty]
    private DispositivoCamara? _camaraSeleccionada;

    [ObservableProperty]
    private ConfiguracionVideo _resolucionSeleccionada = ConfiguracionVideo.PresetsPredeterminados[0];

    [ObservableProperty]
    private WriteableBitmap? _imagenVistaPrevia;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoBotonInicio))]
    [NotifyPropertyChangedFor(nameof(EstaActivaOReintentando))]
    private bool _estaActiva;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoBotonInicio))]
    [NotifyPropertyChangedFor(nameof(EstaActivaOReintentando))]
    private bool _estaReintentando;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EscalaEspejoX))]
    private bool _modoEspejo = true;

    [ObservableProperty]
    private bool _reconexionAutomaticaActiva = true;

    [ObservableProperty]
    private bool _comparadorActivo;

    [ObservableProperty]
    private int _posicionComparador = 50;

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
    [NotifyPropertyChangedFor(nameof(ResumenEfectosArchivo))]
    private bool _suavizadoPielActivo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenEfectosArchivo))]
    private int _intensidadSuavizado = 45;

    // Controles de Reemplazo de fondo IA
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenEfectosArchivo))]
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
    [NotifyPropertyChangedFor(nameof(ResumenEfectosArchivo))]
    private string _nombreFondoActual = "Ningún fondo seleccionado";

    // Controles de Procesador de Archivos MP4
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeProcesarArchivo))]
    private string? _rutaVideoEntrada;

    [ObservableProperty]
    private string _nombreVideoEntrada = "Ningún archivo seleccionado";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeProcesarArchivo))]
    private string? _rutaVideoSalida;

    [ObservableProperty]
    private string _nombreVideoSalida = "Se generará junto al archivo original";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeProcesarArchivo))]
    private bool _procesandoArchivo;

    [ObservableProperty]
    private double _progresoArchivo;

    [ObservableProperty]
    private string _estadoArchivo = "Listo para procesar un video MP4";

    [ObservableProperty]
    private string _estadoMotorAudioMp4 = string.Empty;

    [ObservableProperty]
    private bool _archivoExportadoListo;

    public ObservableCollection<DispositivoCamara> Camaras { get; } = [];
    public IReadOnlyList<ConfiguracionVideo> Resoluciones => ConfiguracionVideo.PresetsPredeterminados;

    public bool EstaActivaOReintentando => EstaActiva || EstaReintentando;

    public string TextoBotonInicio => EstaActiva
        ? "Detener cámara"
        : (EstaReintentando ? "Cancelar reconexión" : "Iniciar cámara");

    public double EscalaEspejoX => ModoEspejo ? -1.0 : 1.0;
    public bool EsSeccionCamara => SeccionActiva == "Camara";
    public bool EsSeccionEfectos => SeccionActiva == "Efectos";
    public bool EsSeccionArchivos => SeccionActiva == "Archivos";

    public bool PuedeProcesarArchivo =>
        !ProcesandoArchivo &&
        !string.IsNullOrWhiteSpace(RutaVideoEntrada) &&
        !string.IsNullOrWhiteSpace(RutaVideoSalida);

    public string ResumenEfectosArchivo
    {
        get
        {
            var activos = new List<string>();
            if (SuavizadoPielActivo && IntensidadSuavizado > 0)
                activos.Add($"Suavizado de piel ({IntensidadSuavizado}%)");

            if (ReemplazoFondoActivo && TipoFondoSeleccionado != TipoFondo.Ninguno && !string.IsNullOrWhiteSpace(RutaFondoSeleccionado))
                activos.Add($"Fondo virtual ({NombreFondoActual})");

            return activos.Count == 0
                ? "Sin efectos activos — Actívalos primero en la pestaña Efectos"
                : string.Join(" · ", activos);
        }
    }

    public MainViewModel(
        ICapturadorCamara capturador,
        IPipelineVideo pipeline,
        ISegmentadorFondo segmentador,
        ISalidaCamaraVirtual salidaVirtual,
        IProcesadorArchivoVideo procesadorArchivo,
        IMonitorGpu monitorGpu,
        IAlmacenPerfil almacenPerfil,
        IDialogoArchivos dialogoArchivos)
    {
        _capturador = capturador;
        _pipeline = pipeline;
        _segmentador = segmentador;
        _salidaVirtual = salidaVirtual;
        _procesadorArchivo = procesadorArchivo;
        _monitorGpu = monitorGpu;
        _almacenPerfil = almacenPerfil;
        _dialogoArchivos = dialogoArchivos;
        _perfilModeloSeleccionado = PerfilesModelo[0];

        _timerGuardadoPerfil = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(400)
        };
        _timerGuardadoPerfil.Tick += (_, _) =>
        {
            _timerGuardadoPerfil.Stop();
            GuardarPerfilInmediato();
        };

        _capturador.FotogramaCapturado += OnFotogramaCapturado;
        _capturador.EstadoCambiado += OnEstadoCambiado;
        _capturador.FpsActualizado += OnFpsActualizado;

        _salidaVirtual.EstadoCambiado += OnEstadoCamaraVirtualCambiado;

        _monitorGpu.TelemetriaActualizada += OnTelemetriaGpuActualizada;
        _monitorGpu.Iniciar();

        ActualizarEstadoFfmpeg();
        RefrescarCamaras();
        CargarPerfilGuardado();
        SincronizarEfectos();
    }

    public void PrepararCierre()
    {
        _usuarioDetuvoManualmente = true;
        CancelarReconexion();
        CancelarProcesoArchivo();
        _timerGuardadoPerfil.Stop();
        GuardarPerfilInmediato();
    }

    partial void OnCamaraSeleccionadaChanged(DispositivoCamara? value) => ProgramarGuardadoPerfil();
    partial void OnResolucionSeleccionadaChanged(ConfiguracionVideo value) => ProgramarGuardadoPerfil();
    partial void OnModoEspejoChanged(bool value) => ProgramarGuardadoPerfil();
    partial void OnReconexionAutomaticaActivaChanged(bool value)
    {
        if (!value) CancelarReconexion();
        ProgramarGuardadoPerfil();
    }

    partial void OnSuavizadoPielActivoChanged(bool value)
    {
        SincronizarEfectos();
        ProgramarGuardadoPerfil();
    }

    partial void OnIntensidadSuavizadoChanged(int value)
    {
        SincronizarEfectos();
        ProgramarGuardadoPerfil();
    }

    partial void OnReemplazoFondoActivoChanged(bool value)
    {
        SincronizarEfectos();
        ProgramarGuardadoPerfil();
    }

    partial void OnUmbralRecorteChanged(int value)
    {
        SincronizarEfectos();
        ProgramarGuardadoPerfil();
    }

    partial void OnSuavizadoBordeChanged(int value)
    {
        SincronizarEfectos();
        ProgramarGuardadoPerfil();
    }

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
        if (_cargandoPerfil)
            return;

        if (!string.IsNullOrWhiteSpace(_rutaModeloActual) && File.Exists(_rutaModeloActual))
        {
            CargarModeloDesdeRuta(_rutaModeloActual, value.Perfil);
        }

        ProgramarGuardadoPerfil();
    }

    private void ActualizarEstadoFfmpeg()
    {
        EstadoMotorAudioMp4 = _procesadorArchivo.FfmpegDisponible
            ? "FFmpeg detectado · Exporta H.264 conservando audio original"
            : "FFmpeg no detectado · Exportará solo video (instala FFmpeg para audio)";
    }

    private void CargarPerfilGuardado()
    {
        _cargandoPerfil = true;
        try
        {
            var perfil = _almacenPerfil.Cargar();

            ModoEspejo = perfil.ModoEspejo;
            ReconexionAutomaticaActiva = perfil.ReconexionAutomaticaActiva;
            SuavizadoPielActivo = perfil.SuavizadoPielActivo;
            IntensidadSuavizado = Math.Clamp(perfil.IntensidadSuavizado, 0, 100);
            UmbralRecorte = Math.Clamp(perfil.UmbralRecorte, 0, 100);
            SuavizadoBorde = Math.Clamp(perfil.SuavizadoBorde, 0, 100);

            var opcionPerfil = PerfilesModelo.FirstOrDefault(p => p.Perfil == perfil.PerfilModeloIa);
            if (opcionPerfil is not null)
            {
                PerfilModeloSeleccionado = opcionPerfil;
            }

            if (!string.IsNullOrWhiteSpace(perfil.EtiquetaResolucion))
            {
                var preset = Resoluciones.FirstOrDefault(r =>
                    string.Equals(r.Etiqueta, perfil.EtiquetaResolucion, StringComparison.OrdinalIgnoreCase));
                if (preset is not null)
                {
                    ResolucionSeleccionada = preset;
                }
            }

            if (Camaras.Count > 0)
            {
                var camaraGuardada = !string.IsNullOrWhiteSpace(perfil.NombreUltimaCamara)
                    ? Camaras.FirstOrDefault(c => string.Equals(c.Nombre, perfil.NombreUltimaCamara, StringComparison.OrdinalIgnoreCase))
                    : null;

                camaraGuardada ??= Camaras.FirstOrDefault(c => c.Indice == perfil.IndiceUltimaCamara);
                if (camaraGuardada is not null)
                {
                    CamaraSeleccionada = camaraGuardada;
                }
            }

            var modeloCargado = false;
            if (!string.IsNullOrWhiteSpace(perfil.RutaModeloIa) && File.Exists(perfil.RutaModeloIa))
            {
                CargarModeloDesdeRuta(perfil.RutaModeloIa, PerfilModeloSeleccionado.Perfil);
                modeloCargado = ModeloIaCargado;
            }

            if (!modeloCargado)
            {
                IntentarAutocargarModelo();
            }

            if (perfil.TipoFondo != TipoFondo.Ninguno &&
                !string.IsNullOrWhiteSpace(perfil.RutaFondo) &&
                File.Exists(perfil.RutaFondo))
            {
                TipoFondoSeleccionado = perfil.TipoFondo;
                RutaFondoSeleccionado = perfil.RutaFondo;
                NombreFondoActual = perfil.TipoFondo == TipoFondo.Imagen
                    ? $"Imagen: {Path.GetFileName(perfil.RutaFondo)}"
                    : $"Video: {Path.GetFileName(perfil.RutaFondo)}";
                ReemplazoFondoActivo = perfil.ReemplazoFondoActivo && ModeloIaCargado;
            }
            else
            {
                TipoFondoSeleccionado = TipoFondo.Ninguno;
                RutaFondoSeleccionado = null;
                NombreFondoActual = "Ningún fondo seleccionado";
                ReemplazoFondoActivo = false;
            }
        }
        finally
        {
            _cargandoPerfil = false;
        }
    }

    private void ProgramarGuardadoPerfil()
    {
        if (_cargandoPerfil)
            return;

        _timerGuardadoPerfil.Stop();
        _timerGuardadoPerfil.Start();
    }

    private void GuardarPerfilInmediato()
    {
        if (_cargandoPerfil)
            return;

        var perfil = new PerfilUsuario
        {
            NombreUltimaCamara = CamaraSeleccionada?.Nombre,
            IndiceUltimaCamara = CamaraSeleccionada?.Indice ?? 0,
            EtiquetaResolucion = ResolucionSeleccionada.Etiqueta,
            ModoEspejo = ModoEspejo,
            ReconexionAutomaticaActiva = ReconexionAutomaticaActiva,
            SuavizadoPielActivo = SuavizadoPielActivo,
            IntensidadSuavizado = IntensidadSuavizado,
            ReemplazoFondoActivo = ReemplazoFondoActivo,
            TipoFondo = TipoFondoSeleccionado,
            RutaFondo = RutaFondoSeleccionado,
            UmbralRecorte = UmbralRecorte,
            SuavizadoBorde = SuavizadoBorde,
            RutaModeloIa = _rutaModeloActual,
            PerfilModeloIa = PerfilModeloSeleccionado.Perfil
        };

        _almacenPerfil.Guardar(perfil);
    }

    private ConfiguracionEfectos ConstruirConfiguracionEfectos() => new()
    {
        SuavizadoPielActivo = SuavizadoPielActivo,
        IntensidadSuavizado = IntensidadSuavizado,
        ReemplazoFondoActivo = ReemplazoFondoActivo,
        TipoFondo = TipoFondoSeleccionado,
        RutaFondo = RutaFondoSeleccionado,
        UmbralRecorte = UmbralRecorte,
        SuavizadoBorde = SuavizadoBorde
    };

    private void SincronizarEfectos()
    {
        _pipeline.ActualizarConfiguracion(ConstruirConfiguracionEfectos());
        OnPropertyChanged(nameof(ResumenEfectosArchivo));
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
        ProgramarGuardadoPerfil();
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
        ProgramarGuardadoPerfil();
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
        ProgramarGuardadoPerfil();
    }

    [RelayCommand]
    private void QuitarFondo()
    {
        ReemplazoFondoActivo = false;
        TipoFondoSeleccionado = TipoFondo.Ninguno;
        RutaFondoSeleccionado = null;
        NombreFondoActual = "Ningún fondo seleccionado";
        SincronizarEfectos();
        ProgramarGuardadoPerfil();
    }

    // Comandos del Procesador de Archivos MP4
    [RelayCommand]
    private void SeleccionarVideoEntrada()
    {
        var ruta = _dialogoArchivos.SeleccionarVideoEntrada();
        if (string.IsNullOrWhiteSpace(ruta))
            return;

        RutaVideoEntrada = ruta;
        NombreVideoEntrada = Path.GetFileName(ruta);
        ArchivoExportadoListo = false;
        ProgresoArchivo = 0;

        var carpeta = Path.GetDirectoryName(ruta) ?? string.Empty;
        var baseNombre = Path.GetFileNameWithoutExtension(ruta);
        var salidaSugerida = Path.Combine(carpeta, $"{baseNombre}_chanchan.mp4");

        RutaVideoSalida = salidaSugerida;
        NombreVideoSalida = Path.GetFileName(salidaSugerida);
        EstadoArchivo = "Archivo cargado — Listo para procesar";
        ActualizarEstadoFfmpeg();
    }

    [RelayCommand]
    private void SeleccionarVideoSalida()
    {
        var sugerido = !string.IsNullOrWhiteSpace(RutaVideoSalida)
            ? Path.GetFileName(RutaVideoSalida)
            : "video_chanchan.mp4";

        var carpeta = !string.IsNullOrWhiteSpace(RutaVideoEntrada)
            ? Path.GetDirectoryName(RutaVideoEntrada)
            : null;

        var ruta = _dialogoArchivos.GuardarVideoProcesado(sugerido, carpeta);
        if (string.IsNullOrWhiteSpace(ruta))
            return;

        RutaVideoSalida = ruta;
        NombreVideoSalida = Path.GetFileName(ruta);
    }

    [RelayCommand]
    private async Task ProcesarVideoArchivoAsync()
    {
        if (!PuedeProcesarArchivo || RutaVideoEntrada is null || RutaVideoSalida is null)
            return;

        ActualizarEstadoFfmpeg();
        ArchivoExportadoListo = false;
        ProcesandoArchivo = true;
        ProgresoArchivo = 0;
        EstadoArchivo = "Iniciando procesamiento de video...";
        EstadoSistema = $"Procesando archivo: {NombreVideoEntrada}";

        _procesoArchivoCts?.Dispose();
        _procesoArchivoCts = new CancellationTokenSource();

        var progreso = new Progress<ProgresoProcesamientoVideo>(p =>
        {
            ProgresoArchivo = p.Porcentaje;
            EstadoArchivo = p.Mensaje;
        });

        try
        {
            var resultado = await _procesadorArchivo.ProcesarAsync(
                RutaVideoEntrada,
                RutaVideoSalida,
                ConstruirConfiguracionEfectos(),
                progreso,
                _procesoArchivoCts.Token);

            EstadoArchivo = resultado.Mensaje;
            EstadoSistema = resultado.Mensaje;
            ArchivoExportadoListo = resultado.Exito && File.Exists(resultado.RutaSalida);
            if (resultado.Exito)
            {
                ProgresoArchivo = 100;
            }
        }
        finally
        {
            ProcesandoArchivo = false;
            _procesoArchivoCts?.Dispose();
            _procesoArchivoCts = null;
        }
    }

    [RelayCommand]
    private void CancelarProcesoArchivo()
    {
        if (_procesoArchivoCts is null)
            return;

        try
        {
            EstadoArchivo = "Cancelando procesamiento...";
            _procesoArchivoCts.Cancel();
        }
        catch
        {
            // Ignorar si ya fue cancelado.
        }
    }

    [RelayCommand]
    private void AbrirCarpetaSalidaArchivo()
    {
        if (string.IsNullOrWhiteSpace(RutaVideoSalida) || !File.Exists(RutaVideoSalida))
            return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{RutaVideoSalida}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            EstadoArchivo = $"No se pudo abrir la carpeta: {ex.Message}";
        }
    }

    [RelayCommand]
    private void CapturarFoto()
    {
        byte[] copiaBgr;
        int ancho;
        int alto;
        int stride;

        lock (_bufferLock)
        {
            if (!EstaActiva || _stagingAncho <= 0 || _stagingAlto <= 0 || _bufferProcesado.Length == 0)
            {
                EstadoSistema = "Inicia la cámara primero para tomar una captura";
                return;
            }

            ancho = _stagingAncho;
            alto = _stagingAlto;
            stride = _stagingStride;
            copiaBgr = new byte[_bufferProcesado.Length];
            Buffer.BlockCopy(_bufferProcesado, 0, copiaBgr, 0, copiaBgr.Length);
        }

        var nombreSugerido = $"CamaraChanchan_{DateTime.Now:yyyyMMdd_HHmmss}.png";
        var rutaDestino = _dialogoArchivos.GuardarCapturaImagen(nombreSugerido);
        if (string.IsNullOrWhiteSpace(rutaDestino))
            return;

        try
        {
            var bitmap = BitmapSource.Create(
                ancho,
                alto,
                96,
                96,
                PixelFormats.Bgr24,
                null,
                copiaBgr,
                stride);

            BitmapEncoder encoder = Path.GetExtension(rutaDestino).ToLowerInvariant() is ".jpg" or ".jpeg"
                ? new JpegBitmapEncoder { QualityLevel = 95 }
                : new PngBitmapEncoder();

            encoder.Frames.Add(BitmapFrame.Create(bitmap));

            using var archivo = new FileStream(rutaDestino, FileMode.Create, FileAccess.Write);
            encoder.Save(archivo);

            EstadoSistema = $"Captura guardada: {Path.GetFileName(rutaDestino)}";
        }
        catch (Exception ex)
        {
            EstadoSistema = $"No se pudo guardar la captura: {ex.Message}";
        }
    }

    [RelayCommand]
    private void CambiarSeccion(string seccion)
    {
        SeccionActiva = seccion;
        if (seccion == "Archivos")
        {
            ActualizarEstadoFfmpeg();
        }
    }

    [RelayCommand]
    private void RefrescarCamaras()
    {
        var nombreAnterior = CamaraSeleccionada?.Nombre;
        var indiceAnterior = CamaraSeleccionada?.Indice;
        Camaras.Clear();

        foreach (var dispositivo in _capturador.ListarDispositivos())
        {
            Camaras.Add(dispositivo);
        }

        CamaraSeleccionada = (!string.IsNullOrWhiteSpace(nombreAnterior)
                                ? Camaras.FirstOrDefault(c => string.Equals(c.Nombre, nombreAnterior, StringComparison.OrdinalIgnoreCase))
                                : null)
                             ?? Camaras.FirstOrDefault(c => c.Indice == indiceAnterior)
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
        if (EstaActiva || EstaReintentando)
        {
            _usuarioDetuvoManualmente = true;
            CancelarReconexion();
            await _capturador.DetenerAsync();
            return;
        }

        if (CamaraSeleccionada is null)
        {
            EstadoSistema = "Selecciona primero una cámara física";
            return;
        }

        _usuarioDetuvoManualmente = false;
        CancelarReconexion();

        _nombreCamaraReconexion = CamaraSeleccionada.Nombre;
        _indiceCamaraReconexion = CamaraSeleccionada.Indice;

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

    private void IniciarReconexionAutomatica(EstadoCamara motivo)
    {
        if (_usuarioDetuvoManualmente || !ReconexionAutomaticaActiva)
            return;

        if (EstaReintentando)
            return;

        CancelarReconexion();
        var cts = new CancellationTokenSource();
        _reconexionCts = cts;
        EstaReintentando = true;

        _ = EjecutarBucleReconexionAsync(motivo, cts.Token);
    }

    private async Task EjecutarBucleReconexionAsync(EstadoCamara motivoInicial, CancellationToken ct)
    {
        var motivoTexto = motivoInicial == EstadoCamara.Ocupada
            ? "Cámara ocupada por otra app"
            : "Cámara desconectada";

        var intento = 0;

        try
        {
            while (!ct.IsCancellationRequested)
            {
                intento++;

                for (var seg = 3; seg >= 1; seg--)
                {
                    if (ct.IsCancellationRequested)
                        return;

                    MensajeOverlay = $"{motivoTexto} — Reintentando en {seg}s...";
                    EstadoSistema = $"Reconexión automática (intento {intento}) · Libera o reconecta tu cámara";
                    await Task.Delay(1000, ct);
                }

                if (ct.IsCancellationRequested)
                    return;

                MensajeOverlay = $"Reconectando cámara (intento {intento})...";

                var dispositivos = _capturador.ListarDispositivos();
                var objetivo = (!string.IsNullOrWhiteSpace(_nombreCamaraReconexion)
                                    ? dispositivos.FirstOrDefault(d => string.Equals(d.Nombre, _nombreCamaraReconexion, StringComparison.OrdinalIgnoreCase))
                                    : null)
                               ?? dispositivos.FirstOrDefault(d => d.Indice == _indiceCamaraReconexion)
                               ?? dispositivos.FirstOrDefault();

                if (objetivo is null)
                    continue;

                RefrescarCamaras();
                CamaraSeleccionada = Camaras.FirstOrDefault(c => c.Indice == objetivo.Indice) ?? CamaraSeleccionada;

                var exito = await _capturador.IniciarAsync(objetivo.Indice, ResolucionSeleccionada, ct);
                if (exito)
                {
                    CancelarReconexion();
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Cancelación limpia por el usuario o al cerrar la app.
        }
        finally
        {
            if (ct.IsCancellationRequested)
            {
                EstaReintentando = false;
            }
        }
    }

    private void CancelarReconexion()
    {
        if (_reconexionCts is not null)
        {
            try
            {
                _reconexionCts.Cancel();
            }
            catch
            {
                // Ignorar si ya fue cancelado.
            }

            _reconexionCts.Dispose();
            _reconexionCts = null;
        }

        EstaReintentando = false;
    }

    private void OnFotogramaCapturado(FotogramaVideo fotograma)
    {
        var cuadroFinal = _pipeline.Procesar(fotograma);

        if (_salidaVirtual.EstaActiva)
        {
            _salidaVirtual.PublicarFotograma(cuadroFinal);
        }

        var usarComparador = ComparadorActivo;
        var posComparador = PosicionComparador;
        var espejoActivo = ModoEspejo;

        lock (_bufferLock)
        {
            var totalBytes = cuadroFinal.DatosBgr24.Length;
            if (_bufferProcesado.Length != totalBytes)
            {
                _bufferProcesado = new byte[totalBytes];
            }

            Buffer.BlockCopy(cuadroFinal.DatosBgr24, 0, _bufferProcesado, 0, totalBytes);
            _stagingAncho = cuadroFinal.Ancho;
            _stagingAlto = cuadroFinal.Alto;
            _stagingStride = cuadroFinal.Stride;

            if (usarComparador && fotograma.DatosBgr24.Length == totalBytes)
            {
                if (_bufferComparador.Length != totalBytes)
                {
                    _bufferComparador = new byte[totalBytes];
                }

                ComponerComparadorAntesDespues(
                    fotograma.DatosBgr24,
                    cuadroFinal.DatosBgr24,
                    _bufferComparador,
                    cuadroFinal.Ancho,
                    cuadroFinal.Alto,
                    cuadroFinal.Stride,
                    posComparador,
                    espejoActivo);

                _renderUsarComparador = true;
            }
            else
            {
                _renderUsarComparador = false;
            }
        }

        if (Interlocked.Exchange(ref _renderPendiente, 1) == 0)
        {
            Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Render, RenderizarCuadro);
        }
    }

    private static void ComponerComparadorAntesDespues(
        byte[] original,
        byte[] procesado,
        byte[] destino,
        int ancho,
        int alto,
        int stride,
        int porcentajeIzquierda,
        bool espejoHorizontal)
    {
        var pct = Math.Clamp(porcentajeIzquierda, 0, 100);
        var corteVisual = (int)Math.Round(ancho * (pct / 100.0));
        var corteX = espejoHorizontal ? (ancho - corteVisual) : corteVisual;
        var bytesIzquierda = Math.Clamp(corteX, 0, ancho) * 3;
        var bytesDerecha = Math.Max(0, (ancho * 3) - bytesIzquierda);

        var fuenteIzquierda = espejoHorizontal ? procesado : original;
        var fuenteDerecha = espejoHorizontal ? original : procesado;

        var lineaX = Math.Clamp(corteX, 1, Math.Max(1, ancho - 2));

        Parallel.For(0, alto, y =>
        {
            var inicioFila = y * stride;

            if (bytesIzquierda > 0)
            {
                Buffer.BlockCopy(fuenteIzquierda, inicioFila, destino, inicioFila, bytesIzquierda);
            }

            if (bytesDerecha > 0)
            {
                Buffer.BlockCopy(fuenteDerecha, inicioFila + bytesIzquierda, destino, inicioFila + bytesIzquierda, bytesDerecha);
            }

            for (var dx = -1; dx <= 1; dx++)
            {
                var idx = inicioFila + ((lineaX + dx) * 3);
                destino[idx] = 129;
                destino[idx + 1] = 185;
                destino[idx + 2] = 16;
            }
        });
    }

    private void RenderizarCuadro()
    {
        Interlocked.Exchange(ref _renderPendiente, 0);

        if (!EstaActiva)
            return;

        lock (_bufferLock)
        {
            var origen = _renderUsarComparador ? _bufferComparador : _bufferProcesado;
            if (_stagingAncho <= 0 || _stagingAlto <= 0 || origen.Length == 0)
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
            ImagenVistaPrevia.WritePixels(rect, origen, _stagingStride, 0);
        }
    }

    private void OnEstadoCambiado(EstadoCamara estado, string mensaje)
    {
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            EstadoSistema = mensaje;
            EstaActiva = estado == EstadoCamara.Activa;
            MostrarAvisoEstado = estado != EstadoCamara.Activa;

            if (estado == EstadoCamara.Activa)
            {
                CancelarReconexion();
                return;
            }

            ImagenVistaPrevia = null;
            TextoFps = "0.0";
            MensajeOverlay = estado switch
            {
                EstadoCamara.Iniciando => "Iniciando señal de cámara...",
                EstadoCamara.Ocupada => "Cámara ocupada por otra aplicación",
                EstadoCamara.Desconectada => "Cámara desconectada",
                _ => "Cámara detenida"
            };

            if (estado is EstadoCamara.Ocupada or EstadoCamara.Desconectada)
            {
                IniciarReconexionAutomatica(estado);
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