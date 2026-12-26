using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using PitchDrop.Core.Interfaces;

namespace PitchDrop.Audio;

/// <summary>
/// Servicio ligero de clics de cuenta regresiva sintetizados en memoria mediante NAudio.
/// </summary>
public sealed class CountInClickService : ICountInService
{
    private const int SampleRate = 44100;
    private const int Channels = 2;
    private const double ClickDurationSeconds = 0.035;

    private readonly object _lock = new();
    private readonly float[] _accentSamples;
    private readonly float[] _normalSamples;
    private readonly WaveFormat _waveFormat;

    private WaveOut? _outputDevice;
    private MixingSampleProvider? _mixer;
    private bool _disposed;

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="CountInClickService"/> precalculando los clics.
    /// </summary>
    public CountInClickService()
    {
        _waveFormat = WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, Channels);
        _accentSamples = GenerateClickSamples(frequencyHz: 1200.0, amplitude: 0.75f);
        _normalSamples = GenerateClickSamples(frequencyHz: 880.0, amplitude: 0.55f);
    }

    /// <inheritdoc />
    public void PlayClick(bool accent, float volume = 0.8f)
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            EnsureInitialized();
            if (_mixer is null)
            {
                return;
            }

            float[] buffer = accent ? _accentSamples : _normalSamples;
            float clampedVolume = Math.Clamp(volume, 0.0f, 1.0f);
            _mixer.AddMixerInput(new ClickSampleProvider(_waveFormat, buffer, clampedVolume));
        }
    }

    private void EnsureInitialized()
    {
        if (_outputDevice is not null && _mixer is not null)
        {
            return;
        }

        _mixer = new MixingSampleProvider(_waveFormat)
        {
            ReadFully = true
        };

        _outputDevice = new WaveOut();
        _outputDevice.Init(_mixer);
        _outputDevice.Play();
    }

    private static float[] GenerateClickSamples(double frequencyHz, float amplitude)
    {
        int frameCount = (int)(SampleRate * ClickDurationSeconds);
        float[] samples = new float[frameCount * Channels];

        for (int i = 0; i < frameCount; i++)
        {
            double t = (double)i / SampleRate;
            double envelope = Math.Exp(-t * 110.0);
            float sample = (float)(Math.Sin(2.0 * Math.PI * frequencyHz * t) * envelope * amplitude);
            int offset = i * Channels;
            samples[offset] = sample;
            samples[offset + 1] = sample;
        }

        return samples;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        WaveOut? output;
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            output = _outputDevice;
            _outputDevice = null;
            _mixer = null;
        }

        if (output is not null)
        {
            output.Stop();
            output.Dispose();
        }
    }

    private sealed class ClickSampleProvider(WaveFormat waveFormat, float[] samples, float volume) : ISampleProvider
    {
        private int _position;

        public WaveFormat WaveFormat => waveFormat;

        public int Read(Span<float> buffer)
        {
            int remaining = samples.Length - _position;
            if (remaining <= 0)
            {
                return 0;
            }

            int toCopy = Math.Min(remaining, buffer.Length);
            for (int i = 0; i < toCopy; i++)
            {
                buffer[i] = samples[_position + i] * volume;
            }

            _position += toCopy;
            return toCopy;
        }

        public int Read(float[] buffer, int offset, int count)
        {
            return Read(buffer.AsSpan(offset, count));
        }
    }
}
