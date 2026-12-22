using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PitchDrop.Core.Interfaces;
using PitchDrop.Core.Models;
using PitchDrop.Desktop.Services;

namespace PitchDrop.Desktop.ViewModels;

/// <summary>
/// ViewModel de la vista de descargas con previsualización, progreso en vivo y cancelación.
/// </summary>
public partial class DownloaderViewModel : ObservableObject, IDisposable
{
    private readonly IMediaDownloader _mediaDownloader;
    private readonly IAppSettingsService _appSettings;
    private readonly IExternalToolsService _externalTools;
    private readonly IFileDialogService _fileDialogService;
    private readonly IPlayerLauncher _playerLauncher;
    private readonly ITrackRepository _trackRepository;
    private readonly IDownloadHistoryRepository _downloadHistoryRepository;
    private readonly ILibraryNotifier _libraryNotifier;
    private readonly INotificationService _notificationService;
    private CancellationTokenSource? _cts;
    private string? _previewRequestUrl;
    private IReadOnlyList<MediaMetadata>? _previewPlaylistEntries;
    private bool _disposed;

    [ObservableProperty]
    private bool _downloadFullPlaylist;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PreviewCommand), nameof(DownloadCommand))]
    private string _url = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PreviewCommand), nameof(DownloadCommand), nameof(CancelCommand))]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressText))]
    private double _downloadProgress;

    [ObservableProperty]
    private string _statusMessage = "Pega una URL de YouTube u otra plataforma compatible.";

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreview), nameof(PreviewDurationText))]
    private MediaMetadata? _previewMetadata;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadInPlayerCommand))]
    [NotifyPropertyChangedFor(nameof(HasDownloadedFile))]
    private string? _downloadedFilePath;

    [ObservableProperty]
    private string _downloadDirectory;

    [ObservableProperty]
    private bool _hasMissingTools;

    [ObservableProperty]
    private string _missingToolsMessage = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ClearHistoryCommand))]
    [NotifyPropertyChangedFor(nameof(HasHistory), nameof(IsHistoryEmpty))]
    private ObservableCollection<DownloadHistoryItemViewModel> _history = [];

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="DownloaderViewModel"/>.
    /// </summary>
    public DownloaderViewModel(
        IMediaDownloader mediaDownloader,
        IAppSettingsService appSettings,
        IExternalToolsService externalTools,
        IFileDialogService fileDialogService,
        IPlayerLauncher playerLauncher,
        ITrackRepository trackRepository,
        IDownloadHistoryRepository downloadHistoryRepository,
        ILibraryNotifier libraryNotifier,
        INotificationService notificationService)
    {
        _mediaDownloader = mediaDownloader ?? throw new ArgumentNullException(nameof(mediaDownloader));
        _appSettings = appSettings ?? throw new ArgumentNullException(nameof(appSettings));
        _externalTools = externalTools ?? throw new ArgumentNullException(nameof(externalTools));
        _fileDialogService = fileDialogService ?? throw new ArgumentNullException(nameof(fileDialogService));
        _playerLauncher = playerLauncher ?? throw new ArgumentNullException(nameof(playerLauncher));
        _trackRepository = trackRepository ?? throw new ArgumentNullException(nameof(trackRepository));
        _downloadHistoryRepository = downloadHistoryRepository ?? throw new ArgumentNullException(nameof(downloadHistoryRepository));
        _libraryNotifier = libraryNotifier ?? throw new ArgumentNullException(nameof(libraryNotifier));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));

        _downloadDirectory = _appSettings.DownloadDirectory;
        _appSettings.SettingsChanged += OnAppSettingsChanged;
        RefreshToolsStatus();
        _ = LoadHistoryAsync();
    }

    private void OnAppSettingsChanged(object? sender, EventArgs e)
    {
        DownloadDirectory = _appSettings.DownloadDirectory;
    }

    /// <summary>
    /// Indica si no hay ninguna operación en curso.
    /// </summary>
    public bool IsNotBusy => !IsBusy;

    /// <summary>
    /// Indica si hay metadatos previsualizados disponibles.
    /// </summary>
    public bool HasPreview => PreviewMetadata is not null;

    /// <summary>
    /// Indica si hay una pista descargada lista para cargar en el reproductor.
    /// </summary>
    public bool HasDownloadedFile => !string.IsNullOrWhiteSpace(DownloadedFilePath);

    /// <summary>
    /// Porcentaje de progreso formateado.
    /// </summary>
    public string ProgressText => string.Format(CultureInfo.InvariantCulture, "{0:0.0}%", DownloadProgress);

    /// <summary>
    /// Duración formateada de la pista previsualizada.
    /// </summary>
    public string PreviewDurationText => PreviewMetadata is null
        ? "--:--"
        : FormatTime(PreviewMetadata.Duration);

    /// <summary>
    /// Indica si hay elementos en el historial de descargas.
    /// </summary>
    public bool HasHistory => History.Count > 0;

    /// <summary>
    /// Indica si el historial de descargas está vacío.
    /// </summary>
    public bool IsHistoryEmpty => History.Count == 0;

    partial void OnUrlChanged(string value)
    {
        string normalized = value?.Trim() ?? string.Empty;
        if (PreviewMetadata is not null
            && !string.Equals(_previewRequestUrl, normalized, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(PreviewMetadata.SourceUrl, normalized, StringComparison.OrdinalIgnoreCase))
        {
            PreviewMetadata = null;
            _previewRequestUrl = null;
            _previewPlaylistEntries = null;
        }
    }

    private bool CanStartOperation() => !IsBusy && !string.IsNullOrWhiteSpace(Url);

    [RelayCommand(CanExecute = nameof(CanStartOperation))]
    private async Task PreviewAsync()
    {
        List<string> urls = ParseInputUrls(Url);
        if (urls.Count == 0)
        {
            return;
        }

        CancellationToken ct = ResetCancellationTokenSource();

        IsBusy = true;
        HasError = false;
        PreviewMetadata = null;
        _previewRequestUrl = null;
        _previewPlaylistEntries = null;

        if (urls.Count > 1)
        {
            StatusMessage = $"Se detectaron {urls.Count} enlaces listos para descargar por lotes.";
            IsBusy = false;
            return;
        }

        string targetUrl = urls[0];
        StatusMessage = "Consultando metadatos...";

        try
        {
            if (IsDedicatedPlaylistUrl(targetUrl) || (DownloadFullPlaylist && HasPlaylistParameter(targetUrl)))
            {
                MediaPlaylistMetadata playlist = await _mediaDownloader.GetPlaylistEntriesAsync(targetUrl, ct);
                if (playlist.Entries.Count == 0)
                {
                    HasError = true;
                    StatusMessage = "No se encontraron pistas disponibles en la playlist.";
                    return;
                }

                TimeSpan totalDuration = TimeSpan.FromSeconds(
                    playlist.Entries.Sum(e => Math.Max(0, e.Duration.TotalSeconds)));
                string? firstThumb = playlist.Entries
                    .Select(e => e.ThumbnailUrl)
                    .FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));

                _previewPlaylistEntries = playlist.Entries;
                _previewRequestUrl = targetUrl;
                PreviewMetadata = new MediaMetadata(
                    playlist.Title,
                    $"{playlist.Entries.Count} pistas en la playlist",
                    totalDuration,
                    firstThumb,
                    targetUrl);
                StatusMessage = $"Playlist detectada: {playlist.Entries.Count} pistas listas para descargar.";
            }
            else
            {
                MediaMetadata metadata = await _mediaDownloader.GetMetadataAsync(targetUrl, ct);
                _previewRequestUrl = targetUrl;
                PreviewMetadata = metadata;
                StatusMessage = "Metadatos obtenidos correctamente.";
            }
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Consulta cancelada.";
        }
        catch (Exception ex)
        {
            HasError = true;
            StatusMessage = ex.Message;
            _notificationService.ShowError("Error en la descarga", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanStartOperation))]
    private async Task DownloadAsync()
    {
        List<string> urls = ParseInputUrls(Url);
        if (urls.Count == 0)
        {
            return;
        }

        bool isBatchOrPlaylist = urls.Count > 1
            || IsDedicatedPlaylistUrl(urls[0])
            || (DownloadFullPlaylist && HasPlaylistParameter(urls[0]));

        if (isBatchOrPlaylist)
        {
            await DownloadBatchOrPlaylistAsync(urls);
            return;
        }

        string targetUrl = urls[0];
        CancellationToken ct = ResetCancellationTokenSource();

        IsBusy = true;
        HasError = false;
        DownloadProgress = 0;
        DownloadedFilePath = null;
        StatusMessage = "Iniciando descarga...";

        var progress = new Progress<double>(percent =>
        {
            DownloadProgress = percent;
            StatusMessage = percent >= 100.0
                ? "Convirtiendo audio a MP3..."
                : $"Descargando... {percent:0.0}%";
        });

        MediaMetadata? matchingPreview = HasMatchingPreview(targetUrl) ? PreviewMetadata : null;
        DownloadHistoryItem? historyItem = null;

        try
        {
            historyItem = await _downloadHistoryRepository.AddAsync(new DownloadHistoryItem
            {
                Url = targetUrl,
                Title = matchingPreview is not null && !string.IsNullOrWhiteSpace(matchingPreview.Title)
                    ? matchingPreview.Title
                    : targetUrl,
                Artist = matchingPreview?.Channel ?? string.Empty,
                Status = DownloadStatus.InProgress,
                CreatedAt = DateTime.UtcNow
            }, CancellationToken.None);

            await LoadHistoryAsync();

            string filePath = await _mediaDownloader.DownloadAudioAsync(
                targetUrl,
                DownloadDirectory,
                progress,
                ct);

            DownloadProgress = 100.0;
            DownloadedFilePath = filePath;
            await RegisterDownloadedTrackAsync(targetUrl, filePath, matchingPreview, ct);

            historyItem.Title = matchingPreview is not null && !string.IsNullOrWhiteSpace(matchingPreview.Title)
                ? matchingPreview.Title
                : Path.GetFileNameWithoutExtension(filePath);
            historyItem.Artist = matchingPreview?.Channel ?? string.Empty;
            historyItem.Status = DownloadStatus.Completed;
            historyItem.FilePath = filePath;
            historyItem.ErrorMessage = null;
            await _downloadHistoryRepository.UpdateAsync(historyItem, CancellationToken.None);
            await LoadHistoryAsync();

            StatusMessage = "Descarga completada y agregada a la biblioteca.";
            _notificationService.ShowSuccess("Descarga completada", historyItem.Title);
        }
        catch (OperationCanceledException)
        {
            if (historyItem is not null)
            {
                historyItem.Status = DownloadStatus.Cancelled;
                historyItem.ErrorMessage = "Descarga cancelada por el usuario.";
                await _downloadHistoryRepository.UpdateAsync(historyItem, CancellationToken.None);
                await LoadHistoryAsync();
            }

            StatusMessage = "Descarga cancelada.";
        }
        catch (Exception ex)
        {
            if (historyItem is not null)
            {
                historyItem.Status = DownloadStatus.Failed;
                historyItem.ErrorMessage = ex.Message;
                await _downloadHistoryRepository.UpdateAsync(historyItem, CancellationToken.None);
                await LoadHistoryAsync();
            }

            HasError = true;
            StatusMessage = ex.Message;
            _notificationService.ShowError("Error en la descarga", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task DownloadBatchOrPlaylistAsync(List<string> urls)
    {
        CancellationToken ct = ResetCancellationTokenSource();

        IsBusy = true;
        HasError = false;
        DownloadProgress = 0;
        DownloadedFilePath = null;
        StatusMessage = "Preparando lista de descargas...";

        var queue = new List<(string Url, MediaMetadata? Metadata)>();

        try
        {
            if (urls.Count == 1
                && _previewPlaylistEntries is { Count: > 0 }
                && string.Equals(_previewRequestUrl, urls[0], StringComparison.OrdinalIgnoreCase))
            {
                foreach (MediaMetadata entry in _previewPlaylistEntries)
                {
                    queue.Add((entry.SourceUrl, entry));
                }
            }
            else
            {
                foreach (string inputUrl in urls)
                {
                    ct.ThrowIfCancellationRequested();

                    if (IsDedicatedPlaylistUrl(inputUrl) || (DownloadFullPlaylist && HasPlaylistParameter(inputUrl)))
                    {
                        StatusMessage = "Obteniendo lista de pistas de la playlist...";
                        MediaPlaylistMetadata playlist = await _mediaDownloader.GetPlaylistEntriesAsync(inputUrl, ct);
                        foreach (MediaMetadata entry in playlist.Entries)
                        {
                            queue.Add((entry.SourceUrl, entry));
                        }
                    }
                    else
                    {
                        queue.Add((inputUrl, null));
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Descarga cancelada.";
            IsBusy = false;
            return;
        }
        catch (Exception ex)
        {
            HasError = true;
            StatusMessage = ex.Message;
            _notificationService.ShowError("Error en la descarga", ex.Message);
            IsBusy = false;
            return;
        }

        if (queue.Count == 0)
        {
            HasError = true;
            StatusMessage = "No se encontraron pistas disponibles para descargar.";
            IsBusy = false;
            return;
        }

        int completedCount = 0;
        int failedCount = 0;

        try
        {
            for (int i = 0; i < queue.Count; i++)
            {
                ct.ThrowIfCancellationRequested();

                (string itemUrl, MediaMetadata? itemMeta) = queue[i];
                string displayTitle = !string.IsNullOrWhiteSpace(itemMeta?.Title) ? itemMeta.Title : itemUrl;
                int itemNumber = i + 1;
                int totalItems = queue.Count;

                DownloadHistoryItem? historyItem = null;

                try
                {
                    historyItem = await _downloadHistoryRepository.AddAsync(new DownloadHistoryItem
                    {
                        Url = itemUrl,
                        Title = displayTitle,
                        Artist = itemMeta?.Channel ?? string.Empty,
                        Status = DownloadStatus.InProgress,
                        CreatedAt = DateTime.UtcNow
                    }, CancellationToken.None);

                    await LoadHistoryAsync();

                    var itemProgress = new Progress<double>(percent =>
                    {
                        DownloadProgress = ((i + (percent / 100.0)) / totalItems) * 100.0;
                        StatusMessage = percent >= 100.0
                            ? $"[{itemNumber}/{totalItems}] {displayTitle} — Convirtiendo a MP3..."
                            : $"[{itemNumber}/{totalItems}] {displayTitle} — {percent:0.0}%";
                    });

                    StatusMessage = $"[{itemNumber}/{totalItems}] Descargando {displayTitle}...";

                    string filePath = await _mediaDownloader.DownloadAudioAsync(
                        itemUrl,
                        DownloadDirectory,
                        itemProgress,
                        ct);

                    DownloadedFilePath = filePath;
                    await RegisterDownloadedTrackAsync(itemUrl, filePath, itemMeta, ct);

                    historyItem.Title = itemMeta is not null && !string.IsNullOrWhiteSpace(itemMeta.Title)
                        ? itemMeta.Title
                        : Path.GetFileNameWithoutExtension(filePath);
                    historyItem.Artist = itemMeta?.Channel ?? string.Empty;
                    historyItem.Status = DownloadStatus.Completed;
                    historyItem.FilePath = filePath;
                    historyItem.ErrorMessage = null;
                    await _downloadHistoryRepository.UpdateAsync(historyItem, CancellationToken.None);
                    await LoadHistoryAsync();

                    completedCount++;
                }
                catch (OperationCanceledException)
                {
                    if (historyItem is not null)
                    {
                        historyItem.Status = DownloadStatus.Cancelled;
                        historyItem.ErrorMessage = "Descarga cancelada por el usuario.";
                        await _downloadHistoryRepository.UpdateAsync(historyItem, CancellationToken.None);
                        await LoadHistoryAsync();
                    }

                    StatusMessage = $"Descarga cancelada ({completedCount} de {totalItems} completadas).";
                    return;
                }
                catch (Exception ex)
                {
                    if (historyItem is not null)
                    {
                        historyItem.Status = DownloadStatus.Failed;
                        historyItem.ErrorMessage = ex.Message;
                        await _downloadHistoryRepository.UpdateAsync(historyItem, CancellationToken.None);
                        await LoadHistoryAsync();
                    }

                    failedCount++;
                }
            }

            DownloadProgress = 100.0;
            if (failedCount == 0)
            {
                StatusMessage = $"Descarga completada: {completedCount} pistas agregadas a la biblioteca.";
                _notificationService.ShowSuccess("Descarga por lotes completada", StatusMessage);
            }
            else if (completedCount > 0)
            {
                HasError = true;
                StatusMessage = $"Descarga finalizada: {completedCount} completadas, {failedCount} con error.";
                _notificationService.ShowWarning("Descarga con errores parciales", StatusMessage);
            }
            else
            {
                HasError = true;
                StatusMessage = $"No se pudo descargar ninguna pista ({failedCount} con error).";
                _notificationService.ShowError("Error en la descarga", StatusMessage);
            }
        }
        catch (OperationCanceledException)
        {
            StatusMessage = $"Descarga cancelada ({completedCount} de {queue.Count} completadas).";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsBusy))]
    private void Cancel()
    {
        _cts?.Cancel();
    }

    [RelayCommand(CanExecute = nameof(HasDownloadedFile))]
    private void LoadInPlayer()
    {
        if (string.IsNullOrWhiteSpace(DownloadedFilePath))
        {
            return;
        }

        _playerLauncher.LoadTrack(DownloadedFilePath, autoPlay: true);
    }

    [RelayCommand]
    private void ChangeDownloadDirectory()
    {
        string? folder = _fileDialogService.SelectFolder(DownloadDirectory);
        if (string.IsNullOrWhiteSpace(folder))
        {
            return;
        }

        DownloadDirectory = folder;
        _appSettings.DownloadDirectory = folder;
        _appSettings.Save();
    }

    private async Task RegisterDownloadedTrackAsync(
        string sourceUrl,
        string filePath,
        MediaMetadata? metadata,
        CancellationToken ct)
    {
        Track? existing = await _trackRepository.GetTrackByFilePathAsync(filePath, ct);
        if (existing is not null)
        {
            return;
        }

        var track = new Track
        {
            Title = metadata is not null && !string.IsNullOrWhiteSpace(metadata.Title)
                ? metadata.Title
                : Path.GetFileNameWithoutExtension(filePath),
            Artist = metadata?.Channel ?? string.Empty,
            SourceUrl = sourceUrl,
            FilePath = filePath,
            DurationSeconds = metadata is not null ? Math.Max(0, metadata.Duration.TotalSeconds) : 0,
            ThumbnailPath = metadata?.ThumbnailUrl,
            CreatedAt = DateTime.UtcNow
        };

        await _trackRepository.AddTrackAsync(track, ct);
        _libraryNotifier.NotifyChanged();
    }

    [RelayCommand]
    private void RefreshToolsStatus()
    {
        HasMissingTools = !_externalTools.AreAllToolsAvailable;
        MissingToolsMessage = _externalTools.GetMissingToolsMessage();
    }

    [RelayCommand]
    private void PlayHistoryItem(DownloadHistoryItemViewModel? item)
    {
        if (item is null || !item.IsCompleted || string.IsNullOrWhiteSpace(item.FilePath))
        {
            return;
        }

        if (!File.Exists(item.FilePath))
        {
            HasError = true;
            StatusMessage = $"El archivo ya no existe en disco: {item.FilePath}";
            return;
        }

        HasError = false;
        _playerLauncher.LoadTrack(item.FilePath, autoPlay: true);
    }

    [RelayCommand]
    private async Task RetryHistoryItemAsync(DownloadHistoryItemViewModel? item)
    {
        if (item is null || IsBusy || string.IsNullOrWhiteSpace(item.Url))
        {
            return;
        }

        Url = item.Url;
        PreviewMetadata = null;
        _previewRequestUrl = null;
        _previewPlaylistEntries = null;
        await DownloadAsync();
    }

    [RelayCommand(CanExecute = nameof(HasHistory))]
    private async Task ClearHistoryAsync()
    {
        await _downloadHistoryRepository.ClearAsync();
        History = [];
        OnPropertyChanged(nameof(HasHistory));
        OnPropertyChanged(nameof(IsHistoryEmpty));
    }

    private async Task LoadHistoryAsync()
    {
        try
        {
            IReadOnlyList<DownloadHistoryItem> items = await _downloadHistoryRepository.GetAllAsync();
            History = new ObservableCollection<DownloadHistoryItemViewModel>(
                items.Select(item => new DownloadHistoryItemViewModel(item)));
            OnPropertyChanged(nameof(HasHistory));
            OnPropertyChanged(nameof(IsHistoryEmpty));
        }
        catch
        {
            // No bloquear la vista si falla la lectura del historial.
        }
    }

    private static List<string> ParseInputUrls(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        return raw
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool IsDedicatedPlaylistUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            return false;
        }

        return uri.AbsolutePath.Contains("/playlist", StringComparison.OrdinalIgnoreCase)
            && uri.Query.Contains("list=", StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasPlaylistParameter(string url)
    {
        return url.Contains("list=", StringComparison.OrdinalIgnoreCase);
    }

    private bool HasMatchingPreview(string sourceUrl)
    {
        return PreviewMetadata is not null
            && (string.Equals(_previewRequestUrl, sourceUrl, StringComparison.OrdinalIgnoreCase)
                || string.Equals(PreviewMetadata.SourceUrl, sourceUrl, StringComparison.OrdinalIgnoreCase));
    }

    private CancellationToken ResetCancellationTokenSource()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        return _cts.Token;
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
        _appSettings.SettingsChanged -= OnAppSettingsChanged;
        _cts?.Cancel();
        _cts?.Dispose();
    }
}
