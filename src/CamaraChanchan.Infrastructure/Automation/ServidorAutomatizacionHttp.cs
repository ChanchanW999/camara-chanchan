using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using CamaraChanchan.Core.Contracts;
using CamaraChanchan.Core.Models;

namespace CamaraChanchan.Infrastructure.Automation;

public sealed class ServidorAutomatizacionHttp : IServidorAutomatizacionLocal
{
    private static readonly JsonSerializerOptions OpcionesJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly Lock _lock = new();

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Func<EstadoAutomatizacionLocal>? _obtenerEstado;
    private Func<ComandoAutomatizacion, Task<ResultadoComandoAutomatizacion>>? _ejecutarComando;
    private bool _disposed;

    public bool EstaActivo { get; private set; }
    public int PuertoActual { get; private set; } = 48123;
    public string UrlBase => $"http://127.0.0.1:{PuertoActual}";

    public event Action<bool, string>? EstadoCambiado;

    public bool Iniciar(
        int puerto,
        Func<EstadoAutomatizacionLocal> obtenerEstado,
        Func<ComandoAutomatizacion, Task<ResultadoComandoAutomatizacion>> ejecutarComando)
    {
        lock (_lock)
        {
            if (_disposed)
                return false;

            DetenerInterno(notificar: false);

            var puertoValido = Math.Clamp(puerto, 1024, 65535);
            try
            {
                var listener = new TcpListener(IPAddress.Loopback, puertoValido);
                listener.Start();

                _listener = listener;
                _cts = new CancellationTokenSource();
                _obtenerEstado = obtenerEstado;
                _ejecutarComando = ejecutarComando;
                PuertoActual = puertoValido;
                EstaActivo = true;

                _ = Task.Run(() => EscucharClientesAsync(listener, _cts.Token));

                NotificarEstado(true, $"API local activa en {UrlBase}");
                return true;
            }
            catch (Exception ex)
            {
                DetenerInterno(notificar: false);
                NotificarEstado(false, $"No se pudo abrir el puerto {puertoValido}: {ex.Message}");
                return false;
            }
        }
    }

    public void Detener()
    {
        lock (_lock)
        {
            DetenerInterno(notificar: true);
        }
    }

    private void DetenerInterno(bool notificar)
    {
        var estabaActivo = EstaActivo;
        EstaActivo = false;

        try
        {
            _cts?.Cancel();
        }
        catch
        {
            // Ignorar si ya fue cancelado.
        }

        try
        {
            _listener?.Stop();
        }
        catch
        {
            // Ignorar errores al detener socket.
        }

        _cts?.Dispose();
        _cts = null;
        _listener = null;

        if (notificar && estabaActivo)
        {
            NotificarEstado(false, "API local detenida");
        }
    }

    private async Task EscucharClientesAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient? cliente = null;
            try
            {
                cliente = await listener.AcceptTcpClientAsync(ct);
                _ = Task.Run(() => ProcesarClienteAsync(cliente, ct), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException)
            {
                if (ct.IsCancellationRequested)
                    break;
            }
            catch
            {
                cliente?.Dispose();
            }
        }
    }

    private async Task ProcesarClienteAsync(TcpClient cliente, CancellationToken ct)
    {
        using (cliente)
        {
            try
            {
                cliente.ReceiveTimeout = 3000;
                cliente.SendTimeout = 3000;

                await using var stream = cliente.GetStream();
                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true);

                var lineaSolicitud = await reader.ReadLineAsync(ct);
                if (string.IsNullOrWhiteSpace(lineaSolicitud))
                    return;

                var partes = lineaSolicitud.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (partes.Length < 2)
                {
                    await EnviarJsonAsync(stream, 400, "Bad Request", new { exito = false, mensaje = "Solicitud HTTP inválida." }, ct);
                    return;
                }

                var metodo = partes[0].ToUpperInvariant();
                var rutaCompleta = partes[1];
                var ruta = rutaCompleta.Split('?')[0].TrimEnd('/').ToLowerInvariant();
                if (string.IsNullOrEmpty(ruta))
                    ruta = "/";

                var contentLength = 0;
                while (true)
                {
                    var cabecera = await reader.ReadLineAsync(ct);
                    if (string.IsNullOrEmpty(cabecera))
                        break;

                    var separador = cabecera.IndexOf(':');
                    if (separador <= 0)
                        continue;

                    var nombreCabecera = cabecera[..separador].Trim();
                    if (nombreCabecera.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                    {
                        var valorCabecera = cabecera[(separador + 1)..].Trim();
                        if (int.TryParse(valorCabecera, out var len) && len > 0 && len <= 65536)
                        {
                            contentLength = len;
                        }
                    }
                }

                var cuerpo = string.Empty;
                if (contentLength > 0)
                {
                    var chars = new char[contentLength];
                    var leidos = 0;
                    while (leidos < contentLength)
                    {
                        var n = await reader.ReadAsync(chars.AsMemory(leidos, contentLength - leidos), ct);
                        if (n == 0) break;
                        leidos += n;
                    }

                    cuerpo = new string(chars, 0, leidos);
                }

                if (metodo == "OPTIONS")
                {
                    await EnviarJsonAsync(stream, 200, "OK", new { ok = true }, ct);
                    return;
                }

                await DespacharRutaAsync(stream, metodo, ruta, cuerpo, ct);
            }
            catch
            {
                // Ignorar clientes desconectados abruptamente.
            }
        }
    }

    private async Task DespacharRutaAsync(NetworkStream stream, string metodo, string ruta, string cuerpo, CancellationToken ct)
    {
        if (metodo == "GET" && ruta is "/" or "/api/status")
        {
            var estado = _obtenerEstado?.Invoke() ?? new EstadoAutomatizacionLocal();
            var respuesta = new
            {
                aplicacion = "Cámara Chanchan v1.0",
                estado,
                endpoints = new[]
                {
                    "GET /api/status",
                    "POST /api/toggle/fondo",
                    "POST /api/toggle/piel",
                    "POST /api/toggle/vcam",
                    "POST /api/toggle/comparador",
                    "POST /api/toggle/espejo",
                    "POST /api/toggle/camara",
                    "POST /api/captura",
                    "POST /api/action"
                }
            };

            await EnviarJsonAsync(stream, 200, "OK", respuesta, ct);
            return;
        }

        if (metodo == "POST" && ruta.StartsWith("/api/toggle/", StringComparison.Ordinal))
        {
            var objetivo = ruta["/api/toggle/".Length..];
            var res = await EjecutarInternoAsync(new ComandoAutomatizacion(objetivo, "toggle"));
            await EnviarJsonAsync(stream, res.Exito ? 200 : 400, res.Exito ? "OK" : "Bad Request", res, ct);
            return;
        }

        if (metodo == "POST" && ruta == "/api/captura")
        {
            var res = await EjecutarInternoAsync(new ComandoAutomatizacion("captura"));
            await EnviarJsonAsync(stream, res.Exito ? 200 : 400, res.Exito ? "OK" : "Bad Request", res, ct);
            return;
        }

        if (metodo == "POST" && ruta == "/api/action")
        {
            ComandoAutomatizacion? comando;
            try
            {
                comando = JsonSerializer.Deserialize<ComandoAutomatizacion>(cuerpo, OpcionesJson);
            }
            catch
            {
                await EnviarJsonAsync(stream, 400, "Bad Request", new { exito = false, mensaje = "JSON inválido en el cuerpo de la petición." }, ct);
                return;
            }

            if (comando is null || string.IsNullOrWhiteSpace(comando.Accion))
            {
                await EnviarJsonAsync(stream, 400, "Bad Request", new { exito = false, mensaje = "Debes indicar el campo 'accion'." }, ct);
                return;
            }

            var res = await EjecutarInternoAsync(comando);
            await EnviarJsonAsync(stream, res.Exito ? 200 : 400, res.Exito ? "OK" : "Bad Request", res, ct);
            return;
        }

        await EnviarJsonAsync(stream, 404, "Not Found", new { exito = false, mensaje = $"Ruta no encontrada: {metodo} {ruta}" }, ct);
    }

    private Task<ResultadoComandoAutomatizacion> EjecutarInternoAsync(ComandoAutomatizacion comando)
    {
        var handler = _ejecutarComando;
        if (handler is null)
        {
            return Task.FromResult(new ResultadoComandoAutomatizacion(false, "Manejador de automatización no disponible."));
        }

        return handler(comando);
    }

    private static async Task EnviarJsonAsync(NetworkStream stream, int codigo, string textoEstado, object carga, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(carga, OpcionesJson);
        var cuerpoBytes = Encoding.UTF8.GetBytes(json);

        var cabecera =
            $"HTTP/1.1 {codigo} {textoEstado}\r\n" +
            "Content-Type: application/json; charset=utf-8\r\n" +
            $"Content-Length: {cuerpoBytes.Length}\r\n" +
            "Access-Control-Allow-Origin: *\r\n" +
            "Access-Control-Allow-Methods: GET, POST, OPTIONS\r\n" +
            "Access-Control-Allow-Headers: Content-Type\r\n" +
            "Connection: close\r\n\r\n";

        var cabeceraBytes = Encoding.ASCII.GetBytes(cabecera);
        await stream.WriteAsync(cabeceraBytes, ct);
        await stream.WriteAsync(cuerpoBytes, ct);
        await stream.FlushAsync(ct);
    }

    private void NotificarEstado(bool activo, string mensaje)
    {
        EstadoCambiado?.Invoke(activo, mensaje);
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
                return;

            _disposed = true;
            DetenerInterno(notificar: false);
        }
    }
}