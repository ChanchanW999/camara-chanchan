using CamaraChanchan.Core.Enums;
using CamaraChanchan.Core.Models;

namespace CamaraChanchan.Core.Contracts;

public interface ISalidaCamaraVirtual : IDisposable
{
    EstadoCamaraVirtual EstadoActual { get; }
    bool EstaActiva { get; }
    long CuadrosPublicados { get; }

    event Action<EstadoCamaraVirtual, string>? EstadoCambiado;

    bool Iniciar();
    void Detener();
    void PublicarFotograma(FotogramaVideo fotograma);
}