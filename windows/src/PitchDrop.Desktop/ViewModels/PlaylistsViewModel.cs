using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PitchDrop.Core.Interfaces;
using PitchDrop.Core.Models;
using PitchDrop.Desktop.Services;

namespace PitchDrop.Desktop.ViewModels;

/// <summary>
/// Elemento observable que representa una playlist en la lista lateral.
/// </summary>
public partial class PlaylistListItem : ObservableObject
{
    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private int _trackCount;

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="PlaylistListItem"/>.
    /// </summary>
    public PlaylistListItem(Playlist playlist)
    {
        Model = playlist ?? throw new ArgumentNullException(nameof(playlist));
        _name = playlist.Name;
        _trackCount = playlist.Tracks.Count;
    }

    /// <summary>
    /// Entidad subyacente de playlist.
    /// </summary>
    public Playlist Model { get; }

    /// <summary>
    /// Texto legible del número de pistas.
    /// </summary>
    public string TrackCountText => TrackCount == 1 ? "1 pista" : $"{TrackCount} pistas";
}

/// <summary>
/// Elemento observable que representa una pista dentro de una playlist.
/// </summary>
public sealed partial class PlaylistTrackListItem : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlaybackBadgeText))]
    private bool _isCurrentTrack;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlaybackBadgeText))]
    private bool _isPlaying;

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="PlaylistTrackListItem"/>.
    /// </summary>
    public PlaylistTrackListItem(PlaylistTrack entry)
    {
        Entry = entry ?? throw new ArgumentNullException(nameof(entry));
        Track = entry.Track ?? throw new ArgumentNullException(nameof(entry), "La pista asociada no puede ser nula.");
    }

    /// <summary>
    /// Texto de la insignia de estado de reproducción.
    /// </summary>
    public string PlaybackBadgeText => IsPlaying ? "Reproduciendo" : "En pausa";

    /// <summary>
    /// Relación de playlist subyacente.
    /// </summary>
    public PlaylistTrack Entry { get; }

    /// <summary>
    /// Pista asociada.
    /// </summary>
    public Track Track { get; }

    /// <summary>
    /// Título de la pista.
    /// </summary>
    public string Title => Track.Title;

    /// <summary>
    /// Artista o texto alternativo.
    /// </summary>
    public string ArtistDisplay => string.IsNullOrWhiteSpace(Track.Artist)
        ? "Artista desconocido"
        : Track.Artist;

    /// <summary>
    /// Duración formateada.
    /// </summary>
    public string DurationText
    {
        get
        {
            if (Track.DurationSeconds <= 0)
            {
                return "--:--";
            }

            TimeSpan time = TimeSpan.FromSeconds(Track.DurationSeconds);
            return time.TotalHours >= 1
                ? time.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
                : time.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
        }
    }
}

/// <summary>
/// ViewModel de la vista de Playlists para crear, renombrar, eliminar, reordenar y reproducir listas.
/// </summary>
public partial class PlaylistsViewModel : ObservableObject, IDisposable
{
    private static readonly HashSet<string> SupportedAudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".m4a", ".wav", ".aac", ".wma", ".flac", ".ogg"
    };

    private readonly IPlaylistRepository _playlistRepository;
    private readonly ITrackRepository _trackRepository;
    private readonly IFileDialogService _fileDialogService;
    private readonly IPlayerLauncher _playerLauncher;
    private readonly ILibraryNotifier _libraryNotifier;
    private readonly IPlaylistNotifier _playlistNotifier;
    private readonly INotificationService _notificationService;
    private readonly PlayerViewModel _playerViewModel;
    private readonly IAppSettingsService _appSettings;
    private bool _disposed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPlaylists), nameof(IsPlaylistsEmpty))]
    private ObservableCollection<PlaylistListItem> _playlists = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayPlaylistCommand), nameof(StartRenameCommand), nameof(DeleteSelectedPlaylistCommand), nameof(AddFilesFromDialogCommand))]
    [NotifyPropertyChangedFor(nameof(HasSelectedPlaylist), nameof(HasNoSelectedPlaylist), nameof(SelectedPlaylistTitle), nameof(SelectedPlaylistSummary))]
    private PlaylistListItem? _selectedPlaylist;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayPlaylistCommand))]
    [NotifyPropertyChangedFor(nameof(IsSelectedPlaylistEmpty), nameof(SelectedPlaylistSummary))]
    private ObservableCollection<PlaylistTrackListItem> _selectedTracks = [];

    [ObservableProperty]
    private bool _isDragOver;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreatePlaylistCommand))]
    private string _newPlaylistName = string.Empty;

    [ObservableProperty]
    private bool _isRenaming;

    [ObservableProperty]
    private string _renamePlaylistName = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="PlaylistsViewModel"/>.
    /// </summary>
    public PlaylistsViewModel(
        IPlaylistRepository playlistRepository,
        ITrackRepository trackRepository,
        IFileDialogService fileDialogService,
        IPlayerLauncher playerLauncher,
        ILibraryNotifier libraryNotifier,
        IPlaylistNotifier playlistNotifier,
        INotificationService notificationService,
        PlayerViewModel playerViewModel,
        IAppSettingsService appSettings)
    {
        _playlistRepository = playlistRepository ?? throw new ArgumentNullException(nameof(playlistRepository));
        _trackRepository = trackRepository ?? throw new ArgumentNullException(nameof(trackRepository));
        _fileDialogService = fileDialogService ?? throw new ArgumentNullException(nameof(fileDialogService));
        _playerLauncher = playerLauncher ?? throw new ArgumentNullException(nameof(playerLauncher));
        _libraryNotifier = libraryNotifier ?? throw new ArgumentNullException(nameof(libraryNotifier));
        _playlistNotifier = playlistNotifier ?? throw new ArgumentNullException(nameof(playlistNotifier));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
        _playerViewModel = playerViewModel ?? throw new ArgumentNullException(nameof(playerViewModel));
        _appSettings = appSettings ?? throw new ArgumentNullException(nameof(appSettings));

        _libraryNotifier.LibraryChanged += OnExternalDataChanged;
        _playlistNotifier.PlaylistsChanged += OnExternalDataChanged;
        _playerViewModel.PropertyChanged += OnPlayerPropertyChanged;

        _ = LoadPlaylistsAsync();
    }

    /// <summary>
    /// Indica si existen playlists creadas.
    /// </summary>
    public bool HasPlaylists => Playlists.Count > 0;

    /// <summary>
    /// Indica si no hay ninguna playlist creada.
    /// </summary>
    public bool IsPlaylistsEmpty => Playlists.Count == 0;

    /// <summary>
    /// Indica si hay una playlist seleccionada.
    /// </summary>
    public bool HasSelectedPlaylist => SelectedPlaylist is not null;

    /// <summary>
    /// Indica si no hay ninguna playlist seleccionada.
    /// </summary>
    public bool HasNoSelectedPlaylist => SelectedPlaylist is null;

    /// <summary>
    /// Título de la playlist seleccionada.
    /// </summary>
    public string SelectedPlaylistTitle => SelectedPlaylist?.Name ?? "Selecciona una playlist";

    /// <summary>
    /// Indica si la playlist seleccionada no tiene pistas.
    /// </summary>
    public bool IsSelectedPlaylistEmpty => HasSelectedPlaylist && SelectedTracks.Count == 0;

    /// <summary>
    /// Resumen legible con la cantidad de pistas y duración total de la playlist seleccionada.
    /// </summary>
    public string SelectedPlaylistSummary
    {
        get
        {
            if (SelectedPlaylist is null)
            {
                return string.Empty;
            }

            int count = SelectedTracks.Count;
            string countText = count == 1 ? "1 pista" : $"{count} pistas";
            double totalSeconds = SelectedTracks.Sum(t => Math.Max(0, t.Track.DurationSeconds));
            if (totalSeconds <= 0)
            {
                return countText;
            }

            TimeSpan duration = TimeSpan.FromSeconds(totalSeconds);
            string durationText = duration.TotalHours >= 1
                ? duration.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
                : duration.ToString(@"mm\:ss", CultureInfo.InvariantCulture);

            return $"{countText} · {durationText}";
        }
    }

    partial void OnSelectedPlaylistChanged(PlaylistListItem? value)
    {
        IsRenaming = false;
        if (value is not null && _appSettings.LastPlaylistId != value.Model.Id)
        {
            _appSettings.LastPlaylistId = value.Model.Id;
            _appSettings.Save();
        }

        _ = LoadSelectedPlaylistTracksAsync(value?.Model.Id);
    }

    private bool CanCreatePlaylist() => !string.IsNullOrWhiteSpace(NewPlaylistName);

    [RelayCommand(CanExecute = nameof(CanCreatePlaylist))]
    private async Task CreatePlaylistAsync()
    {
        string name = NewPlaylistName.Trim();
        NewPlaylistName = string.Empty;

        try
        {
            Playlist created = await _playlistRepository.AddAsync(name);
            _playlistNotifier.NotifyChanged();
            await LoadPlaylistsAsync(created.Id);
            StatusMessage = string.Empty;
            _notificationService.ShowSuccess("Playlist creada", created.Name);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al crear la playlist: {ex.Message}";
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelectedPlaylist))]
    private void StartRename()
    {
        if (SelectedPlaylist is null)
        {
            return;
        }

        RenamePlaylistName = SelectedPlaylist.Name;
        IsRenaming = true;
    }

    [RelayCommand]
    private async Task ConfirmRenameAsync()
    {
        if (SelectedPlaylist is null || string.IsNullOrWhiteSpace(RenamePlaylistName))
        {
            return;
        }

        int targetId = SelectedPlaylist.Model.Id;
        string newName = RenamePlaylistName.Trim();
        IsRenaming = false;

        try
        {
            await _playlistRepository.RenameAsync(targetId, newName);
            _playlistNotifier.NotifyChanged();
            await LoadPlaylistsAsync(targetId);
            StatusMessage = string.Empty;
            _notificationService.ShowInfo("Playlist renombrada", newName);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al renombrar la playlist: {ex.Message}";
        }
    }

    [RelayCommand]
    private void CancelRename()
    {
        IsRenaming = false;
    }

    [RelayCommand(CanExecute = nameof(HasSelectedPlaylist))]
    private async Task DeleteSelectedPlaylistAsync()
    {
        if (SelectedPlaylist is null)
        {
            return;
        }

        int id = SelectedPlaylist.Model.Id;
        string name = SelectedPlaylist.Name;
        try
        {
            await _playlistRepository.DeleteAsync(id);
            if (_appSettings.LastPlaylistId == id)
            {
                _appSettings.LastPlaylistId = null;
                _appSettings.Save();
            }

            _playlistNotifier.NotifyChanged();
            await LoadPlaylistsAsync();
            StatusMessage = string.Empty;
            _notificationService.ShowInfo("Playlist eliminada", name);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al eliminar la playlist: {ex.Message}";
        }
    }

    private bool CanPlayPlaylist() => SelectedPlaylist is not null && SelectedTracks.Count > 0;

    [RelayCommand(CanExecute = nameof(CanPlayPlaylist))]
    private void PlayPlaylist()
    {
        PlayFromIndex(0);
    }

    [RelayCommand]
    private void PlayFromTrack(PlaylistTrackListItem? item)
    {
        if (item is null)
        {
            return;
        }

        if (item.IsCurrentTrack)
        {
            _playerLauncher.TogglePlayPause();
            return;
        }

        int index = SelectedTracks.IndexOf(item);
        if (index >= 0)
        {
            PlayFromIndex(index);
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelectedPlaylist))]
    private async Task AddFilesFromDialogAsync()
    {
        IReadOnlyList<string> files = _fileDialogService.OpenAudioFiles();
        if (files.Count == 0)
        {
            return;
        }

        await AddFilesAsync(files);
    }

    [RelayCommand]
    private async Task AddDroppedFilesAsync(IReadOnlyList<string>? files)
    {
        if (files is null || files.Count == 0)
        {
            return;
        }

        if (SelectedPlaylist is null)
        {
            _notificationService.ShowWarning("Sin playlist", "Crea o selecciona una playlist primero.");
            return;
        }

        await AddFilesAsync(files);
    }

    private async Task AddFilesAsync(IReadOnlyList<string> filePaths)
    {
        if (SelectedPlaylist is null)
        {
            return;
        }

        int playlistId = SelectedPlaylist.Model.Id;
        string playlistName = SelectedPlaylist.Name;

        List<string> validFiles = filePaths
            .Where(path => !string.IsNullOrWhiteSpace(path)
                && File.Exists(path)
                && SupportedAudioExtensions.Contains(Path.GetExtension(path)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (validFiles.Count == 0)
        {
            return;
        }

        int addedCount = 0;
        bool libraryChanged = false;

        try
        {
            foreach (string filePath in validFiles)
            {
                Track? track = await _trackRepository.GetTrackByFilePathAsync(filePath);
                if (track is null)
                {
                    track = await _trackRepository.AddTrackAsync(new Track
                    {
                        Title = Path.GetFileNameWithoutExtension(filePath),
                        Artist = string.Empty,
                        FilePath = filePath,
                        DurationSeconds = 0,
                        CreatedAt = DateTime.UtcNow
                    });
                    libraryChanged = true;
                }

                await _playlistRepository.AddTrackAsync(playlistId, track.Id);
                addedCount++;
            }

            if (libraryChanged)
            {
                _libraryNotifier.NotifyChanged();
            }

            _playlistNotifier.NotifyChanged();
            await LoadPlaylistsAsync(playlistId);

            string message = addedCount == 1
                ? $"Se agregó 1 pista a \"{playlistName}\"."
                : $"Se agregaron {addedCount} pistas a \"{playlistName}\".";
            _notificationService.ShowSuccess("Playlist actualizada", message);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al agregar archivos: {ex.Message}";
            _notificationService.ShowError("Error al agregar archivos", ex.Message);
        }
    }

    [RelayCommand]
    private async Task MoveTrackUpAsync(PlaylistTrackListItem? item)
    {
        await MoveTrackAsync(item, -1);
    }

    [RelayCommand]
    private async Task MoveTrackDownAsync(PlaylistTrackListItem? item)
    {
        await MoveTrackAsync(item, 1);
    }

    [RelayCommand]
    private async Task RemoveTrackFromPlaylistAsync(PlaylistTrackListItem? item)
    {
        if (SelectedPlaylist is null || item is null)
        {
            return;
        }

        int playlistId = SelectedPlaylist.Model.Id;
        try
        {
            await _playlistRepository.RemoveTrackAsync(playlistId, item.Track.Id);
            _playlistNotifier.NotifyChanged();
            await LoadPlaylistsAsync(playlistId);
            _notificationService.ShowInfo("Pista quitada", $"Se quitó \"{item.Title}\" de la playlist.");
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al quitar la pista: {ex.Message}";
        }
    }

    /// <summary>
    /// Mueve una pista de la playlist seleccionada a la posición indicada y persiste el nuevo orden.
    /// </summary>
    public async Task MoveTrackToIndexAsync(PlaylistTrackListItem? item, int targetIndex)
    {
        if (SelectedPlaylist is null || item is null)
        {
            return;
        }

        int oldIndex = SelectedTracks.IndexOf(item);
        if (oldIndex < 0)
        {
            return;
        }

        int clampedTarget = Math.Clamp(targetIndex, 0, SelectedTracks.Count - 1);
        if (oldIndex == clampedTarget)
        {
            return;
        }

        SelectedTracks.Move(oldIndex, clampedTarget);
        List<int> orderedIds = SelectedTracks.Select(t => t.Track.Id).ToList();

        try
        {
            await _playlistRepository.ReorderTracksAsync(SelectedPlaylist.Model.Id, orderedIds);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al reordenar la playlist: {ex.Message}";
            await LoadSelectedPlaylistTracksAsync(SelectedPlaylist.Model.Id);
        }
    }

    private async Task MoveTrackAsync(PlaylistTrackListItem? item, int delta)
    {
        if (SelectedPlaylist is null || item is null)
        {
            return;
        }

        int oldIndex = SelectedTracks.IndexOf(item);
        int newIndex = oldIndex + delta;
        if (oldIndex < 0 || newIndex < 0 || newIndex >= SelectedTracks.Count)
        {
            return;
        }

        await MoveTrackToIndexAsync(item, newIndex);
    }

    private void PlayFromIndex(int index)
    {
        List<Track> validTracks = SelectedTracks
            .Select(t => t.Track)
            .Where(t => File.Exists(t.FilePath))
            .ToList();

        if (validTracks.Count == 0)
        {
            StatusMessage = "Ninguna pista de la playlist existe en disco.";
            return;
        }

        Track? target = index >= 0 && index < SelectedTracks.Count ? SelectedTracks[index].Track : null;
        int startIndex = target is not null ? validTracks.FindIndex(t => t.Id == target.Id) : 0;
        if (startIndex < 0)
        {
            startIndex = 0;
        }

        StatusMessage = string.Empty;
        _playerLauncher.PlayQueue(validTracks, startIndex);
    }

    private async Task LoadPlaylistsAsync(int? selectId = null)
    {
        int? preferredId = selectId ?? SelectedPlaylist?.Model.Id ?? _appSettings.LastPlaylistId;

        try
        {
            IReadOnlyList<Playlist> list = await _playlistRepository.GetAllAsync();
            var items = new ObservableCollection<PlaylistListItem>(list.Select(p => new PlaylistListItem(p)));
            Playlists = items;
            OnPropertyChanged(nameof(HasPlaylists));
            OnPropertyChanged(nameof(IsPlaylistsEmpty));

            PlaylistListItem? match = preferredId.HasValue
                ? items.FirstOrDefault(p => p.Model.Id == preferredId.Value)
                : items.FirstOrDefault();

            SelectedPlaylist = match ?? items.FirstOrDefault();
            if (SelectedPlaylist is not null)
            {
                await LoadSelectedPlaylistTracksAsync(SelectedPlaylist.Model.Id);
            }
            else
            {
                SelectedTracks = [];
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al cargar playlists: {ex.Message}";
        }
    }

    private async Task LoadSelectedPlaylistTracksAsync(int? playlistId)
    {
        if (!playlistId.HasValue)
        {
            SelectedTracks = [];
            OnPropertyChanged(nameof(IsSelectedPlaylistEmpty));
            OnPropertyChanged(nameof(SelectedPlaylistSummary));
            PlayPlaylistCommand.NotifyCanExecuteChanged();
            return;
        }

        try
        {
            Playlist? playlist = await _playlistRepository.GetByIdWithTracksAsync(playlistId.Value);
            if (playlist is null)
            {
                SelectedTracks = [];
            }
            else
            {
                SelectedTracks = new ObservableCollection<PlaylistTrackListItem>(
                    playlist.Tracks
                        .Where(pt => pt.Track is not null)
                        .OrderBy(pt => pt.OrderIndex)
                        .Select(pt => new PlaylistTrackListItem(pt)));

                if (SelectedPlaylist is not null && SelectedPlaylist.Model.Id == playlist.Id)
                {
                    SelectedPlaylist.TrackCount = SelectedTracks.Count;
                }
            }

            RefreshPlayingState();
            OnPropertyChanged(nameof(IsSelectedPlaylistEmpty));
            OnPropertyChanged(nameof(SelectedPlaylistSummary));
            PlayPlaylistCommand.NotifyCanExecuteChanged();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al cargar las pistas de la playlist: {ex.Message}";
        }
    }

    private void OnPlayerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(PlayerViewModel.CurrentTrackId)
            or nameof(PlayerViewModel.CurrentFilePath)
            or nameof(PlayerViewModel.IsPlaying)))
        {
            return;
        }

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            RefreshPlayingState();
            return;
        }

        _ = dispatcher.BeginInvoke(RefreshPlayingState);
    }

    private void RefreshPlayingState()
    {
        int? currentId = _playerViewModel.CurrentTrackId;
        string? currentPath = _playerViewModel.CurrentFilePath;
        bool isPlaying = _playerViewModel.IsPlaying;

        foreach (PlaylistTrackListItem item in SelectedTracks)
        {
            bool isCurrent = (currentId.HasValue && item.Track.Id == currentId.Value)
                || (!string.IsNullOrWhiteSpace(currentPath)
                    && string.Equals(item.Track.FilePath, currentPath, StringComparison.OrdinalIgnoreCase));
            item.IsCurrentTrack = isCurrent;
            item.IsPlaying = isCurrent && isPlaying;
        }
    }

    private void OnExternalDataChanged(object? sender, EventArgs e)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            _ = LoadPlaylistsAsync();
            return;
        }

        _ = dispatcher.BeginInvoke(() => _ = LoadPlaylistsAsync());
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _libraryNotifier.LibraryChanged -= OnExternalDataChanged;
        _playlistNotifier.PlaylistsChanged -= OnExternalDataChanged;
        _playerViewModel.PropertyChanged -= OnPlayerPropertyChanged;
    }
}
