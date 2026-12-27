using System.IO;
using CamaraChanchan.Core.Contracts;
using CamaraChanchan.Core.Enums;
using CamaraChanchan.Core.Models;
using CamaraChanchan.Video.Files;
using CamaraChanchan.Video.Pipeline;
using CamaraChanchan.Video.VirtualCamera;
using Xunit;

namespace CamaraChanchan.Tests;

public sealed class PipelineYProtocoloTests
{
    private sealed class SegmentadorFalso : ISegmentadorFondo
    {
        public bool EstaCargado => false;
        public string ProveedorActivo => "Pruebas";
        public PerfilModeloIa PerfilActivo => PerfilModeloIa.SelfieSegmenter;

        public bool CargarModelo(string rutaModeloOnnx, PerfilModeloIa perfil = PerfilModeloIa.Automatico) => false;
        public bool GenerarMascaraPersona(byte[] datosBgr24, int ancho, int alto, int stride, byte[] mascaraSalida) => false;
        public void Dispose() { }
    }

    [Fact]
    public void Pipeline_SinEfectosActivos_DevuelveMismoFotogramaSinCopiar()
    {
        using var segmentador = new SegmentadorFalso();
        using var pipeline = new MotorPipelineVideo(segmentador);

        pipeline.ActualizarConfiguracion(new ConfiguracionEfectos
        {
            SuavizadoPielActivo = false,
            ReemplazoFondoActivo = false
        });

        var entrada = new FotogramaVideo
        {
            DatosBgr24 = new byte[64 * 64 * 3],
            Ancho = 64,
            Alto = 64,
            Stride = 64 * 3
        };

        var salida = pipeline.Procesar(entrada);

        Assert.Same(entrada, salida);
    }

    [Fact]
    public void Pipeline_ConSuavizadoActivo_UsaBufferPropioYConservaDimensiones()
    {
        using var segmentador = new SegmentadorFalso();
        using var pipeline = new MotorPipelineVideo(segmentador);

        pipeline.ActualizarConfiguracion(new ConfiguracionEfectos
        {
            SuavizadoPielActivo = true,
            IntensidadSuavizado = 50,
            ReemplazoFondoActivo = false
        });

        var datos = new byte[64 * 64 * 3];
        Array.Fill(datos, (byte)128);

        var entrada = new FotogramaVideo
        {
            DatosBgr24 = datos,
            Ancho = 64,
            Alto = 64,
            Stride = 64 * 3
        };

        var salida = pipeline.Procesar(entrada);

        Assert.NotSame(entrada, salida);
        Assert.Equal(64, salida.Ancho);
        Assert.Equal(64, salida.Alto);
        Assert.Equal(64 * 3, salida.Stride);
    }

    [Fact]
    public void ProtocoloCamaraVirtual_CabeceraYSlotsCoincidenConProveedorCpp()
    {
        Assert.Equal(0x43435643u, ProtocoloCamaraVirtual.Magic);
        Assert.Equal(1, ProtocoloCamaraVirtual.VersionProtocolo);
        Assert.Equal(64, ProtocoloCamaraVirtual.TamanoCabeceraBytes);
        Assert.Equal(1920 * 1080 * 4, ProtocoloCamaraVirtual.TamanoSlotBytes);
        Assert.Equal(64L, ProtocoloCamaraVirtual.ObtenerOffsetSlot(0));
        Assert.Equal(64L + ProtocoloCamaraVirtual.TamanoSlotBytes, ProtocoloCamaraVirtual.ObtenerOffsetSlot(1));
        Assert.Equal(64L + (ProtocoloCamaraVirtual.TamanoSlotBytes * 2L), ProtocoloCamaraVirtual.TamanoTotalArchivo);
    }

    [Fact]
    public async Task ProcesadorMp4_ConEntradaInexistente_RetornaErrorControlado()
    {
        using var segmentador = new SegmentadorFalso();
        var procesador = new ProcesadorArchivoMp4(segmentador);

        var resultado = await procesador.ProcesarAsync(
            Path.Combine(Path.GetTempPath(), $"no_existe_{Guid.NewGuid():N}.mp4"),
            Path.Combine(Path.GetTempPath(), $"salida_{Guid.NewGuid():N}.mp4"),
            new ConfiguracionEfectos());

        Assert.False(resultado.Exito);
        Assert.Equal(0, resultado.TotalCuadrosProcesados);
    }

    [Fact]
    public async Task ProcesadorMp4_MismaRutaEntradaYSalida_RechazaSobrescritura()
    {
        using var segmentador = new SegmentadorFalso();
        var procesador = new ProcesadorArchivoMp4(segmentador);
        var archivoTemp = Path.Combine(Path.GetTempPath(), $"mismo_{Guid.NewGuid():N}.mp4");

        try
        {
            await File.WriteAllBytesAsync(archivoTemp, [0, 1, 2, 3]);

            var resultado = await procesador.ProcesarAsync(
                archivoTemp,
                archivoTemp,
                new ConfiguracionEfectos());

            Assert.False(resultado.Exito);
            Assert.Contains("distinta", resultado.Mensaje, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (File.Exists(archivoTemp))
                File.Delete(archivoTemp);
        }
    }
}