using System.IO;

namespace CamaraChanchan.Video.VirtualCamera;

public static class ProtocoloCamaraVirtual
{
    /// <summary>
    /// Identificador COM único que usará el proveedor Media Foundation de Cámara Chanchan (Parte 2).
    /// </summary>
    public static readonly Guid ClsidProveedorVirtual = new("7C3A9E41-5B2D-4F8A-9C1E-8D6B4A2F0199");

    public const string NombreAmigable = "Cámara Chanchan Virtual";

    // Cabecera binaria fija de 64 bytes compartida entre C# (productor) y C++ Media Foundation (consumidor)
    public const uint Magic = 0x43435643; // "CCVC"
    public const int VersionProtocolo = 1;

    public const int AnchoMaximo = 1920;
    public const int AltoMaximo = 1080;
    public const int BytesPorPixelBgra = 4;

    public const int TamanoCabeceraBytes = 64;
    public const int TamanoSlotBytes = AnchoMaximo * AltoMaximo * BytesPorPixelBgra; // 8,294,400 bytes (~8 MB)
    public const long TamanoTotalArchivo = TamanoCabeceraBytes + (TamanoSlotBytes * 2L);

    // Desplazamientos exactos dentro de la cabecera de 64 bytes
    public const int OffsetMagic = 0;            // uint (4)
    public const int OffsetVersion = 4;          // int  (4)
    public const int OffsetEstado = 8;           // int  (4): 0 = Detenida, 1 = Activa
    public const int OffsetSlotActivo = 12;      // int  (4): 0 o 1
    public const int OffsetAncho = 16;           // int  (4)
    public const int OffsetAlto = 20;            // int  (4)
    public const int OffsetStrideBgra = 24;      // int  (4)
    public const int OffsetReservado = 28;       // int  (4)
    public const int OffsetNumeroCuadro = 32;    // long (8)
    public const int OffsetMarcaTiempoMs = 40;   // long (8)

    public static long ObtenerOffsetSlot(int slot)
        => TamanoCabeceraBytes + (slot == 0 ? 0L : TamanoSlotBytes);

    public static string ObtenerRutaArchivoCompartido()
    {
        var carpetaBase = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        if (string.IsNullOrWhiteSpace(carpetaBase))
        {
            carpetaBase = Path.GetTempPath();
        }

        var carpeta = Path.Combine(carpetaBase, "CamaraChanchan");
        Directory.CreateDirectory(carpeta);
        return Path.Combine(carpeta, "vcam_frame.shm");
    }
}