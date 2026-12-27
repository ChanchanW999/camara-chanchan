namespace CamaraChanchan.Core.Models;

public sealed record EstadoAutomatizacionLocal
{
    public bool CamaraActiva { get; init; }
    public string? CamaraSeleccionada { get; init; }
    public string Resolucion { get; init; } = string.Empty;
    public string Fps { get; init; } = "0.0";
    public bool CamaraVirtualActiva { get; init; }
    public string EstadoCamaraVirtual { get; init; } = string.Empty;
    public bool SuavizadoPielActivo { get; init; }
    public int IntensidadSuavizado { get; init; }
    public bool FondoVirtualActivo { get; init; }
    public string FondoActual { get; init; } = string.Empty;
    public int UmbralRecorte { get; init; }
    public int SuavizadoBorde { get; init; }
    public bool ModoEspejo { get; init; }
    public bool ComparadorActivo { get; init; }
    public string TelemetriaGpu { get; init; } = string.Empty;
}