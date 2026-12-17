using PitchDrop.Desktop.ViewModels;
using PitchDrop.Desktop.Views.Pages;
using Wpf.Ui;

namespace PitchDrop.Desktop.Services;

/// <summary>
/// Implementación de <see cref="IDownloaderLauncher"/> que abre la URL en <see cref="DownloaderViewModel"/>
/// y navega a <see cref="DownloaderPage"/>.
/// </summary>
public sealed class DownloaderLauncher(DownloaderViewModel downloaderViewModel, INavigationService navigationService)
    : IDownloaderLauncher
{
    private readonly DownloaderViewModel _downloaderViewModel =
        downloaderViewModel ?? throw new ArgumentNullException(nameof(downloaderViewModel));

    private readonly INavigationService _navigationService =
        navigationService ?? throw new ArgumentNullException(nameof(navigationService));

    /// <inheritdoc />
    public void OpenUrl(string url, bool autoPreview = true)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        _downloaderViewModel.Url = url.Trim();
        _navigationService.Navigate(typeof(DownloaderPage));

        if (autoPreview && _downloaderViewModel.PreviewCommand.CanExecute(null))
        {
            _downloaderViewModel.PreviewCommand.Execute(null);
        }
    }
}
