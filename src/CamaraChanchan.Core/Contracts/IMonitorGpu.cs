using CamaraChanchan.Core.Models;

namespace CamaraChanchan.Core.Contracts;

public interface IMonitorGpu : IDisposable
{
    event Action<TelemetriaGpu>? TelemetriaActualizada;

    void Iniciar();
    void Detener();
}