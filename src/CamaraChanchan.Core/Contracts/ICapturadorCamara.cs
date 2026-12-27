using System;
using System.Collections.Generic;
using System.Text;

using CamaraChanchan.Core.Enums;
using CamaraChanchan.Core.Models;

namespace CamaraChanchan.Core.Contracts;

public interface ICapturadorCamara : IDisposable
{
    EstadoCamara EstadoActual { get; }

    event Action<FotogramaVideo>? FotogramaCapturado;
    event Action<EstadoCamara, string>? EstadoCambiado;
    event Action<double>? FpsActualizado;

    IReadOnlyList<DispositivoCamara> ListarDispositivos();
    Task<bool> IniciarAsync(int indiceDispositivo, ConfiguracionVideo configuracion, CancellationToken cancellationToken = default);
    Task DetenerAsync();
    bool AbrirAjustesNativos();
}