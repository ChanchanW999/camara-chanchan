using System.IO;
using CamaraChanchan.Core.Enums;
using CamaraChanchan.Core.Models;
using CamaraChanchan.Infrastructure.Persistence;
using Xunit;

namespace CamaraChanchan.Tests;

public sealed class AlmacenPerfilJsonTests
{
    [Fact]
    public void GuardarYCargar_PreservaTodasLasPreferenciasDeUsuario()
    {
        var carpetaTemp = Path.Combine(Path.GetTempPath(), $"chanchan_test_{Guid.NewGuid():N}");
        var rutaJson = Path.Combine(carpetaTemp, "perfil.json");

        try
        {
            var almacen = AlmacenPerfilJson.CrearParaRuta(rutaJson);
            var original = new PerfilUsuario
            {
                NombreUltimaCamara = "USB Camera",
                IndiceUltimaCamara = 1,
                EtiquetaResolucion = "1080p — 60 FPS",
                ModoEspejo = false,
                ReconexionAutomaticaActiva = true,
                SuavizadoPielActivo = true,
                IntensidadSuavizado = 62,
                ReemplazoFondoActivo = true,
                TipoFondo = TipoFondo.Imagen,
                RutaFondo = @"C:\fondos\estudio.png",
                UmbralRecorte = 37,
                SuavizadoBorde = 20,
                RutaModeloIa = @"A:\CamaraChanchan\models\selfie_segmenter.onnx",
                PerfilModeloIa = PerfilModeloIa.SelfieSegmenter,
                AtajosGlobalesActivos = true,
                AtajosGlobales = new Dictionary<string, string>
                {
                    [nameof(AccionAtajoGlobal.AlternarFondoVirtual)] = "Ctrl+Alt+F",
                    [nameof(AccionAtajoGlobal.CapturarFotoRapida)] = "Ctrl+Alt+S"
                },
                ApiLocalActiva = true,
                PuertoApiLocal = 48200
            };

            almacen.Guardar(original);
            var cargado = almacen.Cargar();

            Assert.True(File.Exists(rutaJson));
            Assert.Equal("USB Camera", cargado.NombreUltimaCamara);
            Assert.Equal("1080p — 60 FPS", cargado.EtiquetaResolucion);
            Assert.False(cargado.ModoEspejo);
            Assert.Equal(62, cargado.IntensidadSuavizado);
            Assert.Equal(TipoFondo.Imagen, cargado.TipoFondo);
            Assert.Equal(37, cargado.UmbralRecorte);
            Assert.Equal(20, cargado.SuavizadoBorde);
            Assert.Equal(PerfilModeloIa.SelfieSegmenter, cargado.PerfilModeloIa);
            Assert.True(cargado.ApiLocalActiva);
            Assert.Equal(48200, cargado.PuertoApiLocal);
            Assert.NotNull(cargado.AtajosGlobales);
            Assert.Equal("Ctrl+Alt+F", cargado.AtajosGlobales[nameof(AccionAtajoGlobal.AlternarFondoVirtual)]);
        }
        finally
        {
            if (Directory.Exists(carpetaTemp))
                Directory.Delete(carpetaTemp, recursive: true);
        }
    }

    [Fact]
    public void Cargar_ConJsonCorrupto_DevuelvePerfilPorDefectoSinExcepcion()
    {
        var carpetaTemp = Path.Combine(Path.GetTempPath(), $"chanchan_corrupt_{Guid.NewGuid():N}");
        var rutaJson = Path.Combine(carpetaTemp, "perfil.json");

        try
        {
            Directory.CreateDirectory(carpetaTemp);
            File.WriteAllText(rutaJson, "{ esto no es json valido");

            var almacen = AlmacenPerfilJson.CrearParaRuta(rutaJson);
            var perfil = almacen.Cargar();

            Assert.NotNull(perfil);
            Assert.True(perfil.ModoEspejo);
            Assert.Equal(48123, perfil.PuertoApiLocal);
        }
        finally
        {
            if (Directory.Exists(carpetaTemp))
                Directory.Delete(carpetaTemp, recursive: true);
        }
    }
}