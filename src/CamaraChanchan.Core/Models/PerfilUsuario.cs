using CamaraChanchan.Core.Enums;

namespace CamaraChanchan.Core.Models;

public sealed record PerfilUsuario
{
    public string? NombreUltimaCamara { get; init; }
    public int IndiceUltimaCamara { get; init; }
    public string? EtiquetaResolucion { get; init; }

    public bool ModoEspejo { get; init; } = true;
    public bool ReconexionAutomaticaActiva { get; init; } = true;

    public bool SuavizadoPielActivo { get; init; }
    public int IntensidadSuavizado { get; init; } = 45;

    public bool ReemplazoFondoActivo { get; init; }
    public TipoFondo TipoFondo { get; init; } = TipoFondo.Ninguno;
    public string? RutaFondo { get; init; }

    public int UmbralRecorte { get; init; } = 45;
    public int SuavizadoBorde { get; init; } = 30;

    public string? RutaModeloIa { get; init; }
    public PerfilModeloIa PerfilModeloIa { get; init; } = PerfilModeloIa.Automatico;

    // Atajos globales y automatización local
    public bool AtajosGlobalesActivos { get; init; } = true;
    public Dictionary<string, string>? AtajosGlobales { get; init; }

    public bool ApiLocalActiva { get; init; }
    public int PuertoApiLocal { get; init; } = 48123;
}