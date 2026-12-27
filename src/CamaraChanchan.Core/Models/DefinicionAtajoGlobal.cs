using CamaraChanchan.Core.Enums;

namespace CamaraChanchan.Core.Models;

public sealed record DefinicionAtajoGlobal(
    AccionAtajoGlobal Accion,
    string NombreAccion,
    string Combinacion);