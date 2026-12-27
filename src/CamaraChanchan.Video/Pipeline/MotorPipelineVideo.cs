using CamaraChanchan.Core.Contracts;
using CamaraChanchan.Core.Models;

namespace CamaraChanchan.Video.Pipeline;

public sealed class MotorPipelineVideo : IPipelineVideo
{
    private readonly Lock _configLock = new();
    private readonly Lock _procesamientoLock = new();
    private readonly FiltroSuavizadoPiel _filtroSuavizado = new();
    private readonly FiltroReemplazoFondo _filtroFondo;

    private ConfiguracionEfectos _configuracion = new();
    private byte[] _bufferSalida = [];
    private FotogramaVideo? _fotogramaSalida;
    private bool _disposed;

    public MotorPipelineVideo(ISegmentadorFondo segmentador)
    {
        _filtroFondo = new FiltroReemplazoFondo(segmentador);
    }

    public ConfiguracionEfectos ConfiguracionActual
    {
        get
        {
            lock (_configLock)
            {
                return _configuracion;
            }
        }
    }

    public void ActualizarConfiguracion(ConfiguracionEfectos configuracion)
    {
        lock (_configLock)
        {
            _configuracion = configuracion;
        }
    }

    public FotogramaVideo Procesar(FotogramaVideo entrada)
    {
        var config = ConfiguracionActual;

        // Camino rápido: cero copias si no hay efectos encendidos
        if (!config.SuavizadoPielActivo && !config.ReemplazoFondoActivo)
            return entrada;

        lock (_procesamientoLock)
        {
            if (_disposed)
                return entrada;

            var totalBytes = entrada.DatosBgr24.Length;
            if (_bufferSalida.Length != totalBytes ||
                _fotogramaSalida is null ||
                _fotogramaSalida.Ancho != entrada.Ancho ||
                _fotogramaSalida.Alto != entrada.Alto)
            {
                _bufferSalida = new byte[totalBytes];
                _fotogramaSalida = new FotogramaVideo
                {
                    DatosBgr24 = _bufferSalida,
                    Ancho = entrada.Ancho,
                    Alto = entrada.Alto,
                    Stride = entrada.Stride
                };
            }

            Buffer.BlockCopy(entrada.DatosBgr24, 0, _bufferSalida, 0, totalBytes);

            // Paso 1: Suavizado de piel
            if (config.SuavizadoPielActivo && config.IntensidadSuavizado > 0)
            {
                _filtroSuavizado.Aplicar(
                    _bufferSalida,
                    entrada.Ancho,
                    entrada.Alto,
                    entrada.Stride,
                    config.IntensidadSuavizado);
            }

            // Paso 2: Reemplazo de fondo por IA (DirectML)
            if (config.ReemplazoFondoActivo)
            {
                _filtroFondo.Aplicar(
                    _bufferSalida,
                    entrada.Ancho,
                    entrada.Alto,
                    entrada.Stride,
                    config.TipoFondo,
                    config.RutaFondo,
                    config.UmbralRecorte,
                    config.SuavizadoBorde);
            }

            return _fotogramaSalida;
        }
    }

    public void Dispose()
    {
        lock (_procesamientoLock)
        {
            if (_disposed)
                return;

            _disposed = true;
            _filtroSuavizado.Dispose();
            _filtroFondo.Dispose();
        }
    }
}