using System.Diagnostics;
using CamaraChanchan.Core.Contracts;
using CamaraChanchan.Core.Models;

namespace CamaraChanchan.Infrastructure.Telemetry;

public sealed class WindowsGpuMonitor : IMonitorGpu
{
    private const string CategoriaMotorGpu = "GPU Engine";
    private const string ContadorUsoGpu = "Utilization Percentage";
    private const string CategoriaMemoriaGpu = "GPU Adapter Memory";
    private const string ContadorVramDedicada = "Dedicated Usage";
    private const string ContadorVramCompartida = "Shared Usage";

    private readonly Lock _estadoLock = new();
    private CancellationTokenSource? _cts;
    private Task? _tareaMonitoreo;

    public event Action<TelemetriaGpu>? TelemetriaActualizada;

    public void Iniciar()
    {
        lock (_estadoLock)
        {
            if (_cts is not null)
                return;

            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            _tareaMonitoreo = Task.Run(() => BucleMonitoreoAsync(token), token);
        }
    }

    public void Detener()
    {
        CancellationTokenSource? ctsLocal;

        lock (_estadoLock)
        {
            ctsLocal = _cts;
            _cts = null;
            _tareaMonitoreo = null;
        }

        if (ctsLocal is not null)
        {
            ctsLocal.Cancel();
            ctsLocal.Dispose();
        }
    }

    private async Task BucleMonitoreoAsync(CancellationToken token)
    {
        var tieneMotor = PerformanceCounterCategory.Exists(CategoriaMotorGpu);
        var tieneMemoria = PerformanceCounterCategory.Exists(CategoriaMemoriaGpu);

        if (!tieneMotor && !tieneMemoria)
        {
            TelemetriaActualizada?.Invoke(new TelemetriaGpu(0, 0, false));
            return;
        }

        var catMotor = tieneMotor ? new PerformanceCounterCategory(CategoriaMotorGpu) : null;
        var catMemoria = tieneMemoria ? new PerformanceCounterCategory(CategoriaMemoriaGpu) : null;

        var muestrasAnteriores = new Dictionary<string, CounterSample>(StringComparer.OrdinalIgnoreCase);

        // Lectura inicial para establecer línea base del porcentaje de uso.
        if (catMotor is not null)
        {
            LeerUsoGpuPorLuid(catMotor, ref muestrasAnteriores);
        }

        using var temporizador = new PeriodicTimer(TimeSpan.FromSeconds(1));

        while (!token.IsCancellationRequested)
        {
            try
            {
                if (!await temporizador.WaitForNextTickAsync(token))
                    break;

                var usoPorLuid = catMotor is not null
                    ? LeerUsoGpuPorLuid(catMotor, ref muestrasAnteriores)
                    : new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

                var (dedicadaPorLuid, compartidaPorLuid) = catMemoria is not null
                    ? LeerMemoriaGpuPorLuid(catMemoria)
                    : (new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase),
                       new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase));

                var telemetria = CalcularResumen(usoPorLuid, dedicadaPorLuid, compartidaPorLuid);
                TelemetriaActualizada?.Invoke(telemetria);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                // Ignorar fallos transitorios si Windows refresca instancias de procesos.
            }
        }
    }

    private static Dictionary<string, double> LeerUsoGpuPorLuid(
        PerformanceCounterCategory categoria,
        ref Dictionary<string, CounterSample> muestrasAnteriores)
    {
        var resultado = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var nuevasMuestras = new Dictionary<string, CounterSample>(StringComparer.OrdinalIgnoreCase);
        var sumaPorLuidYMotor = new Dictionary<(string Luid, string Motor), double>();

        var datos = categoria.ReadCategory();
        if (datos[ContadorUsoGpu] is not { } instancias)
            return resultado;

        foreach (InstanceData dato in instancias.Values)
        {
            var nombre = dato.InstanceName;
            nuevasMuestras[nombre] = dato.Sample;

            if (!muestrasAnteriores.TryGetValue(nombre, out var previa))
                continue;

            var porcentaje = CounterSample.Calculate(previa, dato.Sample);
            if (float.IsNaN(porcentaje) || float.IsInfinity(porcentaje) || porcentaje <= 0)
                continue;

            var clave = (ExtraerLuid(nombre), ExtraerTipoMotor(nombre));
            sumaPorLuidYMotor[clave] = sumaPorLuidYMotor.GetValueOrDefault(clave) + porcentaje;
        }

        muestrasAnteriores = nuevasMuestras;

        // Igual que el Administrador de tareas: por cada GPU se toma el motor más cargado.
        foreach (var ((luid, _), valor) in sumaPorLuidYMotor)
        {
            var acotado = Math.Clamp(valor, 0.0, 100.0);
            if (!resultado.TryGetValue(luid, out var actual) || acotado > actual)
            {
                resultado[luid] = acotado;
            }
        }

        return resultado;
    }

    private static (Dictionary<string, long> Dedicada, Dictionary<string, long> Compartida) LeerMemoriaGpuPorLuid(
        PerformanceCounterCategory categoria)
    {
        var dedicada = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var compartida = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

        var datos = categoria.ReadCategory();

        if (datos[ContadorVramDedicada] is { } instDedicada)
        {
            foreach (InstanceData dato in instDedicada.Values)
            {
                dedicada[ExtraerLuid(dato.InstanceName)] = dato.RawValue;
            }
        }

        if (datos[ContadorVramCompartida] is { } instCompartida)
        {
            foreach (InstanceData dato in instCompartida.Values)
            {
                compartida[ExtraerLuid(dato.InstanceName)] = dato.RawValue;
            }
        }

        return (dedicada, compartida);
    }

    private static TelemetriaGpu CalcularResumen(
        Dictionary<string, double> usoPorLuid,
        Dictionary<string, long> dedicadaPorLuid,
        Dictionary<string, long> compartidaPorLuid)
    {
        var todosLosLuids = usoPorLuid.Keys
            .Concat(dedicadaPorLuid.Keys)
            .Concat(compartidaPorLuid.Keys)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (todosLosLuids.Count == 0)
            return new TelemetriaGpu(0, 0, false);

        // Prioriza la GPU que esté trabajando; si están en reposo, elige la que tenga mayor VRAM dedicada.
        var luidPrincipal = todosLosLuids
            .OrderByDescending(l => usoPorLuid.GetValueOrDefault(l) > 1.0 ? usoPorLuid.GetValueOrDefault(l) : -1.0)
            .ThenByDescending(l => dedicadaPorLuid.GetValueOrDefault(l))
            .ThenByDescending(l => compartidaPorLuid.GetValueOrDefault(l))
            .First();

        var uso = usoPorLuid.GetValueOrDefault(luidPrincipal);
        var bytesMemoria = dedicadaPorLuid.GetValueOrDefault(luidPrincipal);

        // Respaldo para GPUs integradas que reportan solo memoria compartida.
        if (bytesMemoria <= 0)
        {
            bytesMemoria = compartidaPorLuid.GetValueOrDefault(luidPrincipal);
        }

        var vramGb = bytesMemoria / (1024.0 * 1024.0 * 1024.0);
        return new TelemetriaGpu(uso, vramGb, true);
    }

    private static string ExtraerLuid(string nombreInstancia)
    {
        var inicio = nombreInstancia.IndexOf("luid_", StringComparison.OrdinalIgnoreCase);
        if (inicio < 0)
            return "default";

        var fin = nombreInstancia.IndexOf("_phys_", inicio, StringComparison.OrdinalIgnoreCase);
        return fin > inicio ? nombreInstancia[inicio..fin] : nombreInstancia[inicio..];
    }

    private static string ExtraerTipoMotor(string nombreInstancia)
    {
        var inicio = nombreInstancia.IndexOf("engtype_", StringComparison.OrdinalIgnoreCase);
        return inicio >= 0 ? nombreInstancia[(inicio + 8)..] : "other";
    }

    public void Dispose() => Detener();
}