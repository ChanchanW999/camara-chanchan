using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using CamaraChanchan.Core.Contracts;
using CamaraChanchan.Core.Models;

namespace CamaraChanchan.Infrastructure.Persistence;

public sealed class AlmacenPerfilJson : IAlmacenPerfil
{
    private static readonly JsonSerializerOptions OpcionesJson = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Lock _lock = new();

    public string RutaArchivo { get; }

    public AlmacenPerfilJson()
        : this(ObtenerRutaPredeterminada())
    {
    }

    private AlmacenPerfilJson(string rutaArchivo)
    {
        RutaArchivo = rutaArchivo;
        var carpeta = Path.GetDirectoryName(RutaArchivo);
        if (!string.IsNullOrWhiteSpace(carpeta))
        {
            Directory.CreateDirectory(carpeta);
        }
    }

    public static AlmacenPerfilJson CrearParaRuta(string rutaArchivo)
        => new(rutaArchivo);

    private static string ObtenerRutaPredeterminada()
    {
        var carpetaBase = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(carpetaBase))
        {
            carpetaBase = AppContext.BaseDirectory;
        }

        return Path.Combine(carpetaBase, "CamaraChanchan", "perfil.json");
    }

    public PerfilUsuario Cargar()
    {
        lock (_lock)
        {
            try
            {
                if (!File.Exists(RutaArchivo))
                    return new PerfilUsuario();

                var json = File.ReadAllText(RutaArchivo);
                return JsonSerializer.Deserialize<PerfilUsuario>(json, OpcionesJson) ?? new PerfilUsuario();
            }
            catch
            {
                return new PerfilUsuario();
            }
        }
    }

    public void Guardar(PerfilUsuario perfil)
    {
        lock (_lock)
        {
            try
            {
                var carpeta = Path.GetDirectoryName(RutaArchivo);
                if (!string.IsNullOrWhiteSpace(carpeta))
                {
                    Directory.CreateDirectory(carpeta);
                }

                var rutaTemporal = $"{RutaArchivo}.tmp";
                var json = JsonSerializer.Serialize(perfil, OpcionesJson);
                File.WriteAllText(rutaTemporal, json);
                File.Move(rutaTemporal, RutaArchivo, overwrite: true);
            }
            catch
            {
                // Evitar cerrar la aplicación por un error puntual de disco.
            }
        }
    }
}