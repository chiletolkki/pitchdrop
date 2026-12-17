using System.IO;
using System.Text;
using CliWrap;
using CliWrap.Buffered;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using PitchDrop.Core.Interfaces;

namespace PitchDrop.Audio;

/// <summary>
/// Exporta archivos de audio aplicando cambios de tono y velocidad offline mediante
/// <see cref="SoundTouchWaveProvider"/> y codificación a WAV o MP3 (vía <c>ffmpeg.exe</c>).
/// </summary>
public sealed class AudioExporter(string? toolsDirectory = null) : IAudioExporter
{
    private const double MinPitchSemitones = -12.0;
    private const double MaxPitchSemitones = 12.0;
    private const double MinTempoPercent = 50.0;
    private const double MaxTempoPercent = 150.0;

    private readonly string _toolsDirectory = string.IsNullOrWhiteSpace(toolsDirectory)
        ? Path.Combine(AppContext.BaseDirectory, "tools")
        : toolsDirectory;

    private string FfmpegPath => Path.Combine(_toolsDirectory, "ffmpeg.exe");

    /// <inheritdoc />
    public async Task ExportAsync(
        string inputPath,
        string outputPath,
        double pitchSemitones,
        double tempoPercent,
        float pan = 0.0f,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        if (!File.Exists(inputPath))
        {
            throw new FileNotFoundException("No se encontró el archivo de audio de origen.", inputPath);
        }

        if (string.Equals(Path.GetFullPath(inputPath), Path.GetFullPath(outputPath), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("El archivo de salida no puede sobrescribir al archivo de origen.");
        }

        string extension = Path.GetExtension(outputPath).ToLowerInvariant();
        bool isMp3 = extension switch
        {
            ".mp3" => true,
            ".wav" => false,
            _ => throw new NotSupportedException($"Formato de exportación no soportado: '{extension}'. Usa .mp3 o .wav.")
        };

        if (isMp3 && !File.Exists(FfmpegPath))
        {
            throw new FileNotFoundException(
                $"No se encontró ffmpeg.exe en '{_toolsDirectory}'. Coloca ffmpeg.exe en esa carpeta para exportar a MP3.",
                FfmpegPath);
        }

        string? outputDirectory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrWhiteSpace(outputDirectory))
        {
            Directory.CreateDirectory(outputDirectory);
        }

        double clampedPitch = Math.Clamp(pitchSemitones, MinPitchSemitones, MaxPitchSemitones);
        double clampedTempo = Math.Clamp(tempoPercent, MinTempoPercent, MaxTempoPercent);
        float clampedPan = Math.Clamp(pan, -1.0f, 1.0f);

        string wavTarget = isMp3
            ? Path.Combine(Path.GetTempPath(), $"pitchdrop_export_{Guid.NewGuid():N}.wav")
            : outputPath;

        double renderWeight = isMp3 ? 80.0 : 100.0;

        try
        {
            await Task.Run(
                () => RenderToWav(inputPath, wavTarget, clampedPitch, clampedTempo, clampedPan, progress, renderWeight, ct),
                ct).ConfigureAwait(false);

            if (isMp3)
            {
                progress?.Report(80.0);

                BufferedCommandResult result = await Cli.Wrap(FfmpegPath)
                    .WithArguments([
                        "-y",
                        "-i", wavTarget,
                        "-codec:a", "libmp3lame",
                        "-q:a", "0",
                        outputPath
                    ])
                    .WithValidation(CommandResultValidation.None)
                    .ExecuteBufferedAsync(Encoding.UTF8, Encoding.UTF8, ct)
                    .ConfigureAwait(false);

                if (result.ExitCode != 0)
                {
                    string error = string.IsNullOrWhiteSpace(result.StandardError)
                        ? $"ffmpeg finalizó con código {result.ExitCode}."
                        : result.StandardError.Trim();
                    throw new InvalidOperationException($"Error al codificar el archivo MP3: {error}");
                }
            }

            progress?.Report(100.0);
        }
        catch
        {
            TryDeleteFile(outputPath);
            throw;
        }
        finally
        {
            if (isMp3)
            {
                TryDeleteFile(wavTarget);
            }
        }
    }

    private static void RenderToWav(
        string inputPath,
        string wavPath,
        double pitchSemitones,
        double tempoPercent,
        float pan,
        IProgress<double>? progress,
        double renderWeight,
        CancellationToken ct)
    {
        using var reader = new AudioFileReader(inputPath);
        ISampleProvider source = reader.WaveFormat.Channels == 1
            ? new MonoToStereoSampleProvider(reader)
            : reader;

        var provider = new SoundTouchWaveProvider(source)
        {
            PitchSemitones = pitchSemitones,
            Tempo = tempoPercent / 100.0,
            Pan = pan
        };

        var outputFormat = new WaveFormat(source.WaveFormat.SampleRate, 16, source.WaveFormat.Channels);
        using var writer = new WaveFileWriter(wavPath, outputFormat);

        var buffer = new float[8192 * source.WaveFormat.Channels];
        long totalBytes = Math.Max(1, reader.Length);
        double lastReported = -1.0;

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            int samplesRead = provider.Read(buffer, 0, buffer.Length);
            if (samplesRead <= 0)
            {
                break;
            }

            for (int i = 0; i < samplesRead; i++)
            {
                buffer[i] = Math.Clamp(buffer[i], -1.0f, 1.0f);
            }

            writer.WriteSamples(buffer, 0, samplesRead);

            if (progress is not null)
            {
                double ratio = Math.Clamp((double)reader.Position / totalBytes, 0.0, 1.0);
                double percent = ratio * renderWeight;
                if (percent - lastReported >= 0.5)
                {
                    lastReported = percent;
                    progress.Report(percent);
                }
            }
        }

        writer.Flush();
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Ignorar errores al limpiar archivos temporales o parciales.
        }
    }
}
