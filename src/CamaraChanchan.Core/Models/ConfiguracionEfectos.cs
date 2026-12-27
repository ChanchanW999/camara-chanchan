using CamaraChanchan.Core.Enums;

namespace CamaraChanchan.Core.Models;

public sealed record ConfiguracionEfectos
{
    public bool SuavizadoPielActivo { get; init; }
    public int IntensidadSuavizado { get; init; } = 45;

    public bool ReemplazoFondoActivo { get; init; }
    public TipoFondo TipoFondo { get; init; } = TipoFondo.Ninguno;
    public string? RutaFondo { get; init; }

    public int UmbralRecorte { get; init; } = 45;
    public int SuavizadoBorde { get; init; } = 30;
}