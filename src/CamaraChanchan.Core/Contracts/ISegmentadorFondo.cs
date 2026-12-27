using CamaraChanchan.Core.Enums;

namespace CamaraChanchan.Core.Contracts;

public interface ISegmentadorFondo : IDisposable
{
    bool EstaCargado { get; }
    string ProveedorActivo { get; }
    PerfilModeloIa PerfilActivo { get; }

    bool CargarModelo(string rutaModeloOnnx, PerfilModeloIa perfil = PerfilModeloIa.Automatico);

    /// <summary>
    /// Genera una máscara de 1 canal (0..255) del mismo tamaño (ancho x alto) indicando la silueta de la persona.
    /// </summary>
    bool GenerarMascaraPersona(byte[] datosBgr24, int ancho, int alto, int stride, byte[] mascaraSalida);
}