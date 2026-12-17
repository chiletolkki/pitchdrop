using NAudio.Wave;
using SoundTouch;

namespace PitchDrop.Audio;

/// <summary>
/// Proveedor de muestras que aplica cambios independientes de tono (pitch) y velocidad (tempo)
/// en tiempo real usando <see cref="SoundTouchProcessor"/> sobre un <see cref="ISampleProvider"/>.
/// </summary>
public sealed class SoundTouchWaveProvider : ISampleProvider
{
    private readonly ISampleProvider _sourceProvider;
    private readonly Func<bool>? _onBeforeSourceRead;
    private readonly SoundTouchProcessor _processor;
    private readonly float[] _sourceReadBuffer;
    private readonly object _syncLock = new();
    private float _pan;
    private bool _endReached;

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="SoundTouchWaveProvider"/>.
    /// </summary>
    /// <param name="sourceProvider">Proveedor de muestras IEEE float de origen.</param>
    /// <param name="onBeforeSourceRead">
    /// Callback opcional invocado antes de leer del origen; si devuelve <see langword="true"/>,
    /// se limpia el búfer interno de SoundTouch (por ejemplo, tras un salto de loop A-B).
    /// </param>
    public SoundTouchWaveProvider(ISampleProvider sourceProvider, Func<bool>? onBeforeSourceRead = null)
    {
        ArgumentNullException.ThrowIfNull(sourceProvider);

        if (sourceProvider.WaveFormat.Encoding != WaveFormatEncoding.IeeeFloat)
        {
            throw new ArgumentException("El proveedor de origen debe tener formato IEEE float.", nameof(sourceProvider));
        }

        _sourceProvider = sourceProvider;
        _onBeforeSourceRead = onBeforeSourceRead;
        _processor = new SoundTouchProcessor
        {
            SampleRate = sourceProvider.WaveFormat.SampleRate,
            Channels = sourceProvider.WaveFormat.Channels
        };
        _sourceReadBuffer = new float[4096 * sourceProvider.WaveFormat.Channels];
    }

    /// <inheritdoc />
    public WaveFormat WaveFormat => _sourceProvider.WaveFormat;

    /// <summary>
    /// Obtiene o establece el ajuste de tono en semitonos (-12.0 a +12.0).
    /// </summary>
    public double PitchSemitones
    {
        get
        {
            lock (_syncLock)
            {
                return _processor.PitchSemiTones;
            }
        }
        set
        {
            lock (_syncLock)
            {
                _processor.PitchSemiTones = value;
            }
        }
    }

    /// <summary>
    /// Obtiene o establece el factor multiplicador de velocidad/tempo (por ejemplo, 1.0 = 100%).
    /// </summary>
    public double Tempo
    {
        get
        {
            lock (_syncLock)
            {
                return _processor.Tempo;
            }
        }
        set
        {
            lock (_syncLock)
            {
                _processor.Tempo = value;
            }
        }
    }

    /// <summary>
    /// Obtiene o establece el balance estéreo (-1.0 = solo izquierdo, 0.0 = centro, +1.0 = solo derecho).
    /// </summary>
    public float Pan
    {
        get
        {
            lock (_syncLock)
            {
                return _pan;
            }
        }
        set
        {
            float clamped = Math.Clamp(value, -1.0f, 1.0f);
            lock (_syncLock)
            {
                _pan = clamped;
            }
        }
    }

    /// <summary>
    /// Limpia las muestras acumuladas en el procesador DSP y reinicia el estado de fin de flujo.
    /// </summary>
    public void Clear()
    {
        lock (_syncLock)
        {
            _processor.Clear();
            _endReached = false;
        }
    }

    /// <summary>
    /// Ejecuta una operación sobre el origen de audio de forma sincronizada con el hilo de lectura.
    /// </summary>
    /// <param name="action">Acción a ejecutar bajo el bloqueo de lectura.</param>
    public void ExecuteSynchronized(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        lock (_syncLock)
        {
            action();
        }
    }

    /// <inheritdoc />
    public int Read(float[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return Read(buffer.AsSpan(offset, count));
    }

    /// <inheritdoc />
    public int Read(Span<float> buffer)
    {
        int channels = WaveFormat.Channels;
        int count = buffer.Length;
        int samplesWritten = 0;
        float pan;

        lock (_syncLock)
        {
            pan = _pan;
            if (_endReached && _processor.AvailableSamples == 0)
            {
                return 0;
            }

            while (samplesWritten < count)
            {
                if (_processor.AvailableSamples == 0 && !_endReached)
                {
                    if (_onBeforeSourceRead?.Invoke() == true)
                    {
                        _processor.Clear();
                    }

                    int read = _sourceProvider.Read(_sourceReadBuffer.AsSpan());
                    if (read == 0)
                    {
                        if (_onBeforeSourceRead?.Invoke() == true)
                        {
                            _processor.Clear();
                            continue;
                        }

                        _endReached = true;
                        _processor.Flush();
                        if (_processor.AvailableSamples == 0)
                        {
                            break;
                        }
                    }
                    else
                    {
                        _processor.PutSamples(_sourceReadBuffer.AsSpan(0, read), read / channels);
                    }
                }

                int maxFrames = (count - samplesWritten) / channels;
                if (maxFrames <= 0)
                {
                    break;
                }

                if (_processor.AvailableSamples > 0)
                {
                    int receivedFrames = _processor.ReceiveSamples(
                        buffer.Slice(samplesWritten, maxFrames * channels),
                        maxFrames);

                    if (receivedFrames == 0)
                    {
                        break;
                    }

                    samplesWritten += receivedFrames * channels;
                }

                if (_endReached && _processor.AvailableSamples == 0)
                {
                    break;
                }
            }
        }

        if (channels == 2 && pan != 0.0f && samplesWritten > 0)
        {
            float leftGain = pan <= 0.0f ? 1.0f : 1.0f - pan;
            float rightGain = pan >= 0.0f ? 1.0f : 1.0f + pan;

            for (int i = 0; i + 1 < samplesWritten; i += 2)
            {
                buffer[i] *= leftGain;
                buffer[i + 1] *= rightGain;
            }
        }

        return samplesWritten;
    }
}
