using CamaraChanchan.Core.Models;

namespace CamaraChanchan.Core.Contracts;

public interface IServidorAutomatizacionLocal : IDisposable
{
    bool EstaActivo { get; }
    int PuertoActual { get; }
    string UrlBase { get; }

    event Action<bool, string>? EstadoCambiado;

    bool Iniciar(
        int puerto,
        Func<EstadoAutomatizacionLocal> obtenerEstado,
        Func<ComandoAutomatizacion, Task<ResultadoComandoAutomatizacion>> ejecutarComando);

    void Detener();
}