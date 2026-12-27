using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using CamaraChanchan.Core.Models;
using CamaraChanchan.Infrastructure.Automation;
using Xunit;

namespace CamaraChanchan.Tests;

public sealed class ServidorAutomatizacionHttpTests
{
    private static int ObtenerPuertoLibre()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    [Fact]
    public async Task EndpointsHttp_StatusToggleActionY404_RespondenCorrectamente()
    {
        var puerto = ObtenerPuertoLibre();
        ComandoAutomatizacion? ultimoComando = null;

        using var servidor = new ServidorAutomatizacionHttp();
        var iniciado = servidor.Iniciar(
            puerto,
            () => new EstadoAutomatizacionLocal
            {
                CamaraActiva = true,
                Resolucion = "1080p — 60 FPS",
                Fps = "30.0",
                CamaraVirtualActiva = true
            },
            comando =>
            {
                ultimoComando = comando;
                return Task.FromResult(new ResultadoComandoAutomatizacion(true, $"Ejecutado: {comando.Accion}"));
            });

        Assert.True(iniciado);

        using var http = new HttpClient { BaseAddress = new Uri(servidor.UrlBase) };

        // 1. GET /api/status
        var respStatus = await http.GetAsync("/api/status");
        var cuerpoStatus = await respStatus.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, respStatus.StatusCode);
        Assert.Contains("1080p", cuerpoStatus);
        Assert.Contains("\"camaraVirtualActiva\": true", cuerpoStatus);

        // 2. POST /api/toggle/fondo
        var respToggle = await http.PostAsync("/api/toggle/fondo", content: null);
        Assert.Equal(HttpStatusCode.OK, respToggle.StatusCode);
        Assert.NotNull(ultimoComando);
        Assert.Equal("fondo", ultimoComando!.Accion);
        Assert.Equal("toggle", ultimoComando.Valor);

        // 3. POST /api/action con JSON
        var jsonAction = new StringContent(
            "{\"accion\":\"piel\",\"valor\":\"on\",\"numero\":75}",
            Encoding.UTF8,
            "application/json");
        var respAction = await http.PostAsync("/api/action", jsonAction);
        Assert.Equal(HttpStatusCode.OK, respAction.StatusCode);
        Assert.Equal("piel", ultimoComando.Accion);
        Assert.Equal("on", ultimoComando.Valor);
        Assert.Equal(75, ultimoComando.Numero);

        // 4. Ruta desconocida -> 404
        var resp404 = await http.GetAsync("/api/inexistente");
        Assert.Equal(HttpStatusCode.NotFound, resp404.StatusCode);
    }
}