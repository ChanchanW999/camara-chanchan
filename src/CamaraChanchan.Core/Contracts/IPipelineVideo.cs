using CamaraChanchan.Core.Models;

namespace CamaraChanchan.Core.Contracts;

public interface IPipelineVideo : IDisposable
{
    ConfiguracionEfectos ConfiguracionActual { get; }

    void ActualizarConfiguracion(ConfiguracionEfectos configuracion);
    FotogramaVideo Procesar(FotogramaVideo entrada);
}