using CamaraChanchan.Core.Enums;
using CamaraChanchan.Core.Models;

namespace CamaraChanchan.Core.Contracts;

public interface IGestorAtajosGlobales : IDisposable
{
    bool EstaInicializado { get; }

    event Action<AccionAtajoGlobal>? AtajoPresionado;

    void Inicializar(IntPtr ventanaHandle);
    bool AplicarAtajos(IReadOnlyList<DefinicionAtajoGlobal> atajos, out string resumenEstado);
    void LiberarAtajos();
}