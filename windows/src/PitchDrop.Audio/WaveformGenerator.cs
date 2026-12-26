using System.Collections.Concurrent;
using System.IO;
using NAudio.Wave;
using PitchDrop.Core.Interfaces;

namespace PitchDrop.Audio;

/// <summary>
/// Implementación de <see cref="IWaveformGenerator"/> basada en energía RMS por segmento
/// con expansión de contraste para mostrar dinámicas reales incluso en mezclas comprimidas.
/// </summary>
public sealed class WaveformGenerator : IWaveformGenerator
{
    private readonly ConcurrentDictionary<string, float[]> _cache = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public Task<float[]> GeneratePeaksAsync(string filePath, int bucketCount = 240, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath) || bucketCount <= 0)
        {
            return Task.FromResult(Array.Empty<float>());
        }

        string cacheKey = $"{filePath}|{File.GetLastWriteTimeUtc(filePath).Ticks}|{bucketCount}|rms1";
        if (_cache.TryGetValue(cacheKey, out float[]? cached))
        {
            return Task.FromResult(cached);
        }

        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();

            double[] sumSquares = new double[bucketCount];
            long[] counts = new long[bucketCount];
            using var reader = new AudioFileReader(filePath);

            long totalSamples = reader.Length / sizeof(float);
            if (totalSamples <= 0)
            {
                return Array.Empty<float>();
            }

            float[] buffer = new float[16384];
            long sampleIndex = 0;

            int samplesRead;
            while ((samplesRead = reader.Read(buffer.AsSpan())) > 0)
            {
                ct.ThrowIfCancellationRequested();

                for (int i = 0; i < samplesRead; i++)
                {
                    int bucket = (int)Math.Min(bucketCount - 1, ((sampleIndex + i) * bucketCount) / totalSamples);
                    double sample = buffer[i];
                    sumSquares[bucket] += sample * sample;
                    counts[bucket]++;
                }

                sampleIndex += samplesRead;
            }

            double[] rmsValues = new double[bucketCount];
            double maxRms = 0.0;
            for (int b = 0; b < bucketCount; b++)
            {
                double rms = counts[b] > 0 ? Math.Sqrt(sumSquares[b] / counts[b]) : 0.0;
                rmsValues[b] = rms;
                if (rms > maxRms)
                {
                    maxRms = rms;
                }
            }

            float[] peaks = new float[bucketCount];
            if (maxRms <= 0.0001)
            {
                _cache[cacheKey] = peaks;
                return peaks;
            }

            double activeThreshold = maxRms * 0.05;
            List<double> active = [];
            for (int b = 0; b < bucketCount; b++)
            {
                if (rmsValues[b] > activeThreshold)
                {
                    active.Add(rmsValues[b]);
                }
            }

            double floor = 0.0;
            if (active.Count > 0)
            {
                active.Sort();
                int p10Index = Math.Clamp((int)(active.Count * 0.10), 0, active.Count - 1);
                floor = active[p10Index] * 0.45;
            }

            double range = Math.Max(0.0001, maxRms - floor);
            for (int b = 0; b < bucketCount; b++)
            {
                double rms = rmsValues[b];
                if (rms <= 0.001)
                {
                    peaks[b] = 0.0f;
                    continue;
                }

                double norm = Math.Clamp((rms - floor) / range, 0.0, 1.0);
                peaks[b] = (float)(0.08 + (0.92 * Math.Pow(norm, 1.45)));
            }

            _cache[cacheKey] = peaks;
            return peaks;
        }, ct);
    }
}
