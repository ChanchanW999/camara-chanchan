using CamaraChanchan.Core.Models;

namespace CamaraChanchan.Core.Contracts;

public interface IProcesadorArchivoVideo
{
    bool FfmpegDisponible { get; }

    Task<ResultadoProcesamientoVideo> ProcesarAsync(
        string rutaEntrada,
        string rutaSalida,
        ConfiguracionEfectos efectos,
        IProgress<ProgresoProcesamientoVideo>? progreso = null,
        CancellationToken cancellationToken = default);
}