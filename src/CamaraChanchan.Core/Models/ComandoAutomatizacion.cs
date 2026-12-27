namespace CamaraChanchan.Core.Models;

public sealed record ComandoAutomatizacion(
    string Accion,
    string? Valor = null,
    int? Numero = null);

public sealed record ResultadoComandoAutomatizacion(
    bool Exito,
    string Mensaje,
    EstadoAutomatizacionLocal? Estado = null);