using NAudio.Dsp;
using NAudio.Wave;

namespace PitchDrop.Audio;

/// <summary>
/// Proveedor DSP en tiempo real con ecualizador gráfico de 7 bandas
/// y atenuador de voz central (preservando frecuencias graves de bombo y bajo).
/// </summary>
public sealed class PracticeDspSampleProvider : ISampleProvider
{
    /// <summary>
    /// Cantidad total de bandas del ecualizador gráfico.
    /// </summary>
    public const int BandCount = 7;

    private const float VocalBassKeepHz = 140.0f;

    private static readonly float[] BandFrequenciesHz =
    [
        60.0f,
        150.0f,
        400.0f,
        1000.0f,
        2500.0f,
        6000.0f,
        12000.0f
    ];

    private readonly ISampleProvider _source;
    private readonly int _sampleRate;
    private readonly int _channels;
    private readonly object _lock = new();

    private readonly BiQuadFilter[] _leftFilters = new BiQuadFilter[BandCount];
    private readonly BiQuadFilter[] _rightFilters = new BiQuadFilter[BandCount];
    private readonly float[] _gainsDb = new float[BandCount];
    private readonly BiQuadFilter _vocalBassKeepFilter;

    private bool _isVocalRemoverEnabled;

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="PracticeDspSampleProvider"/>.
    /// </summary>
    public PracticeDspSampleProvider(ISampleProvider source)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _sampleRate = source.WaveFormat.SampleRate;
        _channels = source.WaveFormat.Channels;

        for (int i = 0; i < BandCount; i++)
        {
            _leftFilters[i] = CreateFilter(i, 0.0f);
            _rightFilters[i] = CreateFilter(i, 0.0f);
        }

        _vocalBassKeepFilter = BiQuadFilter.LowPassFilter(_sampleRate, VocalBassKeepHz, 0.707f);
    }

    /// <inheritdoc />
    public WaveFormat WaveFormat => _source.WaveFormat;

    /// <summary>
    /// Establece la ganancia en decibelios (-12.0 a +12.0 dB) de una banda específica (0 a 6).
    /// </summary>
    public void SetBandGain(int bandIndex, float gainDb)
    {
        if (bandIndex < 0 || bandIndex >= BandCount)
        {
            return;
        }

        float clamped = Math.Clamp(gainDb, -12.0f, 12.0f);
        lock (_lock)
        {
            _gainsDb[bandIndex] = clamped;
            _leftFilters[bandIndex] = CreateFilter(bandIndex, clamped);
            _rightFilters[bandIndex] = CreateFilter(bandIndex, clamped);
        }
    }

    /// <summary>
    /// Obtiene la ganancia actual en decibelios de una banda específica (0 a 6).
    /// </summary>
    public float GetBandGain(int bandIndex)
    {
        if (bandIndex < 0 || bandIndex >= BandCount)
        {
            return 0.0f;
        }

        lock (_lock)
        {
            return _gainsDb[bandIndex];
        }
    }

    /// <summary>
    /// Indica si la atenuación de voz central está habilitada.
    /// </summary>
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
            lock (_lock)
            {
                _isVocalRemoverEnabled = value;
            }
        }
    }

    /// <inheritdoc />
    public int Read(Span<float> buffer)
    {
        int samplesRead = _source.Read(buffer);
        if (samplesRead <= 0)
        {
            return samplesRead;
        }

        lock (_lock)
        {
            bool anyEqActive = false;
            for (int b = 0; b < BandCount; b++)
            {
                if (Math.Abs(_gainsDb[b]) >= 0.05f)
                {
                    anyEqActive = true;
                    break;
                }
            }

            bool applyVocalRemover = _isVocalRemoverEnabled && _channels == 2;
            if (!anyEqActive && !applyVocalRemover)
            {
                return samplesRead;
            }

            if (_channels == 2)
            {
                for (int i = 0; i + 1 < samplesRead; i += 2)
                {
                    float l = buffer[i];
                    float r = buffer[i + 1];

                    if (applyVocalRemover)
                    {
                        float center = (l + r) * 0.5f;
                        float side = (l - r) * 0.65f;
                        float keptBass = _vocalBassKeepFilter.Transform(center);
                        l = keptBass + side;
                        r = keptBass - side;
                    }

                    if (anyEqActive)
                    {
                        for (int b = 0; b < BandCount; b++)
                        {
                            if (Math.Abs(_gainsDb[b]) >= 0.05f)
                            {
                                l = _leftFilters[b].Transform(l);
                                r = _rightFilters[b].Transform(r);
                            }
                        }
                    }

                    buffer[i] = Math.Clamp(l, -1.0f, 1.0f);
                    buffer[i + 1] = Math.Clamp(r, -1.0f, 1.0f);
                }
            }
            else
            {
                for (int i = 0; i < samplesRead; i++)
                {
                    float s = buffer[i];
                    if (anyEqActive)
                    {
                        for (int b = 0; b < BandCount; b++)
                        {
                            if (Math.Abs(_gainsDb[b]) >= 0.05f)
                            {
                                s = _leftFilters[b].Transform(s);
                            }
                        }
                    }

                    buffer[i] = Math.Clamp(s, -1.0f, 1.0f);
                }
            }
        }

        return samplesRead;
    }

    /// <inheritdoc />
    public int Read(float[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    private BiQuadFilter CreateFilter(int bandIndex, float gainDb)
    {
        float freq = BandFrequenciesHz[bandIndex];
        return bandIndex switch
        {
            0 => BiQuadFilter.LowShelf(_sampleRate, freq, 0.7f, gainDb),
            BandCount - 1 => BiQuadFilter.HighShelf(_sampleRate, freq, 0.7f, gainDb),
            _ => BiQuadFilter.PeakingEQ(_sampleRate, freq, 1.0f, gainDb)
        };
    }
}
