using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PitchDrop.Core.Interfaces;
using PitchDrop.Core.Models;
using PitchDrop.Desktop.Services;

namespace PitchDrop.Desktop.ViewModels;

/// <summary>
/// ViewModel del reproductor local con controles de transporte, pitch, tempo, loop A-B y persistencia de presets.
/// </summary>
public partial class PlayerViewModel : ObservableObject, IDisposable
{
    private static readonly string[] DefaultPracticeCardOrder = ["Loop", "SpeedTrainer", "CountIn", "Equalizer"];

    private readonly IAudioEngine _audioEngine;
    private readonly IAudioExporter _audioExporter;
    private readonly IFileDialogService _fileDialogService;
    private readonly ITrackRepository _trackRepository;
    private readonly IPlaylistRepository _playlistRepository;
    private readonly IPlaybackQueueService _playbackQueue;
    private readonly ILibraryNotifier _libraryNotifier;
    private readonly INotificationService _notificationService;
    private readonly IAppSettingsService _appSettings;
    private readonly ICountInService _countInService;
    private readonly IWaveformGenerator _waveformGenerator;
    private readonly DispatcherTimer _positionTimer;
    private readonly DispatcherTimer _presetSaveTimer;
    private readonly DispatcherTimer _volumeSaveTimer;

    private CancellationTokenSource? _exportCts;
    private CancellationTokenSource? _countInCts;
    private CancellationTokenSource? _waveformCts;
    private List<string> _practiceCardOrder = [.. DefaultPracticeCardOrder];
    private Track? _currentTrack;
    private TrackPreset? _currentPreset;
    private bool _isRestoringPreset;
    private bool _isInitializingEq;
    private bool _hasPendingPresetSave;
    private bool _isManualStop;
    private double _volumeBeforeMute = 100.0;
    private bool _disposed;

    [ObservableProperty]
    private int? _currentTrackId;

    [ObservableProperty]
    private string? _currentFilePath;

    [ObservableProperty]
    private string _trackTitle = "Ninguna pista cargada";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ArtistDisplay))]
    private string _trackArtist = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasThumbnail))]
    private string? _thumbnailPath;

    [ObservableProperty]
    private string _statusMessage = "Abre un archivo .mp3, .m4a o .wav para comenzar.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowStatusMessage))]
    private bool _hasError;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(
        nameof(TogglePlayPauseCommand),
        nameof(StopCommand),
        nameof(SetLoopACommand),
        nameof(SetLoopBCommand),
        nameof(ClearLoopCommand),
        nameof(RestartLoopCommand),
        nameof(ExportAudioCommand),
        nameof(OpenFileLocationCommand),
        nameof(PreviousTrackCommand),
        nameof(NextTrackCommand))]
    [NotifyPropertyChangedFor(nameof(CanToggleLoop), nameof(CanExport), nameof(ShowStatusMessage))]
    private bool _hasTrack;

    [ObservableProperty]
    private bool _isUserDragging;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayPauseText))]
    private bool _isPlaying;

    [ObservableProperty]
    private double _durationSeconds;

    [ObservableProperty]
    private double _positionSeconds;

    [ObservableProperty]
    private string _currentTimeText = "00:00";

    [ObservableProperty]
    private string _totalTimeText = "00:00";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PitchDisplay))]
    private double _pitchSemitones;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TempoDisplay))]
    private double _tempoPercent = 100.0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VolumeDisplay))]
    private double _volumePercent = 100.0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PanDisplay))]
    private double _pan;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestartLoopCommand))]
    [NotifyPropertyChangedFor(nameof(LoopStartText), nameof(LoopStartSeconds), nameof(CanToggleLoop))]
    private TimeSpan? _loopStart;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestartLoopCommand))]
    [NotifyPropertyChangedFor(nameof(LoopEndText), nameof(LoopEndSeconds), nameof(CanToggleLoop))]
    private TimeSpan? _loopEnd;

    [ObservableProperty]
    private bool _isLoopEnabled;

    [ObservableProperty]
    private bool _isAdvancedMode;

    [ObservableProperty]
    private bool _isPlaylistPanelVisible = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpeedTrainerStatusText))]
    private bool _isSpeedTrainerEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpeedTrainerStartDisplay), nameof(SpeedTrainerStatusText))]
    private double _speedTrainerStartPercent = 70.0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpeedTrainerTargetDisplay), nameof(SpeedTrainerStatusText))]
    private double _speedTrainerTargetPercent = 100.0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpeedTrainerStepDisplay), nameof(SpeedTrainerStatusText))]
    private double _speedTrainerStepPercent = 5.0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpeedTrainerLoopsDisplay), nameof(SpeedTrainerStatusText))]
    private int _speedTrainerLoopsPerStep = 2;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpeedTrainerStatusText))]
    private int _speedTrainerCurrentLoop;

    [ObservableProperty]
    private bool _isCountInEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountInBeatsDisplay), nameof(CountInOverlayText))]
    private int _countInBeats = 4;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountInBpmDisplay))]
    private int _countInBpm = 100;

    [ObservableProperty]
    private bool _countInOnLoopRepeat;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCountingIn), nameof(CountInOverlayText))]
    private int _countInCurrentBeat;

    [ObservableProperty]
    private IReadOnlyList<float>? _waveformPeaks;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EqBand0Display), nameof(EqBandGains))]
    private double _eqBand0Db;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EqBand1Display), nameof(EqBandGains))]
    private double _eqBand1Db;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EqBand2Display), nameof(EqBandGains))]
    private double _eqBand2Db;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EqBand3Display), nameof(EqBandGains))]
    private double _eqBand3Db;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EqBand4Display), nameof(EqBandGains))]
    private double _eqBand4Db;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EqBand5Display), nameof(EqBandGains))]
    private double _eqBand5Db;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EqBand6Display), nameof(EqBandGains))]
    private double _eqBand6Db;

    [ObservableProperty]
    private bool _isVocalRemoverEnabled;

    [ObservableProperty]
    private int _loopCardRow;

    [ObservableProperty]
    private int _speedTrainerCardRow = 1;

    [ObservableProperty]
    private int _countInCardRow = 2;

    [ObservableProperty]
    private int _equalizerCardRow = 3;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportAudioCommand), nameof(CancelExportCommand))]
    [NotifyPropertyChangedFor(nameof(CanExport), nameof(ShowExportPanel))]
    private bool _isExporting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExportProgressText))]
    private double _exportProgress;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowExportPanel))]
    private string _exportStatusMessage = string.Empty;

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="PlayerViewModel"/>.
    /// </summary>
    public PlayerViewModel(
        IAudioEngine audioEngine,
        IAudioExporter audioExporter,
        IFileDialogService fileDialogService,
        ITrackRepository trackRepository,
        IPlaylistRepository playlistRepository,
        IPlaybackQueueService playbackQueue,
        ILibraryNotifier libraryNotifier,
        INotificationService notificationService,
        IAppSettingsService appSettings,
        ICountInService countInService,
        IWaveformGenerator waveformGenerator)
    {
        _audioEngine = audioEngine ?? throw new ArgumentNullException(nameof(audioEngine));
        _audioExporter = audioExporter ?? throw new ArgumentNullException(nameof(audioExporter));
        _fileDialogService = fileDialogService ?? throw new ArgumentNullException(nameof(fileDialogService));
        _trackRepository = trackRepository ?? throw new ArgumentNullException(nameof(trackRepository));
        _playlistRepository = playlistRepository ?? throw new ArgumentNullException(nameof(playlistRepository));
        _playbackQueue = playbackQueue ?? throw new ArgumentNullException(nameof(playbackQueue));
        _libraryNotifier = libraryNotifier ?? throw new ArgumentNullException(nameof(libraryNotifier));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
        _appSettings = appSettings ?? throw new ArgumentNullException(nameof(appSettings));
        _countInService = countInService ?? throw new ArgumentNullException(nameof(countInService));
        _waveformGenerator = waveformGenerator ?? throw new ArgumentNullException(nameof(waveformGenerator));

        _isAdvancedMode = _appSettings.IsAdvancedMode;
        _isPlaylistPanelVisible = _appSettings.IsPlaylistPanelVisible;
        _volumePercent = Math.Clamp(_appSettings.VolumePercent, 0.0, 100.0);
        _volumeBeforeMute = _volumePercent > 0 ? _volumePercent : 100.0;
        _audioEngine.Volume = (float)(_volumePercent / 100.0);
        InitializeEqFromSettings();
        InitializePracticeCardOrder();

        _positionTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(100)
        };
        _positionTimer.Tick += OnPositionTimerTick;

        _presetSaveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(600)
        };
        _presetSaveTimer.Tick += OnPresetSaveTimerTick;

        _volumeSaveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(350)
        };
        _volumeSaveTimer.Tick += OnVolumeSaveTimerTick;

        _audioEngine.PlaybackStopped += OnAudioEnginePlaybackStopped;
        _audioEngine.LoopIterationCompleted += OnAudioEngineLoopIterationCompleted;

        _ = RestoreLastSessionAsync();
    }

    /// <summary>
    /// Texto formateado del ajuste actual de tono.
    /// </summary>
    public string PitchDisplay => PitchSemitones switch
    {
        > 0 => string.Format(CultureInfo.InvariantCulture, "+{0:0.0} st", PitchSemitones),
        < 0 => string.Format(CultureInfo.InvariantCulture, "{0:0.0} st", PitchSemitones),
        _ => "0.0 st"
    };

    /// <summary>
    /// Texto formateado del porcentaje actual de velocidad.
    /// </summary>
    public string TempoDisplay => string.Format(CultureInfo.InvariantCulture, "{0:0}%", TempoPercent);

    /// <summary>
    /// Texto formateado del porcentaje actual de volumen.
    /// </summary>
    public string VolumeDisplay => string.Format(CultureInfo.InvariantCulture, "{0:0}%", VolumePercent);

    /// <summary>
    /// Texto formateado del balance estéreo actual.
    /// </summary>
    public string PanDisplay => Pan switch
    {
        <= -0.99 => "Solo L",
        >= 0.99 => "Solo R",
        < -0.01 => string.Format(CultureInfo.InvariantCulture, "L {0:0}%", Math.Abs(Pan) * 100.0),
        > 0.01 => string.Format(CultureInfo.InvariantCulture, "R {0:0}%", Pan * 100.0),
        _ => "Centro"
    };

    /// <summary>
    /// Texto formateado del punto A del loop.
    /// </summary>
    public string LoopStartText => LoopStart.HasValue ? FormatTime(LoopStart.Value) : "--:--";

    /// <summary>
    /// Texto formateado del punto B del loop.
    /// </summary>
    public string LoopEndText => LoopEnd.HasValue ? FormatTime(LoopEnd.Value) : "--:--";

    /// <summary>
    /// Posición en segundos del punto A del loop para la barra de forma de onda.
    /// </summary>
    public double? LoopStartSeconds => LoopStart?.TotalSeconds;

    /// <summary>
    /// Posición en segundos del punto B del loop para la barra de forma de onda.
    /// </summary>
    public double? LoopEndSeconds => LoopEnd?.TotalSeconds;

    /// <summary>
    /// Indica si hay un rango A-B válido para activar el loop.
    /// </summary>
    public bool CanToggleLoop =>
        HasTrack && LoopStart.HasValue && LoopEnd.HasValue && LoopEnd.Value > LoopStart.Value;

    /// <summary>
    /// Etiqueta accesible para el botón de reproducir/pausar.
    /// </summary>
    public string PlayPauseText => IsPlaying ? "Pausar" : "Reproducir";

    /// <summary>
    /// Indica si la pista actual tiene miniatura disponible.
    /// </summary>
    public bool HasThumbnail => !string.IsNullOrWhiteSpace(ThumbnailPath);

    /// <summary>
    /// Artista de la pista actual o texto alternativo si no está definido.
    /// </summary>
    public string ArtistDisplay => string.IsNullOrWhiteSpace(TrackArtist)
        ? "Artista desconocido"
        : TrackArtist;

    /// <summary>
    /// Indica si debe mostrarse el mensaje de estado (cuando no hay pista o ocurrió un error).
    /// </summary>
    public bool ShowStatusMessage => HasError || !HasTrack;

    /// <summary>
    /// Indica si la exportación offline está disponible para la pista actual.
    /// </summary>
    public bool CanExport => HasTrack && !IsExporting && !string.IsNullOrWhiteSpace(_currentTrack?.FilePath);

    /// <summary>
    /// Indica si debe mostrarse el panel de estado/progreso de exportación.
    /// </summary>
    public bool ShowExportPanel => IsExporting || !string.IsNullOrWhiteSpace(ExportStatusMessage);

    /// <summary>
    /// Porcentaje formateado de la exportación en curso.
    /// </summary>
    public string ExportProgressText => string.Format(CultureInfo.InvariantCulture, "{0:0.0}%", ExportProgress);

    /// <summary>
    /// Tempo inicial formateado del entrenador de velocidad.
    /// </summary>
    public string SpeedTrainerStartDisplay => string.Format(CultureInfo.InvariantCulture, "{0:0}%", SpeedTrainerStartPercent);

    /// <summary>
    /// Tempo objetivo formateado del entrenador de velocidad.
    /// </summary>
    public string SpeedTrainerTargetDisplay => string.Format(CultureInfo.InvariantCulture, "{0:0}%", SpeedTrainerTargetPercent);

    /// <summary>
    /// Incremento formateado del entrenador de velocidad.
    /// </summary>
    public string SpeedTrainerStepDisplay => string.Format(CultureInfo.InvariantCulture, "+{0:0}%", SpeedTrainerStepPercent);

    /// <summary>
    /// Vueltas por incremento formateadas del entrenador de velocidad.
    /// </summary>
    public string SpeedTrainerLoopsDisplay => SpeedTrainerLoopsPerStep == 1
        ? "1 vuelta"
        : $"{SpeedTrainerLoopsPerStep} vueltas";

    /// <summary>
    /// Indica si hay una cuenta regresiva (Count-in) en curso.
    /// </summary>
    public bool IsCountingIn => CountInCurrentBeat > 0;

    /// <summary>
    /// Pulsos formateados de la cuenta regresiva.
    /// </summary>
    public string CountInBeatsDisplay => CountInBeats == 1 ? "1 pulso" : $"{CountInBeats} pulsos";

    /// <summary>
    /// Tempo formateado de la cuenta regresiva.
    /// </summary>
    public string CountInBpmDisplay => $"{CountInBpm} BPM";

    /// <summary>
    /// Texto visible durante la cuenta regresiva activa.
    /// </summary>
    public string CountInOverlayText => $"Cuenta: {CountInCurrentBeat} / {CountInBeats}";

    /// <summary>
    /// Ganancia formateada de cada una de las 7 bandas del ecualizador.
    /// </summary>
    public string EqBand0Display => FormatDbShort(EqBand0Db);
    public string EqBand1Display => FormatDbShort(EqBand1Db);
    public string EqBand2Display => FormatDbShort(EqBand2Db);
    public string EqBand3Display => FormatDbShort(EqBand3Db);
    public string EqBand4Display => FormatDbShort(EqBand4Db);
    public string EqBand5Display => FormatDbShort(EqBand5Db);
    public string EqBand6Display => FormatDbShort(EqBand6Db);

    /// <summary>
    /// Valores actuales de las 7 bandas del ecualizador para dibujar la curva gráfica.
    /// </summary>
    public IReadOnlyList<double> EqBandGains =>
        [EqBand0Db, EqBand1Db, EqBand2Db, EqBand3Db, EqBand4Db, EqBand5Db, EqBand6Db];

    /// <summary>
    /// Estado legible del entrenador de velocidad progresivo.
    /// </summary>
    public string SpeedTrainerStatusText
    {
        get
        {
            if (!IsLoopEnabled)
            {
                return "Activa el Loop A-B para iniciar el entrenamiento progresivo.";
            }

            if (!IsSpeedTrainerEnabled)
            {
                return "Desactivado.";
            }

            if (TempoPercent >= SpeedTrainerTargetPercent)
            {
                return string.Format(CultureInfo.InvariantCulture, "Meta alcanzada ({0:0}%).", SpeedTrainerTargetPercent);
            }

            return string.Format(
                CultureInfo.InvariantCulture,
                "Vuelta {0}/{1} · {2:0}% → {3:0}%",
                SpeedTrainerCurrentLoop + 1,
                SpeedTrainerLoopsPerStep,
                TempoPercent,
                SpeedTrainerTargetPercent);
        }
    }

    partial void OnPositionSecondsChanged(double value)
    {
        if (IsUserDragging)
        {
            CurrentTimeText = FormatTime(TimeSpan.FromSeconds(Math.Max(0, value)));
        }
    }

    partial void OnPitchSemitonesChanged(double value)
    {
        _audioEngine.PitchSemitones = value;
        if (!_isRestoringPreset && _currentTrack is not null)
        {
            SchedulePresetSave();
        }
    }

    partial void OnTempoPercentChanged(double value)
    {
        _audioEngine.TempoPercent = value;
        OnPropertyChanged(nameof(SpeedTrainerStatusText));
        if (!_isRestoringPreset && _currentTrack is not null)
        {
            SchedulePresetSave();
        }
    }

    partial void OnVolumePercentChanged(double value)
    {
        double clamped = Math.Clamp(value, 0.0, 100.0);
        _audioEngine.Volume = (float)(clamped / 100.0);
        _appSettings.VolumePercent = clamped;
        _volumeSaveTimer.Stop();
        _volumeSaveTimer.Start();
    }

    private void OnVolumeSaveTimerTick(object? sender, EventArgs e)
    {
        _volumeSaveTimer.Stop();
        try
        {
            _appSettings.Save();
        }
        catch
        {
            // Ignorar errores de E/S al persistir volumen.
        }
    }

    partial void OnPanChanged(double value)
    {
        _audioEngine.Pan = (float)Math.Clamp(value, -1.0, 1.0);
        if (!_isRestoringPreset && _currentTrack is not null)
        {
            SchedulePresetSave();
        }
    }

    partial void OnLoopStartChanged(TimeSpan? value)
    {
        _audioEngine.LoopStart = value;
        if (!_isRestoringPreset && _currentTrack is not null)
        {
            SchedulePresetSave();
        }
    }

    partial void OnLoopEndChanged(TimeSpan? value)
    {
        _audioEngine.LoopEnd = value;
        if (!_isRestoringPreset && _currentTrack is not null)
        {
            SchedulePresetSave();
        }
    }

    partial void OnIsLoopEnabledChanged(bool value)
    {
        _audioEngine.IsLoopEnabled = value;
        SpeedTrainerCurrentLoop = 0;
        OnPropertyChanged(nameof(SpeedTrainerStatusText));
        if (value && IsSpeedTrainerEnabled && !_isRestoringPreset)
        {
            TempoPercent = Math.Clamp(SpeedTrainerStartPercent, 50.0, 150.0);
        }
    }

    partial void OnIsAdvancedModeChanged(bool value)
    {
        _appSettings.IsAdvancedMode = value;
        _appSettings.Save();
    }

    partial void OnIsPlaylistPanelVisibleChanged(bool value)
    {
        _appSettings.IsPlaylistPanelVisible = value;
        try
        {
            _appSettings.Save();
        }
        catch
        {
            // Ignorar errores de E/S al persistir visibilidad del panel.
        }
    }

    partial void OnEqBand0DbChanged(double value) => UpdateEqBand(0, value);
    partial void OnEqBand1DbChanged(double value) => UpdateEqBand(1, value);
    partial void OnEqBand2DbChanged(double value) => UpdateEqBand(2, value);
    partial void OnEqBand3DbChanged(double value) => UpdateEqBand(3, value);
    partial void OnEqBand4DbChanged(double value) => UpdateEqBand(4, value);
    partial void OnEqBand5DbChanged(double value) => UpdateEqBand(5, value);
    partial void OnEqBand6DbChanged(double value) => UpdateEqBand(6, value);

    private void InitializeEqFromSettings()
    {
        double[] gains = _appSettings.EqBandGains is { Length: >= 7 }
            ? _appSettings.EqBandGains
            : new double[7];

        _isInitializingEq = true;
        try
        {
            EqBand0Db = Math.Clamp(gains[0], -12.0, 12.0);
            EqBand1Db = Math.Clamp(gains[1], -12.0, 12.0);
            EqBand2Db = Math.Clamp(gains[2], -12.0, 12.0);
            EqBand3Db = Math.Clamp(gains[3], -12.0, 12.0);
            EqBand4Db = Math.Clamp(gains[4], -12.0, 12.0);
            EqBand5Db = Math.Clamp(gains[5], -12.0, 12.0);
            EqBand6Db = Math.Clamp(gains[6], -12.0, 12.0);
            IsVocalRemoverEnabled = _appSettings.IsVocalRemoverEnabled;
        }
        finally
        {
            _isInitializingEq = false;
        }

        for (int i = 0; i < 7; i++)
        {
            _audioEngine.SetEqBandGain(i, (float)Math.Clamp(gains[i], -12.0, 12.0));
        }

        _audioEngine.IsVocalRemoverEnabled = IsVocalRemoverEnabled;
    }

    private void UpdateEqBand(int index, double value)
    {
        double clamped = Math.Clamp(value, -12.0, 12.0);
        _audioEngine.SetEqBandGain(index, (float)clamped);

        if (_isInitializingEq)
        {
            return;
        }

        if (_appSettings.EqBandGains is null || _appSettings.EqBandGains.Length < 7)
        {
            _appSettings.EqBandGains = new double[7];
        }

        _appSettings.EqBandGains[index] = clamped;
        _volumeSaveTimer.Stop();
        _volumeSaveTimer.Start();
    }

    partial void OnIsVocalRemoverEnabledChanged(bool value)
    {
        _audioEngine.IsVocalRemoverEnabled = value;
        if (_isInitializingEq)
        {
            return;
        }

        _appSettings.IsVocalRemoverEnabled = value;
        try
        {
            _appSettings.Save();
        }
        catch
        {
            // Ignorar errores de E/S al persistir vocal remover.
        }
    }

    partial void OnIsSpeedTrainerEnabledChanged(bool value)
    {
        SpeedTrainerCurrentLoop = 0;
        if (value && IsLoopEnabled)
        {
            TempoPercent = Math.Clamp(SpeedTrainerStartPercent, 50.0, 150.0);
        }
    }

    partial void OnSpeedTrainerStartPercentChanged(double value)
    {
        if (SpeedTrainerTargetPercent < value)
        {
            SpeedTrainerTargetPercent = value;
        }

        SpeedTrainerCurrentLoop = 0;
    }

    partial void OnSpeedTrainerTargetPercentChanged(double value)
    {
        if (SpeedTrainerStartPercent > value)
        {
            SpeedTrainerStartPercent = value;
        }
    }

    partial void OnSpeedTrainerLoopsPerStepChanged(int value)
    {
        SpeedTrainerCurrentLoop = 0;
    }

    /// <summary>
    /// Carga un archivo de audio local en el reproductor y restaura su preset guardado.
    /// </summary>
    /// <param name="filePath">Ruta absoluta al archivo de audio.</param>
    /// <param name="autoPlay">Indica si la reproducción debe iniciar automáticamente tras cargar.</param>
    /// <param name="existingTrack">Pista existente en la biblioteca, si ya fue consultada.</param>
    public void LoadFile(string filePath, bool autoPlay = false, Track? existingTrack = null)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        ExportStatusMessage = string.Empty;
        _ = LoadTrackAsync(filePath, autoPlay, existingTrack);
    }

    /// <summary>
    /// Carga una cola de pistas y comienza a reproducir desde el índice especificado.
    /// </summary>
    /// <param name="tracks">Pistas de la cola.</param>
    /// <param name="startIndex">Índice inicial dentro de <paramref name="tracks"/>.</param>
    public void PlayQueue(IReadOnlyList<Track> tracks, int startIndex = 0)
    {
        if (tracks.Count == 0)
        {
            return;
        }

        _playbackQueue.SetQueue(tracks, startIndex);
        Track? current = _playbackQueue.CurrentTrack;
        if (current is not null)
        {
            LoadFile(current.FilePath, autoPlay: true, current);
        }
    }

    /// <summary>
    /// Descarga del reproductor la pista indicada si es la que está actualmente cargada,
    /// liberando el archivo en disco para permitir su eliminación.
    /// </summary>
    /// <param name="trackId">Identificador de la pista.</param>
    public void UnloadIfCurrent(int trackId)
    {
        _playbackQueue.RemoveTrack(trackId);

        if (_currentTrack?.Id != trackId)
        {
            return;
        }

        CancelCountIn();
        CancelWaveformLoad();
        WaveformPeaks = null;
        _presetSaveTimer.Stop();
        _hasPendingPresetSave = false;
        _positionTimer.Stop();
        SpeedTrainerCurrentLoop = 0;
        _audioEngine.Unload();

        _currentTrack = null;
        _currentPreset = null;
        CurrentTrackId = null;
        CurrentFilePath = null;
        _appSettings.LastTrackFilePath = null;
        _appSettings.Save();

        HasTrack = false;
        IsPlaying = false;
        DurationSeconds = 0;
        PositionSeconds = 0;
        CurrentTimeText = "00:00";
        TotalTimeText = "00:00";
        TrackTitle = "Ninguna pista cargada";
        TrackArtist = string.Empty;
        ThumbnailPath = null;
        StatusMessage = "Abre un archivo .mp3, .m4a o .wav para comenzar.";
        HasError = false;

        _isRestoringPreset = true;
        try
        {
            IsLoopEnabled = false;
            LoopStart = null;
            LoopEnd = null;
        }
        finally
        {
            _isRestoringPreset = false;
        }
    }

    private async Task LoadTrackAsync(string filePath, bool autoPlay, Track? existingTrack)
    {
        try
        {
            if (_hasPendingPresetSave)
            {
                await SaveCurrentPresetAsync();
            }

            CancelCountIn();
            _positionTimer.Stop();
            _presetSaveTimer.Stop();
            _hasPendingPresetSave = false;
            _isManualStop = false;
            SpeedTrainerCurrentLoop = 0;

            _audioEngine.Load(filePath);
            _audioEngine.Volume = (float)Math.Clamp(VolumePercent / 100.0, 0.0, 1.0);
            _audioEngine.Pan = (float)Math.Clamp(Pan, -1.0, 1.0);

            Track? track = existingTrack ?? await _trackRepository.GetTrackByFilePathAsync(filePath);
            if (track is null)
            {
                track = await _trackRepository.AddTrackAsync(new Track
                {
                    Title = Path.GetFileNameWithoutExtension(filePath),
                    Artist = string.Empty,
                    FilePath = filePath,
                    DurationSeconds = Math.Max(0, _audioEngine.TotalTime.TotalSeconds),
                    CreatedAt = DateTime.UtcNow
                });
                _libraryNotifier.NotifyChanged();
            }
            else if (track.DurationSeconds <= 0 && _audioEngine.TotalTime.TotalSeconds > 0)
            {
                track.DurationSeconds = _audioEngine.TotalTime.TotalSeconds;
                await _trackRepository.UpdateTrackAsync(track);
                _libraryNotifier.NotifyChanged();
            }

            _currentTrack = track;
            CurrentTrackId = track.Id;
            CurrentFilePath = track.FilePath;
            _appSettings.LastTrackFilePath = track.FilePath;
            _appSettings.Save();
            TrackPreset? preset = await _trackRepository.GetLatestPresetByTrackIdAsync(track.Id);
            _currentPreset = preset;

            TrackTitle = string.IsNullOrWhiteSpace(track.Title)
                ? Path.GetFileNameWithoutExtension(filePath)
                : track.Title;
            TrackArtist = track.Artist;
            ThumbnailPath = track.ThumbnailPath;
            StatusMessage = filePath;
            HasError = false;
            HasTrack = true;
            IsPlaying = false;

            DurationSeconds = Math.Max(0, _audioEngine.TotalTime.TotalSeconds);
            TotalTimeText = FormatTime(_audioEngine.TotalTime);
            PositionSeconds = 0;
            CurrentTimeText = "00:00";

            RestorePresetState(preset);
            _ = LoadWaveformAsync(filePath);

            if (autoPlay)
            {
                _audioEngine.Play();
                _positionTimer.Start();
                IsPlaying = true;
            }
        }
        catch (Exception ex)
        {
            _positionTimer.Stop();
            _presetSaveTimer.Stop();
            _hasPendingPresetSave = false;
            _isManualStop = false;
            _currentTrack = null;
            _currentPreset = null;
            CurrentTrackId = null;
            CurrentFilePath = null;
            CancelWaveformLoad();
            WaveformPeaks = null;
            HasTrack = false;
            IsPlaying = false;
            TrackArtist = string.Empty;
            ThumbnailPath = null;
            HasError = true;
            StatusMessage = $"Error al cargar el archivo: {ex.Message}";
        }
    }

    private void RestorePresetState(TrackPreset? preset)
    {
        _isRestoringPreset = true;
        try
        {
            if (preset is null)
            {
                PitchSemitones = 0.0;
                TempoPercent = 100.0;
                Pan = 0.0;
                IsLoopEnabled = false;
                LoopStart = null;
                LoopEnd = null;
                return;
            }

            PitchSemitones = Math.Clamp(preset.PitchSemitones, -12.0, 12.0);
            TempoPercent = Math.Clamp(preset.TempoPercent, 50.0, 150.0);
            Pan = Math.Clamp(preset.Pan, -1.0f, 1.0f);

            TimeSpan? start = preset.LoopStartSeconds.HasValue
                ? TimeSpan.FromSeconds(Math.Max(0, preset.LoopStartSeconds.Value))
                : null;
            TimeSpan? end = preset.LoopEndSeconds.HasValue
                ? TimeSpan.FromSeconds(Math.Max(0, preset.LoopEndSeconds.Value))
                : null;

            LoopStart = start;
            LoopEnd = end;
            IsLoopEnabled = false;
        }
        finally
        {
            _isRestoringPreset = false;
        }
    }

    private void SchedulePresetSave()
    {
        _hasPendingPresetSave = true;
        _presetSaveTimer.Stop();
        _presetSaveTimer.Start();
    }

    private async void OnPresetSaveTimerTick(object? sender, EventArgs e)
    {
        _presetSaveTimer.Stop();
        await SaveCurrentPresetAsync();
    }

    private async Task SaveCurrentPresetAsync()
    {
        if (_currentTrack is null || !_hasPendingPresetSave)
        {
            return;
        }

        _hasPendingPresetSave = false;

        try
        {
            if (_currentPreset is null)
            {
                var created = new TrackPreset
                {
                    TrackId = _currentTrack.Id,
                    Name = "Último ajuste",
                    PitchSemitones = PitchSemitones,
                    TempoPercent = TempoPercent,
                    Pan = (float)Math.Clamp(Pan, -1.0, 1.0),
                    LoopStartSeconds = LoopStart?.TotalSeconds,
                    LoopEndSeconds = LoopEnd?.TotalSeconds,
                    UpdatedAt = DateTime.UtcNow
                };

                _currentPreset = await _trackRepository.AddPresetAsync(created);
            }
            else
            {
                _currentPreset.PitchSemitones = PitchSemitones;
                _currentPreset.TempoPercent = TempoPercent;
                _currentPreset.Pan = (float)Math.Clamp(Pan, -1.0, 1.0);
                _currentPreset.LoopStartSeconds = LoopStart?.TotalSeconds;
                _currentPreset.LoopEndSeconds = LoopEnd?.TotalSeconds;
                _currentPreset.UpdatedAt = DateTime.UtcNow;

                await _trackRepository.UpdatePresetAsync(_currentPreset);
            }

            if (!_disposed)
            {
                _notificationService.ShowInfo("Preset guardado", $"{PitchDisplay} · {TempoDisplay}", durationSeconds: 2);
            }
        }
        catch
        {
            // No interrumpir la reproducción si falla el guardado en segundo plano.
        }
    }

    [RelayCommand]
    private void OpenFile()
    {
        string? filePath = _fileDialogService.OpenAudioFile();
        if (!string.IsNullOrWhiteSpace(filePath))
        {
            LoadFile(filePath);
        }
    }

    [RelayCommand(CanExecute = nameof(HasTrack))]
    private void TogglePlayPause()
    {
        if (IsCountingIn)
        {
            CancelCountIn();
            return;
        }

        if (IsPlaying)
        {
            _audioEngine.Pause();
            _positionTimer.Stop();
            IsPlaying = false;
            return;
        }

        if (IsCountInEnabled)
        {
            _ = RunCountInAndPlayAsync(seekToLoopStart: false);
            return;
        }

        _isManualStop = false;
        _audioEngine.Play();
        _positionTimer.Start();
        IsPlaying = true;
    }

    [RelayCommand(CanExecute = nameof(HasTrack))]
    private void Stop()
    {
        CancelCountIn();
        _isManualStop = true;
        _positionTimer.Stop();
        SpeedTrainerCurrentLoop = 0;
        _audioEngine.Stop();
        IsPlaying = false;
        PositionSeconds = 0;
        CurrentTimeText = "00:00";
    }

    [RelayCommand]
    private void ResetPitch()
    {
        PitchSemitones = 0.0;
    }

    [RelayCommand]
    private void ResetTempo()
    {
        TempoPercent = 100.0;
    }

    [RelayCommand]
    private void DecrementPitch()
    {
        AdjustPitch(-0.5);
    }

    [RelayCommand]
    private void IncrementPitch()
    {
        AdjustPitch(0.5);
    }

    [RelayCommand]
    private void DecrementTempo()
    {
        AdjustTempo(-5.0);
    }

    [RelayCommand]
    private void IncrementTempo()
    {
        AdjustTempo(5.0);
    }

    [RelayCommand]
    private void DecrementSpeedTrainerStart() =>
        SpeedTrainerStartPercent = Math.Clamp(SpeedTrainerStartPercent - 5.0, 50.0, 150.0);

    [RelayCommand]
    private void IncrementSpeedTrainerStart() =>
        SpeedTrainerStartPercent = Math.Clamp(SpeedTrainerStartPercent + 5.0, 50.0, 150.0);

    [RelayCommand]
    private void DecrementSpeedTrainerTarget() =>
        SpeedTrainerTargetPercent = Math.Clamp(SpeedTrainerTargetPercent - 5.0, 50.0, 150.0);

    [RelayCommand]
    private void IncrementSpeedTrainerTarget() =>
        SpeedTrainerTargetPercent = Math.Clamp(SpeedTrainerTargetPercent + 5.0, 50.0, 150.0);

    [RelayCommand]
    private void DecrementSpeedTrainerStep() =>
        SpeedTrainerStepPercent = Math.Clamp(SpeedTrainerStepPercent - 1.0, 1.0, 25.0);

    [RelayCommand]
    private void IncrementSpeedTrainerStep() =>
        SpeedTrainerStepPercent = Math.Clamp(SpeedTrainerStepPercent + 1.0, 1.0, 25.0);

    [RelayCommand]
    private void DecrementSpeedTrainerLoops() =>
        SpeedTrainerLoopsPerStep = Math.Clamp(SpeedTrainerLoopsPerStep - 1, 1, 16);

    [RelayCommand]
    private void IncrementSpeedTrainerLoops() =>
        SpeedTrainerLoopsPerStep = Math.Clamp(SpeedTrainerLoopsPerStep + 1, 1, 16);

    [RelayCommand]
    private void ResetSpeedTrainer()
    {
        SpeedTrainerCurrentLoop = 0;
        if (IsLoopEnabled)
        {
            TempoPercent = Math.Clamp(SpeedTrainerStartPercent, 50.0, 150.0);
        }
    }

    [RelayCommand]
    private void DecrementCountInBeats() =>
        CountInBeats = Math.Clamp(CountInBeats - 1, 1, 8);

    [RelayCommand]
    private void IncrementCountInBeats() =>
        CountInBeats = Math.Clamp(CountInBeats + 1, 1, 8);

    [RelayCommand]
    private void DecrementCountInBpm() =>
        CountInBpm = Math.Clamp(CountInBpm - 5, 40, 240);

    [RelayCommand]
    private void IncrementCountInBpm() =>
        CountInBpm = Math.Clamp(CountInBpm + 5, 40, 240);

    [RelayCommand]
    private void ResetEq()
    {
        SetEqPreset(0, 0, 0, 0, 0, 0, 0);
        IsVocalRemoverEnabled = false;
    }

    [RelayCommand]
    private void ApplyEqBassBoost() => SetEqPreset(7, 5.5, 2, -1, -2, -3, -3);

    [RelayCommand]
    private void ApplyEqGuitarFocus() => SetEqPreset(-4, -2, 3, 5.5, 6, 3, 0);

    [RelayCommand]
    private void ApplyEqVocalFocus()
    {
        SetEqPreset(-5, -3, 1.5, 5, 5.5, 3, 1);
        IsVocalRemoverEnabled = false;
    }

    [RelayCommand]
    private void ApplyEqRockMetal() => SetEqPreset(5, 3.5, -1.5, -2.5, 2, 4.5, 5);

    private void SetEqPreset(double b0, double b1, double b2, double b3, double b4, double b5, double b6)
    {
        EqBand0Db = b0;
        EqBand1Db = b1;
        EqBand2Db = b2;
        EqBand3Db = b3;
        EqBand4Db = b4;
        EqBand5Db = b5;
        EqBand6Db = b6;
    }

    [RelayCommand]
    private void MovePracticeCardUp(string? cardKey) => MovePracticeCard(cardKey, -1);

    [RelayCommand]
    private void MovePracticeCardDown(string? cardKey) => MovePracticeCard(cardKey, 1);

    [RelayCommand]
    private void TogglePlaylistPanel() => IsPlaylistPanelVisible = !IsPlaylistPanelVisible;

    private void InitializePracticeCardOrder()
    {
        var order = new List<string>(DefaultPracticeCardOrder.Length);
        if (_appSettings.PracticeCardOrder is { Count: > 0 })
        {
            foreach (string key in _appSettings.PracticeCardOrder)
            {
                if (DefaultPracticeCardOrder.Contains(key, StringComparer.OrdinalIgnoreCase)
                    && !order.Contains(key, StringComparer.OrdinalIgnoreCase))
                {
                    order.Add(DefaultPracticeCardOrder.First(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase)));
                }
            }
        }

        foreach (string key in DefaultPracticeCardOrder)
        {
            if (!order.Contains(key, StringComparer.OrdinalIgnoreCase))
            {
                order.Add(key);
            }
        }

        _practiceCardOrder = order;
        ApplyPracticeCardRows();
    }

    private void MovePracticeCard(string? cardKey, int delta)
    {
        if (string.IsNullOrWhiteSpace(cardKey))
        {
            return;
        }

        int oldIndex = _practiceCardOrder.FindIndex(k => string.Equals(k, cardKey, StringComparison.OrdinalIgnoreCase));
        int newIndex = oldIndex + delta;
        if (oldIndex < 0 || newIndex < 0 || newIndex >= _practiceCardOrder.Count)
        {
            return;
        }

        (_practiceCardOrder[oldIndex], _practiceCardOrder[newIndex]) = (_practiceCardOrder[newIndex], _practiceCardOrder[oldIndex]);
        ApplyPracticeCardRows();

        try
        {
            _appSettings.PracticeCardOrder = [.. _practiceCardOrder];
            _appSettings.Save();
        }
        catch
        {
            // Ignorar errores de E/S al persistir el orden.
        }
    }

    private void ApplyPracticeCardRows()
    {
        LoopCardRow = _practiceCardOrder.IndexOf("Loop");
        SpeedTrainerCardRow = _practiceCardOrder.IndexOf("SpeedTrainer");
        CountInCardRow = _practiceCardOrder.IndexOf("CountIn");
        EqualizerCardRow = _practiceCardOrder.IndexOf("Equalizer");
    }

    private void CancelWaveformLoad()
    {
        _waveformCts?.Cancel();
        _waveformCts?.Dispose();
        _waveformCts = null;
    }

    private async Task LoadWaveformAsync(string filePath)
    {
        CancelWaveformLoad();
        _waveformCts = new CancellationTokenSource();
        CancellationToken ct = _waveformCts.Token;
        WaveformPeaks = null;

        try
        {
            float[] peaks = await _waveformGenerator.GeneratePeaksAsync(filePath, 240, ct);
            if (!ct.IsCancellationRequested
                && !_disposed
                && string.Equals(CurrentFilePath, filePath, StringComparison.OrdinalIgnoreCase))
            {
                WaveformPeaks = peaks;
            }
        }
        catch (OperationCanceledException)
        {
            // Se canceló al cambiar de pista.
        }
        catch
        {
            // La forma de onda es decorativa; no interrumpir la reproducción si falla.
        }
    }

    private void CancelCountIn()
    {
        _countInCts?.Cancel();
        _countInCts?.Dispose();
        _countInCts = null;
        CountInCurrentBeat = 0;
    }

    private async Task RunCountInAndPlayAsync(bool seekToLoopStart)
    {
        CancelCountIn();
        _countInCts = new CancellationTokenSource();
        CancellationToken ct = _countInCts.Token;

        int beats = Math.Clamp(CountInBeats, 1, 8);
        int bpm = Math.Clamp(CountInBpm, 40, 240);
        int intervalMs = Math.Max(200, (int)Math.Round(60000.0 / bpm));

        try
        {
            for (int beat = 1; beat <= beats; beat++)
            {
                ct.ThrowIfCancellationRequested();
                CountInCurrentBeat = beat;
                _countInService.PlayClick(beat == 1, (float)Math.Clamp(VolumePercent / 100.0, 0.15, 1.0));
                await Task.Delay(intervalMs, ct);
            }

            if (_disposed || !HasTrack)
            {
                return;
            }

            CountInCurrentBeat = 0;
            if (seekToLoopStart && LoopStart.HasValue)
            {
                TimeSpan target = LoopStart.Value;
                _audioEngine.Seek(target);
                PositionSeconds = Math.Clamp(target.TotalSeconds, 0, DurationSeconds);
                CurrentTimeText = FormatTime(target);
            }

            _isManualStop = false;
            _audioEngine.Play();
            _positionTimer.Start();
            IsPlaying = true;
        }
        catch (OperationCanceledException)
        {
            CountInCurrentBeat = 0;
        }
    }

    [RelayCommand]
    private void PanLeft()
    {
        Pan = -1.0;
    }

    [RelayCommand]
    private void ResetPan()
    {
        Pan = 0.0;
    }

    [RelayCommand]
    private void PanRight()
    {
        Pan = 1.0;
    }

    [RelayCommand(CanExecute = nameof(HasTrack))]
    private void OpenFileLocation()
    {
        if (_currentTrack is not null)
        {
            _fileDialogService.RevealInExplorer(_currentTrack.FilePath);
        }
    }

    [RelayCommand(CanExecute = nameof(HasTrack))]
    private async Task PreviousTrackAsync()
    {
        await NavigateTrackAsync(-1);
    }

    [RelayCommand(CanExecute = nameof(HasTrack))]
    private async Task NextTrackAsync()
    {
        await NavigateTrackAsync(1);
    }

    private async Task NavigateTrackAsync(int offset)
    {
        if (_playbackQueue.Items.Count > 0)
        {
            Track? queuedTrack = offset >= 0 ? _playbackQueue.MoveNext() : _playbackQueue.MovePrevious();
            if (queuedTrack is not null && File.Exists(queuedTrack.FilePath))
            {
                await LoadTrackAsync(queuedTrack.FilePath, autoPlay: true, queuedTrack);
            }

            return;
        }

        if (_currentTrack is null)
        {
            return;
        }

        IReadOnlyList<Track> tracks = await _trackRepository.GetAllTracksAsync();
        if (tracks.Count <= 1)
        {
            return;
        }

        int currentIndex = -1;
        for (int i = 0; i < tracks.Count; i++)
        {
            if (tracks[i].Id == _currentTrack.Id)
            {
                currentIndex = i;
                break;
            }
        }

        if (currentIndex < 0)
        {
            return;
        }

        int nextIndex = (currentIndex + offset + tracks.Count) % tracks.Count;
        Track targetTrack = tracks[nextIndex];
        if (!File.Exists(targetTrack.FilePath))
        {
            return;
        }

        await LoadTrackAsync(targetTrack.FilePath, IsPlaying, targetTrack);
    }

    [RelayCommand(CanExecute = nameof(HasTrack))]
    private void SetLoopA()
    {
        TimeSpan current = _audioEngine.CurrentTime;
        LoopStart = current;

        if (LoopEnd.HasValue && LoopEnd.Value <= current)
        {
            LoopEnd = null;
            IsLoopEnabled = false;
        }
    }

    [RelayCommand(CanExecute = nameof(HasTrack))]
    private void SetLoopB()
    {
        if (!LoopStart.HasValue)
        {
            LoopStart = TimeSpan.Zero;
        }

        TimeSpan current = _audioEngine.CurrentTime;
        if (current <= LoopStart.Value)
        {
            StatusMessage = "El punto B del loop debe ser posterior al punto A.";
            LoopEnd = null;
            IsLoopEnabled = false;
            return;
        }

        HasError = false;
        LoopEnd = current;
        IsLoopEnabled = true;
    }

    [RelayCommand(CanExecute = nameof(HasTrack))]
    private void ClearLoop()
    {
        IsLoopEnabled = false;
        LoopStart = null;
        LoopEnd = null;
    }

    [RelayCommand(CanExecute = nameof(CanToggleLoop))]
    private void RestartLoop()
    {
        if (!HasTrack || !LoopStart.HasValue)
        {
            return;
        }

        SpeedTrainerCurrentLoop = 0;
        if (IsSpeedTrainerEnabled)
        {
            TempoPercent = Math.Clamp(SpeedTrainerStartPercent, 50.0, 150.0);
        }

        TimeSpan target = LoopStart.Value;
        _audioEngine.Seek(target);
        PositionSeconds = Math.Clamp(target.TotalSeconds, 0, DurationSeconds);
        CurrentTimeText = FormatTime(target);
    }

    [RelayCommand]
    private void BeginSeek()
    {
        if (!HasTrack || IsUserDragging)
        {
            return;
        }

        CancelCountIn();
        IsUserDragging = true;
        _positionTimer.Stop();
        CurrentTimeText = FormatTime(TimeSpan.FromSeconds(Math.Clamp(PositionSeconds, 0, DurationSeconds)));
    }

    [RelayCommand]
    private void EndSeek(double? targetSeconds = null)
    {
        if (!IsUserDragging)
        {
            return;
        }

        IsUserDragging = false;

        if (!HasTrack)
        {
            return;
        }

        double seconds = Math.Clamp(targetSeconds ?? PositionSeconds, 0, DurationSeconds);
        var target = TimeSpan.FromSeconds(seconds);
        _audioEngine.Seek(target);
        PositionSeconds = seconds;
        CurrentTimeText = FormatTime(target);

        if (IsPlaying)
        {
            _positionTimer.Start();
        }
    }

    /// <summary>
    /// Desplaza la reproducción actual de forma relativa.
    /// </summary>
    /// <param name="delta">Desplazamiento positivo o negativo.</param>
    public void SeekRelative(TimeSpan delta)
    {
        if (!HasTrack)
        {
            return;
        }

        double targetSeconds = Math.Clamp(_audioEngine.CurrentTime.TotalSeconds + delta.TotalSeconds, 0, DurationSeconds);
        var target = TimeSpan.FromSeconds(targetSeconds);
        _audioEngine.Seek(target);
        PositionSeconds = targetSeconds;
        CurrentTimeText = FormatTime(target);
    }

    /// <summary>
    /// Desplaza la reproducción actual al porcentaje indicado (0.0 a 1.0).
    /// </summary>
    /// <param name="ratio">Proporción de la duración total entre 0.0 y 1.0.</param>
    public void SeekToPercent(double ratio)
    {
        if (!HasTrack || DurationSeconds <= 0)
        {
            return;
        }

        double clampedRatio = Math.Clamp(ratio, 0.0, 1.0);
        double targetSeconds = Math.Clamp(DurationSeconds * clampedRatio, 0, DurationSeconds);
        var target = TimeSpan.FromSeconds(targetSeconds);
        _audioEngine.Seek(target);
        PositionSeconds = targetSeconds;
        CurrentTimeText = FormatTime(target);
    }

    /// <summary>
    /// Ajusta el volumen actual de forma relativa en porcentaje.
    /// </summary>
    /// <param name="deltaPercent">Cambio porcentual de volumen.</param>
    public void AdjustVolume(double deltaPercent)
    {
        VolumePercent = Math.Clamp(VolumePercent + deltaPercent, 0.0, 100.0);
    }

    /// <summary>
    /// Alterna entre silenciar y restaurar el volumen previo.
    /// </summary>
    public void ToggleMute()
    {
        if (VolumePercent > 0)
        {
            _volumeBeforeMute = VolumePercent;
            VolumePercent = 0;
            return;
        }

        VolumePercent = _volumeBeforeMute > 0 ? _volumeBeforeMute : 100.0;
    }

    /// <summary>
    /// Ajusta el tono actual de forma relativa en semitonos.
    /// </summary>
    /// <param name="deltaSemitones">Cambio en semitonos.</param>
    public void AdjustPitch(double deltaSemitones)
    {
        PitchSemitones = Math.Clamp(PitchSemitones + deltaSemitones, -12.0, 12.0);
    }

    /// <summary>
    /// Ajusta la velocidad actual de forma relativa en porcentaje.
    /// </summary>
    /// <param name="deltaPercent">Cambio porcentual de velocidad.</param>
    public void AdjustTempo(double deltaPercent)
    {
        TempoPercent = Math.Clamp(TempoPercent + deltaPercent, 50.0, 150.0);
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportAudioAsync()
    {
        if (_currentTrack is null || string.IsNullOrWhiteSpace(_currentTrack.FilePath))
        {
            return;
        }

        string suggestedName = BuildSuggestedExportFileName();
        string? initialDirectory = Path.GetDirectoryName(_currentTrack.FilePath);
        string? outputPath = _fileDialogService.SaveAudioFile(suggestedName, initialDirectory);
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            return;
        }

        _exportCts?.Cancel();
        _exportCts?.Dispose();
        _exportCts = new CancellationTokenSource();
        CancellationToken ct = _exportCts.Token;

        IsExporting = true;
        ExportProgress = 0;
        ExportStatusMessage = "Exportando audio procesado...";

        var progress = new Progress<double>(percent =>
        {
            ExportProgress = percent;
            ExportStatusMessage = percent >= 80.0 && outputPath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)
                ? "Codificando a MP3 con ffmpeg..."
                : $"Exportando audio... {percent:0.0}%";
        });

        try
        {
            await _audioExporter.ExportAsync(
                _currentTrack.FilePath,
                outputPath,
                PitchSemitones,
                TempoPercent,
                (float)Math.Clamp(Pan, -1.0, 1.0),
                progress,
                ct);

            ExportProgress = 100.0;
            ExportStatusMessage = $"Exportado correctamente en: {outputPath}";
            _notificationService.ShowSuccess("Exportación completada", Path.GetFileName(outputPath));
        }
        catch (OperationCanceledException)
        {
            ExportProgress = 0;
            ExportStatusMessage = "Exportación cancelada.";
        }
        catch (Exception ex)
        {
            ExportStatusMessage = $"Error al exportar: {ex.Message}";
            _notificationService.ShowError("Error al exportar", ex.Message);
        }
        finally
        {
            IsExporting = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsExporting))]
    private void CancelExport()
    {
        _exportCts?.Cancel();
    }

    internal string BuildSuggestedExportFileName()
    {
        string baseTitle = string.IsNullOrWhiteSpace(TrackTitle) ? "pista" : TrackTitle;
        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            baseTitle = baseTitle.Replace(invalid, '_');
        }

        string pitchPart = PitchSemitones switch
        {
            > 0 => string.Format(CultureInfo.InvariantCulture, "+{0:0.#}st", PitchSemitones),
            < 0 => string.Format(CultureInfo.InvariantCulture, "{0:0.#}st", PitchSemitones),
            _ => "0st"
        };

        string tempoPart = string.Format(CultureInfo.InvariantCulture, "{0:0}%", TempoPercent);
        string panPart = Math.Abs(Pan) >= 0.01 ? $" {PanDisplay}" : string.Empty;
        return $"{baseTitle.Trim()} ({pitchPart} {tempoPart}{panPart}).mp3";
    }

    private void OnPositionTimerTick(object? sender, EventArgs e)
    {
        if (IsUserDragging || !HasTrack)
        {
            return;
        }

        TimeSpan current = _audioEngine.CurrentTime;
        PositionSeconds = Math.Clamp(current.TotalSeconds, 0, DurationSeconds);
        CurrentTimeText = FormatTime(current);
    }

    private async Task RestoreLastSessionAsync()
    {
        try
        {
            if (HasTrack || _disposed)
            {
                return;
            }

            int? lastPlaylistId = _appSettings.LastPlaylistId;
            string? lastTrackPath = _appSettings.LastTrackFilePath;

            if (lastPlaylistId.HasValue)
            {
                Playlist? playlist = await _playlistRepository.GetByIdWithTracksAsync(lastPlaylistId.Value);
                if (playlist is not null)
                {
                    List<Track> validTracks = playlist.Tracks
                        .Where(pt => pt.Track is not null && File.Exists(pt.Track.FilePath))
                        .OrderBy(pt => pt.OrderIndex)
                        .Select(pt => pt.Track!)
                        .ToList();

                    if (validTracks.Count > 0 && !HasTrack && !_disposed)
                    {
                        int matchIndex = !string.IsNullOrWhiteSpace(lastTrackPath)
                            ? validTracks.FindIndex(t =>
                                string.Equals(t.FilePath, lastTrackPath, StringComparison.OrdinalIgnoreCase))
                            : -1;

                        if (matchIndex >= 0)
                        {
                            _playbackQueue.SetQueue(validTracks, matchIndex);
                            await LoadTrackAsync(validTracks[matchIndex].FilePath, autoPlay: false, validTracks[matchIndex]);
                            return;
                        }

                        _playbackQueue.SetQueue(validTracks, 0);
                        if (!string.IsNullOrWhiteSpace(lastTrackPath) && File.Exists(lastTrackPath))
                        {
                            await LoadTrackAsync(lastTrackPath, autoPlay: false, existingTrack: null);
                            return;
                        }

                        await LoadTrackAsync(validTracks[0].FilePath, autoPlay: false, validTracks[0]);
                        return;
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(lastTrackPath) && File.Exists(lastTrackPath) && !HasTrack && !_disposed)
            {
                await LoadTrackAsync(lastTrackPath, autoPlay: false, existingTrack: null);
            }
        }
        catch
        {
            // No bloquear el inicio si la última pista o playlist ya no están disponibles.
        }
    }

    private void OnAudioEngineLoopIterationCompleted(object? sender, EventArgs e)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            HandleLoopIterationCompletedOnUi();
            return;
        }

        _ = dispatcher.BeginInvoke(HandleLoopIterationCompletedOnUi);
    }

    private void HandleLoopIterationCompletedOnUi()
    {
        if (_disposed || !IsLoopEnabled || !HasTrack)
        {
            return;
        }

        if (IsSpeedTrainerEnabled && TempoPercent < SpeedTrainerTargetPercent)
        {
            int nextLoop = SpeedTrainerCurrentLoop + 1;
            if (nextLoop >= SpeedTrainerLoopsPerStep)
            {
                SpeedTrainerCurrentLoop = 0;
                TempoPercent = Math.Clamp(
                    Math.Min(SpeedTrainerTargetPercent, TempoPercent + SpeedTrainerStepPercent),
                    50.0,
                    150.0);
            }
            else
            {
                SpeedTrainerCurrentLoop = nextLoop;
            }
        }

        if (IsCountInEnabled && CountInOnLoopRepeat && LoopStart.HasValue && !IsCountingIn)
        {
            _audioEngine.Pause();
            _positionTimer.Stop();
            IsPlaying = false;
            _ = RunCountInAndPlayAsync(seekToLoopStart: true);
        }
    }

    private void OnAudioEnginePlaybackStopped(object? sender, EventArgs e)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            HandlePlaybackStoppedOnUi();
            return;
        }

        _ = dispatcher.BeginInvoke(HandlePlaybackStoppedOnUi);
    }

    private void HandlePlaybackStoppedOnUi()
    {
        if (_disposed)
        {
            return;
        }

        _positionTimer.Stop();
        IsPlaying = false;

        TimeSpan current = _audioEngine.CurrentTime;
        PositionSeconds = Math.Clamp(current.TotalSeconds, 0, DurationSeconds);
        CurrentTimeText = FormatTime(current);

        bool shouldAutoAdvance = !_isManualStop && HasTrack && !IsLoopEnabled && _playbackQueue.HasNext;
        _isManualStop = false;

        if (shouldAutoAdvance)
        {
            Track? next = _playbackQueue.MoveNext();
            if (next is not null && File.Exists(next.FilePath))
            {
                LoadFile(next.FilePath, autoPlay: true, next);
            }
        }
    }

    private static string FormatDbShort(double db) => db switch
    {
        > 0.05 => string.Format(CultureInfo.InvariantCulture, "+{0:0.#}", db),
        < -0.05 => string.Format(CultureInfo.InvariantCulture, "{0:0.#}", db),
        _ => "0"
    };

    private static string FormatTime(TimeSpan time)
    {
        return time.TotalHours >= 1
            ? time.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
            : time.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CancelCountIn();
        CancelWaveformLoad();
        _volumeSaveTimer.Stop();
        _volumeSaveTimer.Tick -= OnVolumeSaveTimerTick;
        try
        {
            _appSettings.IsAdvancedMode = IsAdvancedMode;
            _appSettings.IsPlaylistPanelVisible = IsPlaylistPanelVisible;
            _appSettings.LastTrackFilePath = CurrentFilePath;
            _appSettings.VolumePercent = Math.Clamp(VolumePercent, 0.0, 100.0);
            _appSettings.EqBandGains =
            [
                Math.Clamp(EqBand0Db, -12.0, 12.0),
                Math.Clamp(EqBand1Db, -12.0, 12.0),
                Math.Clamp(EqBand2Db, -12.0, 12.0),
                Math.Clamp(EqBand3Db, -12.0, 12.0),
                Math.Clamp(EqBand4Db, -12.0, 12.0),
                Math.Clamp(EqBand5Db, -12.0, 12.0),
                Math.Clamp(EqBand6Db, -12.0, 12.0)
            ];
            _appSettings.IsVocalRemoverEnabled = IsVocalRemoverEnabled;
            _appSettings.Save();
        }
        catch
        {
            // Ignorar errores de E/S al cerrar.
        }

        _exportCts?.Cancel();
        _exportCts?.Dispose();
        _presetSaveTimer.Stop();
        _presetSaveTimer.Tick -= OnPresetSaveTimerTick;
        _positionTimer.Stop();
        _positionTimer.Tick -= OnPositionTimerTick;
        _audioEngine.PlaybackStopped -= OnAudioEnginePlaybackStopped;
        _audioEngine.LoopIterationCompleted -= OnAudioEngineLoopIterationCompleted;

        if (_hasPendingPresetSave)
        {
            try
            {
                SaveCurrentPresetAsync().GetAwaiter().GetResult();
            }
            catch
            {
                // Ignorar errores al cerrar la aplicación.
            }
        }
    }
}
