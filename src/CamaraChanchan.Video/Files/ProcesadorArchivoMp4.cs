using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using CamaraChanchan.Core.Contracts;
using CamaraChanchan.Core.Models;
using CamaraChanchan.Video.Pipeline;
using OpenCvSharp;

namespace CamaraChanchan.Video.Files;

public sealed class ProcesadorArchivoMp4 : IProcesadorArchivoVideo
{
    private readonly ISegmentadorFondo _segmentador;

    public ProcesadorArchivoMp4(ISegmentadorFondo segmentador)
    {
        _segmentador = segmentador;
    }

    public bool FfmpegDisponible => LocalizarFfmpeg() is not null;

    public Task<ResultadoProcesamientoVideo> ProcesarAsync(
        string rutaEntrada,
        string rutaSalida,
        ConfiguracionEfectos efectos,
        IProgress<ProgresoProcesamientoVideo>? progreso = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(
            () => EjecutarProcesamiento(rutaEntrada, rutaSalida, efectos, progreso, cancellationToken),
            cancellationToken);
    }

    private ResultadoProcesamientoVideo EjecutarProcesamiento(
        string rutaEntrada,
        string rutaSalida,
        ConfiguracionEfectos efectos,
        IProgress<ProgresoProcesamientoVideo>? progreso,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rutaEntrada) || !File.Exists(rutaEntrada))
        {
            return new ResultadoProcesamientoVideo(false, false, rutaSalida, "El archivo de entrada no existe.", 0);
        }

        if (string.IsNullOrWhiteSpace(rutaSalida))
        {
            return new ResultadoProcesamientoVideo(false, false, string.Empty, "Selecciona una ruta de salida válida.", 0);
        }

        if (string.Equals(Path.GetFullPath(rutaEntrada), Path.GetFullPath(rutaSalida), StringComparison.OrdinalIgnoreCase))
        {
            return new ResultadoProcesamientoVideo(false, false, rutaSalida, "La ruta de salida debe ser distinta al video original.", 0);
        }

        var carpetaSalida = Path.GetDirectoryName(rutaSalida);
        if (!string.IsNullOrWhiteSpace(carpetaSalida))
        {
            Directory.CreateDirectory(carpetaSalida);
        }

        using var captura = new VideoCapture(rutaEntrada);
        if (!captura.IsOpened())
        {
            return new ResultadoProcesamientoVideo(false, false, rutaSalida, "No se pudo abrir el archivo de video de entrada.", 0);
        }

        var ancho = (int)captura.Get(VideoCaptureProperties.FrameWidth);
        var alto = (int)captura.Get(VideoCaptureProperties.FrameHeight);
        var fpsRaw = captura.Get(VideoCaptureProperties.Fps);
        var fps = fpsRaw is > 1.0 and <= 240.0 ? fpsRaw : 30.0;
        var totalCuadros = Math.Max(0, (int)Math.Round(captura.Get(VideoCaptureProperties.FrameCount)));

        if (ancho <= 0 || alto <= 0)
        {
            return new ResultadoProcesamientoVideo(false, false, rutaSalida, "No se pudieron leer las dimensiones del video.", 0);
        }

        // Instancia dedicada del pipeline que reutiliza el modelo ONNX ya cargado sin chocar con la vista previa
        using var pipelineArchivo = new MotorPipelineVideo(_segmentador);
        pipelineArchivo.ActualizarConfiguracion(efectos);

        var rutaFfmpeg = LocalizarFfmpeg();
        if (rutaFfmpeg is not null)
        {
            return ProcesarConFfmpeg(captura, pipelineArchivo, rutaFfmpeg, rutaEntrada, rutaSalida, ancho, alto, fps, totalCuadros, progreso, ct);
        }

        return ProcesarConOpenCvRespaldo(captura, pipelineArchivo, rutaSalida, ancho, alto, fps, totalCuadros, progreso, ct);
    }

    private static ResultadoProcesamientoVideo ProcesarConFfmpeg(
        VideoCapture captura,
        MotorPipelineVideo pipeline,
        string rutaFfmpeg,
        string rutaEntrada,
        string rutaSalida,
        int ancho,
        int alto,
        double fps,
        int totalCuadros,
        IProgress<ProgresoProcesamientoVideo>? progreso,
        CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = rutaFfmpeg,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true
        };

        // Codificación H.264 universal + copia exacta del audio original sin recomprimir
        psi.ArgumentList.Add("-y");
        psi.ArgumentList.Add("-loglevel");
        psi.ArgumentList.Add("error");
        psi.ArgumentList.Add("-f");
        psi.ArgumentList.Add("rawvideo");
        psi.ArgumentList.Add("-vcodec");
        psi.ArgumentList.Add("rawvideo");
        psi.ArgumentList.Add("-pix_fmt");
        psi.ArgumentList.Add("bgr24");
        psi.ArgumentList.Add("-s");
        psi.ArgumentList.Add($"{ancho}x{alto}");
        psi.ArgumentList.Add("-r");
        psi.ArgumentList.Add(fps.ToString("0.###", CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("-i");
        psi.ArgumentList.Add("-");
        psi.ArgumentList.Add("-i");
        psi.ArgumentList.Add(rutaEntrada);
        psi.ArgumentList.Add("-map");
        psi.ArgumentList.Add("0:v:0");
        psi.ArgumentList.Add("-map");
        psi.ArgumentList.Add("1:a?");
        psi.ArgumentList.Add("-vf");
        psi.ArgumentList.Add("pad=ceil(iw/2)*2:ceil(ih/2)*2");
        psi.ArgumentList.Add("-c:v");
        psi.ArgumentList.Add("libx264");
        psi.ArgumentList.Add("-preset");
        psi.ArgumentList.Add("veryfast");
        psi.ArgumentList.Add("-crf");
        psi.ArgumentList.Add("20");
        psi.ArgumentList.Add("-pix_fmt");
        psi.ArgumentList.Add("yuv420p");
        psi.ArgumentList.Add("-c:a");
        psi.ArgumentList.Add("copy");
        psi.ArgumentList.Add("-movflags");
        psi.ArgumentList.Add("+faststart");
        psi.ArgumentList.Add(rutaSalida);

        using var proceso = Process.Start(psi);
        if (proceso is null)
        {
            return new ResultadoProcesamientoVideo(false, false, rutaSalida, "No se pudo iniciar FFmpeg.", 0);
        }

        // Drenar stderr en segundo plano para evitar bloqueos del búfer
        var stderrTask = proceso.StandardError.ReadToEndAsync(CancellationToken.None);

        using var matLeido = new Mat();
        using var matBgr = new Mat();

        var bytesPorFila = ancho * 3;
        var bytesCompactos = bytesPorFila * alto;
        var bufferEntrada = Array.Empty<byte>();
        var bufferCompacto = new byte[bytesCompactos];

        var cuadrosProcesados = 0;
        var cronometro = Stopwatch.StartNew();
        var ultimoReporteMs = 0L;

        try
        {
            var stdin = proceso.StandardInput.BaseStream;

            while (captura.Read(matLeido) && !matLeido.Empty())
            {
                ct.ThrowIfCancellationRequested();

                var fuente = AsegurarBgr24(matLeido, matBgr, ancho, alto);
                var stride = (int)fuente.Step();
                var totalBytes = stride * alto;

                if (bufferEntrada.Length != totalBytes)
                {
                    bufferEntrada = new byte[totalBytes];
                }

                Marshal.Copy(fuente.Data, bufferEntrada, 0, totalBytes);

                var cuadroEntrada = new FotogramaVideo
                {
                    DatosBgr24 = bufferEntrada,
                    Ancho = ancho,
                    Alto = alto,
                    Stride = stride
                };

                var cuadroProcesado = pipeline.Procesar(cuadroEntrada);

                if (cuadroProcesado.Stride == bytesPorFila)
                {
                    stdin.Write(cuadroProcesado.DatosBgr24, 0, bytesCompactos);
                }
                else
                {
                    for (var y = 0; y < alto; y++)
                    {
                        Buffer.BlockCopy(
                            cuadroProcesado.DatosBgr24,
                            y * cuadroProcesado.Stride,
                            bufferCompacto,
                            y * bytesPorFila,
                            bytesPorFila);
                    }

                    stdin.Write(bufferCompacto, 0, bytesCompactos);
                }

                cuadrosProcesados++;
                ReportarProgreso(progreso, cuadrosProcesados, totalCuadros, cronometro, ref ultimoReporteMs);
            }

            stdin.Flush();
            proceso.StandardInput.Close();
            proceso.WaitForExit();

            var erroresFfmpeg = stderrTask.GetAwaiter().GetResult().Trim();
            if (proceso.ExitCode != 0)
            {
                EliminarArchivoParcial(rutaSalida);
                var detalle = string.IsNullOrWhiteSpace(erroresFfmpeg)
                    ? $"FFmpeg finalizó con código {proceso.ExitCode}."
                    : $"Error de FFmpeg: {erroresFfmpeg}";
                return new ResultadoProcesamientoVideo(false, false, rutaSalida, detalle, cuadrosProcesados);
            }

            progreso?.Report(new ProgresoProcesamientoVideo(
                cuadrosProcesados,
                Math.Max(cuadrosProcesados, totalCuadros),
                100.0,
                CalcularFps(cuadrosProcesados, cronometro),
                "Exportación completada (H.264 + audio original)"));

            return new ResultadoProcesamientoVideo(
                true,
                true,
                rutaSalida,
                $"Video exportado con audio original ({cuadrosProcesados:N0} cuadros).",
                cuadrosProcesados);
        }
        catch (OperationCanceledException)
        {
            FinalizarProcesoFfmpeg(proceso);
            EliminarArchivoParcial(rutaSalida);
            return new ResultadoProcesamientoVideo(false, false, rutaSalida, "Procesamiento cancelado por el usuario.", cuadrosProcesados);
        }
        catch (Exception ex)
        {
            FinalizarProcesoFfmpeg(proceso);
            EliminarArchivoParcial(rutaSalida);
            return new ResultadoProcesamientoVideo(false, false, rutaSalida, $"Error durante la exportación: {ex.Message}", cuadrosProcesados);
        }
    }

    private static ResultadoProcesamientoVideo ProcesarConOpenCvRespaldo(
        VideoCapture captura,
        MotorPipelineVideo pipeline,
        string rutaSalida,
        int ancho,
        int alto,
        double fps,
        int totalCuadros,
        IProgress<ProgresoProcesamientoVideo>? progreso,
        CancellationToken ct)
    {
        using var writer = new VideoWriter(rutaSalida, FourCC.MP4V, fps, new Size(ancho, alto));
        if (!writer.IsOpened())
        {
            return new ResultadoProcesamientoVideo(false, false, rutaSalida, "No se pudo crear el archivo MP4 de salida.", 0);
        }

        using var matLeido = new Mat();
        using var matBgr = new Mat();
        using var matSalida = new Mat(alto, ancho, MatType.CV_8UC3);

        var bufferEntrada = Array.Empty<byte>();
        var cuadrosProcesados = 0;
        var cronometro = Stopwatch.StartNew();
        var ultimoReporteMs = 0L;

        try
        {
            while (captura.Read(matLeido) && !matLeido.Empty())
            {
                ct.ThrowIfCancellationRequested();

                var fuente = AsegurarBgr24(matLeido, matBgr, ancho, alto);
                var stride = (int)fuente.Step();
                var totalBytes = stride * alto;

                if (bufferEntrada.Length != totalBytes)
                {
                    bufferEntrada = new byte[totalBytes];
                }

                Marshal.Copy(fuente.Data, bufferEntrada, 0, totalBytes);

                var cuadroEntrada = new FotogramaVideo
                {
                    DatosBgr24 = bufferEntrada,
                    Ancho = ancho,
                    Alto = alto,
                    Stride = stride
                };

                var cuadroProcesado = pipeline.Procesar(cuadroEntrada);

                var strideSalida = (int)matSalida.Step();
                if (strideSalida == cuadroProcesado.Stride)
                {
                    Marshal.Copy(cuadroProcesado.DatosBgr24, 0, matSalida.Data, totalBytes);
                }
                else
                {
                    var bytesFila = ancho * 3;
                    for (var y = 0; y < alto; y++)
                    {
                        Marshal.Copy(
                            cuadroProcesado.DatosBgr24,
                            y * cuadroProcesado.Stride,
                            IntPtr.Add(matSalida.Data, y * strideSalida),
                            bytesFila);
                    }
                }

                writer.Write(matSalida);
                cuadrosProcesados++;
                ReportarProgreso(progreso, cuadrosProcesados, totalCuadros, cronometro, ref ultimoReporteMs);
            }

            progreso?.Report(new ProgresoProcesamientoVideo(
                cuadrosProcesados,
                Math.Max(cuadrosProcesados, totalCuadros),
                100.0,
                CalcularFps(cuadrosProcesados, cronometro),
                "Exportado solo video (instala FFmpeg para conservar audio)"));

            return new ResultadoProcesamientoVideo(
                true,
                false,
                rutaSalida,
                $"Video exportado sin audio ({cuadrosProcesados:N0} cuadros). Instala FFmpeg para conservar el audio original.",
                cuadrosProcesados);
        }
        catch (OperationCanceledException)
        {
            writer.Release();
            EliminarArchivoParcial(rutaSalida);
            return new ResultadoProcesamientoVideo(false, false, rutaSalida, "Procesamiento cancelado por el usuario.", cuadrosProcesados);
        }
        catch (Exception ex)
        {
            writer.Release();
            EliminarArchivoParcial(rutaSalida);
            return new ResultadoProcesamientoVideo(false, false, rutaSalida, $"Error durante la exportación: {ex.Message}", cuadrosProcesados);
        }
    }

    private static Mat AsegurarBgr24(Mat origen, Mat destino, int ancho, int alto)
    {
        if (origen.Type() == MatType.CV_8UC3 && origen.Cols == ancho && origen.Rows == alto)
            return origen;

        if (origen.Type() == MatType.CV_8UC4)
        {
            Cv2.CvtColor(origen, destino, ColorConversionCodes.BGRA2BGR);
        }
        else if (origen.Type() == MatType.CV_8UC1)
        {
            Cv2.CvtColor(origen, destino, ColorConversionCodes.GRAY2BGR);
        }
        else
        {
            origen.CopyTo(destino);
        }

        if (destino.Cols != ancho || destino.Rows != alto)
        {
            Cv2.Resize(destino, destino, new Size(ancho, alto), 0, 0, InterpolationFlags.Linear);
        }

        return destino;
    }

    private static void ReportarProgreso(
        IProgress<ProgresoProcesamientoVideo>? progreso,
        int cuadrosProcesados,
        int totalCuadros,
        Stopwatch cronometro,
        ref long ultimoReporteMs)
    {
        if (progreso is null)
            return;

        var ahoraMs = cronometro.ElapsedMilliseconds;
        if (ahoraMs - ultimoReporteMs < 150)
            return;

        ultimoReporteMs = ahoraMs;
        var fpsProc = CalcularFps(cuadrosProcesados, cronometro);
        var pct = totalCuadros > 0
            ? Math.Clamp((cuadrosProcesados * 100.0) / totalCuadros, 0.0, 99.5)
            : 0.0;

        var mensaje = totalCuadros > 0
            ? $"Procesando cuadro {cuadrosProcesados:N0} de {totalCuadros:N0} ({fpsProc:0.0} FPS)"
            : $"Procesando cuadro {cuadrosProcesados:N0} ({fpsProc:0.0} FPS)";

        progreso.Report(new ProgresoProcesamientoVideo(cuadrosProcesados, totalCuadros, pct, fpsProc, mensaje));
    }

    private static double CalcularFps(int cuadros, Stopwatch cronometro)
    {
        var segundos = cronometro.Elapsed.TotalSeconds;
        return segundos > 0.05 ? cuadros / segundos : 0.0;
    }

    private static string? LocalizarFfmpeg()
    {
        var rutasLocales = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "tools", "ffmpeg.exe"),
            Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe"),
            Path.Combine(Environment.CurrentDirectory, "tools", "ffmpeg.exe")
        };

        foreach (var ruta in rutasLocales)
        {
            if (File.Exists(ruta))
                return ruta;
        }

        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(pathEnv))
        {
            foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    var candidato = Path.Combine(dir.Trim(), "ffmpeg.exe");
                    if (File.Exists(candidato))
                        return candidato;
                }
                catch
                {
                    // Ignorar rutas inválidas en PATH.
                }
            }
        }

        return null;
    }

    private static void FinalizarProcesoFfmpeg(Process proceso)
    {
        try
        {
            if (!proceso.HasExited)
            {
                proceso.Kill(entireProcessTree: true);
                proceso.WaitForExit(1500);
            }
        }
        catch
        {
            // Ignorar si ya cerró.
        }
    }

    private static void EliminarArchivoParcial(string rutaSalida)
    {
        try
        {
            if (File.Exists(rutaSalida))
            {
                File.Delete(rutaSalida);
            }
        }
        catch
        {
            // Ignorar si Windows mantiene el bloqueo momentáneamente.
        }
    }
}