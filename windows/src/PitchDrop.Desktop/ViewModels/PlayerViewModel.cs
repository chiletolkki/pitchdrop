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
    private readonly IAudioEngine _audioEngine;
    private readonly IAudioExporter _audioExporter;
    private readonly IFileDialogService _fileDialogService;
    private readonly ITrackRepository _trackRepository;
    private readonly IPlaybackQueueService _playbackQueue;
    private readonly ILibraryNotifier _libraryNotifier;
    private readonly INotificationService _notificationService;
    private readonly DispatcherTimer _positionTimer;
    private readonly DispatcherTimer _presetSaveTimer;

    private CancellationTokenSource? _exportCts;
    private Track? _currentTrack;
    private TrackPreset? _currentPreset;
    private bool _isRestoringPreset;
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
    [NotifyPropertyChangedFor(nameof(LoopStartText), nameof(CanToggleLoop))]
    private TimeSpan? _loopStart;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LoopEndText), nameof(CanToggleLoop))]
    private TimeSpan? _loopEnd;

    [ObservableProperty]
    private bool _isLoopEnabled;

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
        IPlaybackQueueService playbackQueue,
        ILibraryNotifier libraryNotifier,
        INotificationService notificationService)
    {
        _audioEngine = audioEngine ?? throw new ArgumentNullException(nameof(audioEngine));
        _audioExporter = audioExporter ?? throw new ArgumentNullException(nameof(audioExporter));
        _fileDialogService = fileDialogService ?? throw new ArgumentNullException(nameof(fileDialogService));
        _trackRepository = trackRepository ?? throw new ArgumentNullException(nameof(trackRepository));
        _playbackQueue = playbackQueue ?? throw new ArgumentNullException(nameof(playbackQueue));
        _libraryNotifier = libraryNotifier ?? throw new ArgumentNullException(nameof(libraryNotifier));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));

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

        _audioEngine.PlaybackStopped += OnAudioEnginePlaybackStopped;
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
        if (!_isRestoringPreset && _currentTrack is not null)
        {
            SchedulePresetSave();
        }
    }

    partial void OnVolumePercentChanged(double value)
    {
        _audioEngine.Volume = (float)Math.Clamp(value / 100.0, 0.0, 1.0);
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

        _presetSaveTimer.Stop();
        _hasPendingPresetSave = false;
        _positionTimer.Stop();
        _audioEngine.Unload();

        _currentTrack = null;
        _currentPreset = null;
        CurrentTrackId = null;
        CurrentFilePath = null;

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

            _positionTimer.Stop();
            _presetSaveTimer.Stop();
            _hasPendingPresetSave = false;
            _isManualStop = false;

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
            IsLoopEnabled = start.HasValue && end.HasValue && end.Value > start.Value;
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
        if (IsPlaying)
        {
            _audioEngine.Pause();
            _positionTimer.Stop();
            IsPlaying = false;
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
        _isManualStop = true;
        _positionTimer.Stop();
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

    [RelayCommand]
    private void BeginSeek()
    {
        if (!HasTrack || IsUserDragging)
        {
            return;
        }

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
        _exportCts?.Cancel();
        _exportCts?.Dispose();
        _presetSaveTimer.Stop();
        _presetSaveTimer.Tick -= OnPresetSaveTimerTick;
        _positionTimer.Stop();
        _positionTimer.Tick -= OnPositionTimerTick;
        _audioEngine.PlaybackStopped -= OnAudioEnginePlaybackStopped;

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
