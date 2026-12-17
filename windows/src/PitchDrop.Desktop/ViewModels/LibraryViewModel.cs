using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PitchDrop.Core.Interfaces;
using PitchDrop.Core.Models;
using PitchDrop.Desktop.Services;

namespace PitchDrop.Desktop.ViewModels;

/// <summary>
/// ViewModel de la vista de biblioteca local con búsqueda instantánea, favoritos y eliminación de pistas.
/// </summary>
public partial class LibraryViewModel : ObservableObject, IDisposable
{
    private readonly ITrackRepository _trackRepository;
    private readonly IPlaylistRepository _playlistRepository;
    private readonly IPlayerLauncher _playerLauncher;
    private readonly ILibraryNotifier _libraryNotifier;
    private readonly IPlaylistNotifier _playlistNotifier;
    private readonly INotificationService _notificationService;
    private CancellationTokenSource? _loadCts;
    private bool _disposed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private ObservableCollection<TrackListItem> _tracks = [];

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private bool _favoritesOnly;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private bool _isLoading;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDeleteConfirmVisible), nameof(PendingDeleteMessage))]
    private TrackListItem? _trackPendingDeletion;

    [ObservableProperty]
    private bool _deletePhysicalFile;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditVisible))]
    private TrackListItem? _trackPendingEdit;

    [ObservableProperty]
    private string _editTitle = string.Empty;

    [ObservableProperty]
    private string _editArtist = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAddToPlaylistVisible))]
    private TrackListItem? _trackPendingAddToPlaylist;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAvailablePlaylists), nameof(NoPlaylistsAvailable))]
    private ObservableCollection<Playlist> _availablePlaylists = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmAddToPlaylistCommand))]
    private Playlist? _selectedTargetPlaylist;

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="LibraryViewModel"/>.
    /// </summary>
    public LibraryViewModel(
        ITrackRepository trackRepository,
        IPlaylistRepository playlistRepository,
        IPlayerLauncher playerLauncher,
        ILibraryNotifier libraryNotifier,
        IPlaylistNotifier playlistNotifier,
        INotificationService notificationService)
    {
        _trackRepository = trackRepository ?? throw new ArgumentNullException(nameof(trackRepository));
        _playlistRepository = playlistRepository ?? throw new ArgumentNullException(nameof(playlistRepository));
        _playerLauncher = playerLauncher ?? throw new ArgumentNullException(nameof(playerLauncher));
        _libraryNotifier = libraryNotifier ?? throw new ArgumentNullException(nameof(libraryNotifier));
        _playlistNotifier = playlistNotifier ?? throw new ArgumentNullException(nameof(playlistNotifier));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));

        _libraryNotifier.LibraryChanged += OnLibraryChanged;
        _ = LoadTracksAsync();
    }

    /// <summary>
    /// Indica si la biblioteca filtrada está vacía y no se está cargando.
    /// </summary>
    public bool IsEmpty => !IsLoading && Tracks.Count == 0;

    /// <summary>
    /// Indica si hay una solicitud de confirmación de borrado activa.
    /// </summary>
    public bool IsDeleteConfirmVisible => TrackPendingDeletion is not null;

    /// <summary>
    /// Mensaje de confirmación para la pista seleccionada para eliminar.
    /// </summary>
    public string PendingDeleteMessage => TrackPendingDeletion is null
        ? string.Empty
        : $"¿Eliminar \"{TrackPendingDeletion.Title}\" de la biblioteca?";

    /// <summary>
    /// Indica si el panel de edición de metadatos está visible.
    /// </summary>
    public bool IsEditVisible => TrackPendingEdit is not null;

    /// <summary>
    /// Indica si el panel para agregar a una playlist está visible.
    /// </summary>
    public bool IsAddToPlaylistVisible => TrackPendingAddToPlaylist is not null;

    /// <summary>
    /// Indica si hay playlists disponibles para seleccionar.
    /// </summary>
    public bool HasAvailablePlaylists => AvailablePlaylists.Count > 0;

    /// <summary>
    /// Indica si no existen playlists creadas aún.
    /// </summary>
    public bool NoPlaylistsAvailable => AvailablePlaylists.Count == 0;

    partial void OnSearchQueryChanged(string value)
    {
        _ = LoadTracksAsync();
    }

    partial void OnFavoritesOnlyChanged(bool value)
    {
        _ = LoadTracksAsync();
    }

    [RelayCommand]
    private async Task LoadTracksAsync()
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = new CancellationTokenSource();
        CancellationToken ct = _loadCts.Token;

        IsLoading = true;
        StatusMessage = string.Empty;

        try
        {
            IReadOnlyList<Track> results = await _trackRepository.SearchTracksAsync(
                SearchQuery,
                FavoritesOnly,
                ct);

            if (ct.IsCancellationRequested)
            {
                return;
            }

            Tracks = new ObservableCollection<TrackListItem>(results.Select(t => new TrackListItem(t)));
            OnPropertyChanged(nameof(IsEmpty));
        }
        catch (OperationCanceledException)
        {
            // Búsqueda reemplazada por una más reciente.
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al cargar la biblioteca: {ex.Message}";
        }
        finally
        {
            if (!ct.IsCancellationRequested)
            {
                IsLoading = false;
            }
        }
    }

    [RelayCommand]
    private void PlayTrack(TrackListItem? item)
    {
        if (item is null)
        {
            return;
        }

        if (!File.Exists(item.FilePath))
        {
            StatusMessage = $"El archivo no existe en disco: {item.FilePath}";
            return;
        }

        StatusMessage = string.Empty;
        List<Track> queue = Tracks
            .Select(t => t.Track)
            .Where(t => File.Exists(t.FilePath))
            .ToList();

        int index = queue.FindIndex(t => t.Id == item.Track.Id);
        if (index < 0)
        {
            _playerLauncher.LoadTrack(item.FilePath, autoPlay: true, item.Track);
            return;
        }

        _playerLauncher.PlayQueue(queue, index);
    }

    [RelayCommand]
    private async Task ToggleFavoriteAsync(TrackListItem? item)
    {
        if (item is null)
        {
            return;
        }

        bool newValue = !item.IsFavorite;
        item.IsFavorite = newValue;
        item.Track.IsFavorite = newValue;

        try
        {
            await _trackRepository.UpdateTrackAsync(item.Track);
            if (FavoritesOnly && !newValue)
            {
                Tracks.Remove(item);
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
        catch (Exception ex)
        {
            item.IsFavorite = !newValue;
            item.Track.IsFavorite = !newValue;
            StatusMessage = $"No se pudo actualizar el estado de favorito: {ex.Message}";
        }
    }

    [RelayCommand]
    private void RequestDeleteTrack(TrackListItem? item)
    {
        if (item is null)
        {
            return;
        }

        DeletePhysicalFile = false;
        TrackPendingDeletion = item;
    }

    [RelayCommand]
    private void CancelDeleteTrack()
    {
        TrackPendingDeletion = null;
        DeletePhysicalFile = false;
    }

    [RelayCommand]
    private async Task ConfirmDeleteTrackAsync()
    {
        TrackListItem? item = TrackPendingDeletion;
        if (item is null)
        {
            return;
        }

        bool deleteFile = DeletePhysicalFile;
        TrackPendingDeletion = null;
        DeletePhysicalFile = false;

        try
        {
            _playerLauncher.UnloadIfCurrent(item.Track.Id);

            await _trackRepository.DeleteTrackAsync(item.Track.Id);

            if (deleteFile && File.Exists(item.FilePath))
            {
                File.Delete(item.FilePath);
            }

            Tracks.Remove(item);
            OnPropertyChanged(nameof(IsEmpty));
            StatusMessage = deleteFile
                ? "Pista eliminada de la biblioteca y del disco."
                : "Pista eliminada de la biblioteca.";
            _notificationService.ShowInfo("Pista eliminada", item.Title);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al eliminar la pista: {ex.Message}";
        }
    }

    [RelayCommand]
    private void RequestEditTrack(TrackListItem? item)
    {
        if (item is null)
        {
            return;
        }

        TrackPendingDeletion = null;
        TrackPendingAddToPlaylist = null;
        EditTitle = item.Track.Title;
        EditArtist = item.Track.Artist;
        TrackPendingEdit = item;
    }

    [RelayCommand]
    private void CancelEditTrack()
    {
        TrackPendingEdit = null;
    }

    [RelayCommand]
    private async Task SaveEditTrackAsync()
    {
        TrackListItem? item = TrackPendingEdit;
        if (item is null || string.IsNullOrWhiteSpace(EditTitle))
        {
            return;
        }

        item.Track.Title = EditTitle.Trim();
        item.Track.Artist = EditArtist.Trim();
        TrackPendingEdit = null;

        try
        {
            await _trackRepository.UpdateTrackAsync(item.Track);
            await LoadTracksAsync();
            _playlistNotifier.NotifyChanged();
            StatusMessage = "Metadatos actualizados.";
            _notificationService.ShowSuccess("Metadatos guardados", item.Track.Title);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al actualizar los metadatos: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task RequestAddToPlaylistAsync(TrackListItem? item)
    {
        if (item is null)
        {
            return;
        }

        TrackPendingDeletion = null;
        TrackPendingEdit = null;
        TrackPendingAddToPlaylist = item;

        try
        {
            IReadOnlyList<Playlist> playlists = await _playlistRepository.GetAllAsync();
            AvailablePlaylists = new ObservableCollection<Playlist>(playlists);
            SelectedTargetPlaylist = AvailablePlaylists.FirstOrDefault();
            OnPropertyChanged(nameof(HasAvailablePlaylists));
            OnPropertyChanged(nameof(NoPlaylistsAvailable));
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al cargar las playlists: {ex.Message}";
        }
    }

    [RelayCommand]
    private void CancelAddToPlaylist()
    {
        TrackPendingAddToPlaylist = null;
    }

    private bool CanConfirmAddToPlaylist() =>
        TrackPendingAddToPlaylist is not null && SelectedTargetPlaylist is not null;

    [RelayCommand(CanExecute = nameof(CanConfirmAddToPlaylist))]
    private async Task ConfirmAddToPlaylistAsync()
    {
        if (TrackPendingAddToPlaylist is null || SelectedTargetPlaylist is null)
        {
            return;
        }

        int trackId = TrackPendingAddToPlaylist.Track.Id;
        int playlistId = SelectedTargetPlaylist.Id;
        string playlistName = SelectedTargetPlaylist.Name;
        TrackPendingAddToPlaylist = null;

        try
        {
            await _playlistRepository.AddTrackAsync(playlistId, trackId);
            _playlistNotifier.NotifyChanged();
            StatusMessage = $"Pista agregada a \"{playlistName}\".";
            _notificationService.ShowSuccess("Agregada a playlist", $"Se agregó a \"{playlistName}\".");
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al agregar a la playlist: {ex.Message}";
        }
    }

    private void OnLibraryChanged(object? sender, EventArgs e)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            _ = LoadTracksAsync();
            return;
        }

        _ = dispatcher.BeginInvoke(() => _ = LoadTracksAsync());
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _libraryNotifier.LibraryChanged -= OnLibraryChanged;
        _loadCts?.Cancel();
        _loadCts?.Dispose();
    }
}
