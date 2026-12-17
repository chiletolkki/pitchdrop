using System.Windows;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace PitchDrop.Desktop.Services;

/// <summary>
/// Implementación de <see cref="INotificationService"/> sobre <see cref="ISnackbarService"/> de WPF-UI.
/// </summary>
public sealed class NotificationService(ISnackbarService snackbarService) : INotificationService
{
    private readonly ISnackbarService _snackbarService =
        snackbarService ?? throw new ArgumentNullException(nameof(snackbarService));

    /// <inheritdoc />
    public void ShowSuccess(string title, string message, int durationSeconds = 3)
        => Show(title, message, ControlAppearance.Success, SymbolRegular.CheckmarkCircle24, durationSeconds);

    /// <inheritdoc />
    public void ShowInfo(string title, string message, int durationSeconds = 3)
        => Show(title, message, ControlAppearance.Secondary, SymbolRegular.Info24, durationSeconds);

    /// <inheritdoc />
    public void ShowWarning(string title, string message, int durationSeconds = 4)
        => Show(title, message, ControlAppearance.Caution, SymbolRegular.Warning24, durationSeconds);

    /// <inheritdoc />
    public void ShowError(string title, string message, int durationSeconds = 5)
        => Show(title, message, ControlAppearance.Danger, SymbolRegular.ErrorCircle24, durationSeconds);

    private void Show(
        string title,
        string message,
        ControlAppearance appearance,
        SymbolRegular symbol,
        int durationSeconds)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
        {
            return;
        }

        void DispatchShow()
        {
            if (_snackbarService.GetSnackbarPresenter() is null)
            {
                return;
            }

            _snackbarService.Show(
                title,
                message,
                appearance,
                new SymbolIcon(symbol),
                TimeSpan.FromSeconds(Math.Max(1, durationSeconds)));
        }

        if (dispatcher.CheckAccess())
        {
            DispatchShow();
            return;
        }

        _ = dispatcher.BeginInvoke(DispatchShow);
    }
}
