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
    private bool _disposed;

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

    private bool CanStartOperation() => !IsBusy && !string.IsNullOrWhiteSpace(Url);

    [RelayCommand(CanExecute = nameof(CanStartOperation))]
    private async Task PreviewAsync()
    {
        string targetUrl = Url.Trim();
        CancellationToken ct = ResetCancellationTokenSource();

        IsBusy = true;
        HasError = false;
        StatusMessage = "Consultando metadatos...";

        try
        {
            MediaMetadata metadata = await _mediaDownloader.GetMetadataAsync(targetUrl, ct);
            PreviewMetadata = metadata;
            StatusMessage = "Metadatos obtenidos correctamente.";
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
        string targetUrl = Url.Trim();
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

        bool hasMatchingPreview = HasMatchingPreview(targetUrl);
        DownloadHistoryItem? historyItem = null;

        try
        {
            historyItem = await _downloadHistoryRepository.AddAsync(new DownloadHistoryItem
            {
                Url = targetUrl,
                Title = hasMatchingPreview && !string.IsNullOrWhiteSpace(PreviewMetadata!.Title)
                    ? PreviewMetadata.Title
                    : targetUrl,
                Artist = hasMatchingPreview ? PreviewMetadata!.Channel : string.Empty,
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
            await RegisterDownloadedTrackAsync(targetUrl, filePath, ct);

            historyItem.Title = hasMatchingPreview && !string.IsNullOrWhiteSpace(PreviewMetadata!.Title)
                ? PreviewMetadata.Title
                : Path.GetFileNameWithoutExtension(filePath);
            historyItem.Artist = hasMatchingPreview ? PreviewMetadata!.Channel : string.Empty;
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

    private async Task RegisterDownloadedTrackAsync(string sourceUrl, string filePath, CancellationToken ct)
    {
        Track? existing = await _trackRepository.GetTrackByFilePathAsync(filePath, ct);
        if (existing is not null)
        {
            return;
        }

        bool hasMatchingPreview = PreviewMetadata is not null
            && (string.Equals(PreviewMetadata.SourceUrl, sourceUrl, StringComparison.OrdinalIgnoreCase)
                || string.Equals(Url.Trim(), sourceUrl, StringComparison.OrdinalIgnoreCase));

        var track = new Track
        {
            Title = hasMatchingPreview && !string.IsNullOrWhiteSpace(PreviewMetadata!.Title)
                ? PreviewMetadata.Title
                : Path.GetFileNameWithoutExtension(filePath),
            Artist = hasMatchingPreview ? PreviewMetadata!.Channel : string.Empty,
            SourceUrl = sourceUrl,
            FilePath = filePath,
            DurationSeconds = hasMatchingPreview ? Math.Max(0, PreviewMetadata!.Duration.TotalSeconds) : 0,
            ThumbnailPath = hasMatchingPreview ? PreviewMetadata!.ThumbnailUrl : null,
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

    private bool HasMatchingPreview(string sourceUrl)
    {
        return PreviewMetadata is not null
            && (string.Equals(PreviewMetadata.SourceUrl, sourceUrl, StringComparison.OrdinalIgnoreCase)
                || string.Equals(Url.Trim(), sourceUrl, StringComparison.OrdinalIgnoreCase));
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
