using System.IO;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using PitchDrop.Core.Interfaces;

namespace PitchDrop.Audio;

/// <summary>
/// Motor de reproducción de audio basado en NAudio y SoundTouch con soporte de pitch, tempo y loop A-B en tiempo real.
/// </summary>
public sealed class NAudioEngine : IAudioEngine
{
    private const double MinPitchSemitones = -12.0;
    private const double MaxPitchSemitones = 12.0;
    private const double MinTempoPercent = 50.0;
    private const double MaxTempoPercent = 150.0;

    private readonly object _lock = new();
    private readonly object _loopLock = new();

    private IWavePlayer? _outputDevice;
    private AudioFileReader? _audioFileReader;
    private SoundTouchWaveProvider? _soundTouchProvider;
    private PracticeDspSampleProvider? _dspProvider;

    private double _pitchSemitones;
    private double _tempoPercent = 100.0;
    private float _volume = 1.0f;
    private float _pan;
    private readonly float[] _eqBandGains = new float[PracticeDspSampleProvider.BandCount];
    private bool _isVocalRemoverEnabled;

    private TimeSpan? _loopStart;
    private TimeSpan? _loopEnd;
    private bool _isLoopEnabled;

    private bool _disposed;
    private volatile bool _suppressPlaybackStopped;

    /// <inheritdoc />
    public event EventHandler? LoopIterationCompleted;

    /// <inheritdoc />
    public double PitchSemitones
    {
        get
        {
            lock (_lock)
            {
                return _pitchSemitones;
            }
        }
        set
        {
            double clamped = Math.Clamp(value, MinPitchSemitones, MaxPitchSemitones);
            SoundTouchWaveProvider? provider;
            lock (_lock)
            {
                _pitchSemitones = clamped;
                provider = _soundTouchProvider;
            }

            if (provider is not null)
            {
                provider.PitchSemitones = clamped;
            }
        }
    }

    /// <inheritdoc />
    public double TempoPercent
    {
        get
        {
            lock (_lock)
            {
                return _tempoPercent;
            }
        }
        set
        {
            double clamped = Math.Clamp(value, MinTempoPercent, MaxTempoPercent);
            SoundTouchWaveProvider? provider;
            lock (_lock)
            {
                _tempoPercent = clamped;
                provider = _soundTouchProvider;
            }

            if (provider is not null)
            {
                provider.Tempo = clamped / 100.0;
            }
        }
    }

    /// <inheritdoc />
    public float Volume
    {
        get
        {
            lock (_lock)
            {
                return _volume;
            }
        }
        set
        {
            float clamped = Math.Clamp(value, 0.0f, 1.0f);
            AudioFileReader? reader;
            lock (_lock)
            {
                _volume = clamped;
                reader = _audioFileReader;
            }

            if (reader is not null)
            {
                reader.Volume = clamped;
            }
        }
    }

    /// <inheritdoc />
    public float Pan
    {
        get
        {
            lock (_lock)
            {
                return _pan;
            }
        }
        set
        {
            float clamped = Math.Clamp(value, -1.0f, 1.0f);
            SoundTouchWaveProvider? provider;
            lock (_lock)
            {
                _pan = clamped;
                provider = _soundTouchProvider;
            }

            if (provider is not null)
            {
                provider.Pan = clamped;
            }
        }
    }

    /// <inheritdoc />
    public void SetEqBandGain(int bandIndex, float gainDb)
    {
        if (bandIndex < 0 || bandIndex >= PracticeDspSampleProvider.BandCount)
        {
            return;
        }

        float clamped = Math.Clamp(gainDb, -12.0f, 12.0f);
        PracticeDspSampleProvider? dsp;
        lock (_lock)
        {
            _eqBandGains[bandIndex] = clamped;
            dsp = _dspProvider;
        }

        dsp?.SetBandGain(bandIndex, clamped);
    }

    /// <inheritdoc />
    public float GetEqBandGain(int bandIndex)
    {
        if (bandIndex < 0 || bandIndex >= PracticeDspSampleProvider.BandCount)
        {
            return 0.0f;
        }

        lock (_lock)
        {
            return _eqBandGains[bandIndex];
        }
    }

    /// <inheritdoc />
    public bool IsVocalRemoverEnabled
    {
        get
        {
            lock (_lock)
            {
                return _isVocalRemoverEnabled;
            }
        }
        set
        {
            PracticeDspSampleProvider? dsp;
            lock (_lock)
            {
                _isVocalRemoverEnabled = value;
                dsp = _dspProvider;
            }

            if (dsp is not null)
            {
                dsp.IsVocalRemoverEnabled = value;
            }
        }
    }

    /// <inheritdoc />
    public TimeSpan CurrentTime
    {
        get
        {
            AudioFileReader? reader;
            lock (_lock)
            {
                reader = _audioFileReader;
            }

            return reader?.CurrentTime ?? TimeSpan.Zero;
        }
    }

    /// <inheritdoc />
    public TimeSpan TotalTime
    {
        get
        {
            AudioFileReader? reader;
            lock (_lock)
            {
                reader = _audioFileReader;
            }

            return reader?.TotalTime ?? TimeSpan.Zero;
        }
    }

    /// <inheritdoc />
    public bool IsPlaying
    {
        get
        {
            IWavePlayer? output;
            lock (_lock)
            {
                output = _outputDevice;
            }

            return output?.PlaybackState == PlaybackState.Playing;
        }
    }

    /// <inheritdoc />
    public TimeSpan? LoopStart
    {
        get
        {
            lock (_loopLock)
            {
                return _loopStart;
            }
        }
        set
        {
            lock (_loopLock)
            {
                _loopStart = value;
            }
        }
    }

    /// <inheritdoc />
    public TimeSpan? LoopEnd
    {
        get
        {
            lock (_loopLock)
            {
                return _loopEnd;
            }
        }
        set
        {
            lock (_loopLock)
            {
                _loopEnd = value;
            }
        }
    }

    /// <inheritdoc />
    public bool IsLoopEnabled
    {
        get
        {
            lock (_loopLock)
            {
                return _isLoopEnabled;
            }
        }
        set
        {
            lock (_loopLock)
            {
                _isLoopEnabled = value;
            }
        }
    }

    /// <inheritdoc />
    public event EventHandler? PlaybackStopped;

    /// <inheritdoc />
    public void Load(string filePath)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("No se encontró el archivo de audio especificado.", filePath);
        }

        DisposePlaybackResources();

        lock (_loopLock)
        {
            _loopStart = null;
            _loopEnd = null;
            _isLoopEnabled = false;
        }

        double pitch;
        double tempo;
        float volume;
        float pan;
        float[] eqGains = new float[PracticeDspSampleProvider.BandCount];
        bool vocalRemover;
        lock (_lock)
        {
            pitch = _pitchSemitones;
            tempo = _tempoPercent;
            volume = _volume;
            pan = _pan;
            Array.Copy(_eqBandGains, eqGains, PracticeDspSampleProvider.BandCount);
            vocalRemover = _isVocalRemoverEnabled;
        }

        AudioFileReader? reader = null;
        WaveOut? output = null;

        try
        {
            reader = new AudioFileReader(filePath)
            {
                Volume = volume
            };

            ISampleProvider source = reader.WaveFormat.Channels == 1
                ? new MonoToStereoSampleProvider(reader)
                : reader;

            var capturedReader = reader;
            var soundTouch = new SoundTouchWaveProvider(source, () => CheckAndApplyLoop(capturedReader))
            {
                PitchSemitones = pitch,
                Tempo = tempo / 100.0,
                Pan = pan
            };

            var dsp = new PracticeDspSampleProvider(soundTouch)
            {
                IsVocalRemoverEnabled = vocalRemover
            };
            for (int i = 0; i < PracticeDspSampleProvider.BandCount; i++)
            {
                dsp.SetBandGain(i, eqGains[i]);
            }

            output = new WaveOut();
            output.PlaybackStopped += OnOutputDevicePlaybackStopped;
            output.Init(dsp);

            lock (_lock)
            {
                _audioFileReader = reader;
                _soundTouchProvider = soundTouch;
                _dspProvider = dsp;
                _outputDevice = output;
            }
        }
        catch
        {
            if (output is not null)
            {
                output.PlaybackStopped -= OnOutputDevicePlaybackStopped;
                output.Dispose();
            }

            reader?.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public void Unload()
    {
        DisposePlaybackResources();

        lock (_loopLock)
        {
            _loopStart = null;
            _loopEnd = null;
            _isLoopEnabled = false;
        }
    }

    /// <inheritdoc />
    public void Play()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        IWavePlayer? output;
        AudioFileReader? reader;
        SoundTouchWaveProvider? soundTouch;
        lock (_lock)
        {
            output = _outputDevice;
            reader = _audioFileReader;
            soundTouch = _soundTouchProvider;
        }

        if (output is null || reader is null || soundTouch is null)
        {
            return;
        }

        if (reader.CurrentTime >= reader.TotalTime)
        {
            soundTouch.ExecuteSynchronized(() => reader.CurrentTime = TimeSpan.Zero);
            soundTouch.Clear();
        }
        else
        {
            TimeSpan? loopStart;
            TimeSpan? loopEnd;
            bool loopEnabled;
            lock (_loopLock)
            {
                loopStart = _loopStart;
                loopEnd = _loopEnd;
                loopEnabled = _isLoopEnabled;
            }

            if (loopEnabled && loopStart.HasValue && loopEnd.HasValue && loopEnd.Value > loopStart.Value)
            {
                TimeSpan current = reader.CurrentTime;
                if (current < loopStart.Value || current >= loopEnd.Value)
                {
                    soundTouch.ExecuteSynchronized(() => reader.CurrentTime = loopStart.Value);
                    soundTouch.Clear();
                }
            }
        }

        output.Play();
    }

    /// <inheritdoc />
    public void Pause()
    {
        IWavePlayer? output;
        lock (_lock)
        {
            output = _outputDevice;
        }

        output?.Pause();
    }

    /// <inheritdoc />
    public void Stop()
    {
        IWavePlayer? output;
        AudioFileReader? reader;
        SoundTouchWaveProvider? soundTouch;
        lock (_lock)
        {
            output = _outputDevice;
            reader = _audioFileReader;
            soundTouch = _soundTouchProvider;
        }

        output?.Stop();

        if (reader is not null && soundTouch is not null)
        {
            soundTouch.ExecuteSynchronized(() => reader.CurrentTime = TimeSpan.Zero);
            soundTouch.Clear();
        }
    }

    /// <inheritdoc />
    public void Seek(TimeSpan position)
    {
        AudioFileReader? reader;
        SoundTouchWaveProvider? soundTouch;
        lock (_lock)
        {
            reader = _audioFileReader;
            soundTouch = _soundTouchProvider;
        }

        if (reader is null || soundTouch is null)
        {
            return;
        }

        TimeSpan clamped = position < TimeSpan.Zero
            ? TimeSpan.Zero
            : (position > reader.TotalTime ? reader.TotalTime : position);

        soundTouch.ExecuteSynchronized(() => reader.CurrentTime = clamped);
        soundTouch.Clear();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        DisposePlaybackResources();
    }

    private bool CheckAndApplyLoop(AudioFileReader reader)
    {
        bool enabled;
        TimeSpan? start;
        TimeSpan? end;

        lock (_loopLock)
        {
            enabled = _isLoopEnabled;
            start = _loopStart;
            end = _loopEnd;
        }

        if (!enabled || !start.HasValue || !end.HasValue || end.Value <= start.Value || start.Value >= reader.TotalTime)
        {
            return false;
        }

        TimeSpan effectiveEnd = end.Value > reader.TotalTime ? reader.TotalTime : end.Value;
        if (reader.CurrentTime >= effectiveEnd)
        {
            reader.CurrentTime = start.Value;
            ThreadPool.QueueUserWorkItem(_ => LoopIterationCompleted?.Invoke(this, EventArgs.Empty));
            return true;
        }

        return false;
    }

    private void OnOutputDevicePlaybackStopped(object? sender, StoppedEventArgs e)
    {
        if (_suppressPlaybackStopped)
        {
            return;
        }

        PlaybackStopped?.Invoke(this, EventArgs.Empty);
    }

    private void DisposePlaybackResources()
    {
        IWavePlayer? output;
        AudioFileReader? reader;

        lock (_lock)
        {
            output = _outputDevice;
            reader = _audioFileReader;
            _outputDevice = null;
            _audioFileReader = null;
            _soundTouchProvider = null;
            _dspProvider = null;
        }

        // Liberar fuera de _lock para evitar deadlocks con el hilo de reproducción de WaveOutEvent.
        if (output is not null)
        {
            _suppressPlaybackStopped = true;
            try
            {
                output.PlaybackStopped -= OnOutputDevicePlaybackStopped;
                output.Stop();
                output.Dispose();
            }
            finally
            {
                _suppressPlaybackStopped = false;
            }
        }

        reader?.Dispose();
    }
}
