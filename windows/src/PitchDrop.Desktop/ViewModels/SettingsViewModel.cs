using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PitchDrop.Core.Interfaces;
using PitchDrop.Desktop.Services;

namespace PitchDrop.Desktop.ViewModels;

/// <summary>
/// ViewModel de configuración para carpeta de descargas, actualización de <c>yt-dlp</c> y atajos.
/// </summary>
public partial class SettingsViewModel : ObservableObject, IDisposable
{
    private readonly IAppSettingsService _appSettings;
    private readonly IFileDialogService _fileDialogService;
    private readonly IMediaDownloader _mediaDownloader;
    private readonly IExternalToolsService _externalTools;
    private readonly INotificationService _notificationService;
    private CancellationTokenSource? _updateCts;
    private bool _disposed;

    [ObservableProperty]
    private string _downloadDirectory;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UpdateYtDlpCommand), nameof(CancelUpdateCommand))]
    private bool _isUpdatingYtDlp;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUpdateStatus))]
    private string _updateStatusMessage = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(YtDlpStatusText))]
    private bool _isYtDlpAvailable;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FfmpegStatusText))]
    private bool _isFfmpegAvailable;

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="SettingsViewModel"/>.
    /// </summary>
    public SettingsViewModel(
        IAppSettingsService appSettings,
        IFileDialogService fileDialogService,
        IMediaDownloader mediaDownloader,
        IExternalToolsService externalTools,
        INotificationService notificationService)
    {
        _appSettings = appSettings ?? throw new ArgumentNullException(nameof(appSettings));
        _fileDialogService = fileDialogService ?? throw new ArgumentNullException(nameof(fileDialogService));
        _mediaDownloader = mediaDownloader ?? throw new ArgumentNullException(nameof(mediaDownloader));
        _externalTools = externalTools ?? throw new ArgumentNullException(nameof(externalTools));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));

        _downloadDirectory = _appSettings.DownloadDirectory;
        _appSettings.SettingsChanged += OnAppSettingsChanged;

        RefreshToolsStatus();
    }

    /// <summary>
    /// Ruta de la carpeta donde se alojan los binarios externos.
    /// </summary>
    public string ToolsDirectory => _externalTools.ToolsDirectory;

    /// <summary>
    /// Indica si hay un mensaje de estado de actualización para mostrar.
    /// </summary>
    public bool HasUpdateStatus => !string.IsNullOrWhiteSpace(UpdateStatusMessage);

    /// <summary>
    /// Estado legible de <c>yt-dlp.exe</c>.
    /// </summary>
    public string YtDlpStatusText => IsYtDlpAvailable ? "yt-dlp.exe: Disponible" : "yt-dlp.exe: No encontrado";

    /// <summary>
    /// Estado legible de <c>ffmpeg.exe</c>.
    /// </summary>
    public string FfmpegStatusText => IsFfmpegAvailable ? "ffmpeg.exe: Disponible" : "ffmpeg.exe: No encontrado";

    private bool CanUpdateYtDlp() => !IsUpdatingYtDlp;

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
        _notificationService.ShowInfo("Carpeta actualizada", folder);
    }

    [RelayCommand(CanExecute = nameof(CanUpdateYtDlp))]
    private async Task UpdateYtDlpAsync()
    {
        _updateCts?.Cancel();
        _updateCts?.Dispose();
        _updateCts = new CancellationTokenSource();
        CancellationToken ct = _updateCts.Token;

        IsUpdatingYtDlp = true;
        UpdateStatusMessage = "Actualizando yt-dlp (-U)...";

        try
        {
            string output = await _mediaDownloader.UpdateYtDlpAsync(ct);
            UpdateStatusMessage = string.IsNullOrWhiteSpace(output)
                ? "yt-dlp está actualizado."
                : output;
            _notificationService.ShowSuccess("yt-dlp actualizado", "yt-dlp está al día.");
        }
        catch (OperationCanceledException)
        {
            UpdateStatusMessage = "Actualización cancelada.";
        }
        catch (Exception ex)
        {
            UpdateStatusMessage = $"Error al actualizar yt-dlp: {ex.Message}";
            _notificationService.ShowError("Error al actualizar yt-dlp", ex.Message);
        }
        finally
        {
            IsUpdatingYtDlp = false;
            RefreshToolsStatus();
        }
    }

    [RelayCommand(CanExecute = nameof(IsUpdatingYtDlp))]
    private void CancelUpdate()
    {
        _updateCts?.Cancel();
    }

    [RelayCommand]
    private void RefreshToolsStatus()
    {
        IsYtDlpAvailable = _externalTools.IsYtDlpAvailable;
        IsFfmpegAvailable = _externalTools.IsFfmpegAvailable;
    }

    private void OnAppSettingsChanged(object? sender, EventArgs e)
    {
        DownloadDirectory = _appSettings.DownloadDirectory;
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
        _updateCts?.Cancel();
        _updateCts?.Dispose();
    }
}
