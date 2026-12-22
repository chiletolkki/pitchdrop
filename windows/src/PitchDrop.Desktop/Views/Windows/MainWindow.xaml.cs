using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using PitchDrop.Desktop.ViewModels;
using PitchDrop.Desktop.Views.Pages;
using Wpf.Ui;
using Wpf.Ui.Abstractions;
using Wpf.Ui.Controls;

namespace PitchDrop.Desktop.Views.Windows;

/// <summary>
/// Ventana principal de la aplicación con estética Fluent Design, navegación lateral,
/// atajos de teclado globales y soporte de Drag &amp; Drop.
/// </summary>
public partial class MainWindow : FluentWindow
{
    private static readonly HashSet<string> SupportedAudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".m4a", ".wav", ".aac", ".wma", ".flac", ".ogg"
    };

    private readonly INavigationService _navigationService;

    /// <summary>
    /// ViewModel asociado a la ventana principal.
    /// </summary>
    public MainWindowViewModel ViewModel { get; }

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="MainWindow"/>.
    /// </summary>
    public MainWindow(
        MainWindowViewModel viewModel,
        INavigationService navigationService,
        INavigationViewPageProvider pageProvider,
        ISnackbarService snackbarService)
    {
        ViewModel = viewModel;
        _navigationService = navigationService;
        DataContext = this;

        InitializeComponent();

        snackbarService.SetSnackbarPresenter(RootSnackbarPresenter);
        RootNavigation.SetPageProviderService(pageProvider);
        _navigationService.SetNavigationControl(RootNavigation);
        RootNavigation.Navigated += OnRootNavigationNavigated;

        Loaded += OnLoaded;
    }

    private void OnRootNavigationNavigated(NavigationView sender, NavigatedEventArgs args)
    {
        ViewModel.IsOnPlayerPage = args.Page is PlayerPage;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        _navigationService.Navigate(typeof(PlayerPage));
    }

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (IsTextInputElement(e.OriginalSource) || IsTextInputElement(Keyboard.FocusedElement))
        {
            return;
        }

        ModifierKeys modifiers = Keyboard.Modifiers;

        if (modifiers == ModifierKeys.None)
        {
            if (e.Key >= Key.D0 && e.Key <= Key.D9)
            {
                ViewModel.SeekToPercentCommand.Execute((e.Key - Key.D0) * 0.1);
                e.Handled = true;
                return;
            }

            if (e.Key >= Key.NumPad0 && e.Key <= Key.NumPad9)
            {
                ViewModel.SeekToPercentCommand.Execute((e.Key - Key.NumPad0) * 0.1);
                e.Handled = true;
                return;
            }

            switch (e.Key)
            {
                case Key.Space:
                case Key.K:
                    ViewModel.TogglePlayPauseCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.Left:
                    ViewModel.SeekBackwardCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.Right:
                    ViewModel.SeekForwardCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.J:
                    ViewModel.SeekBackwardLongCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.L:
                    ViewModel.SeekForwardLongCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.Home:
                    ViewModel.SeekToPercentCommand.Execute(0.0);
                    e.Handled = true;
                    break;
                case Key.End:
                    ViewModel.SeekToPercentCommand.Execute(1.0);
                    e.Handled = true;
                    break;
                case Key.M:
                    ViewModel.ToggleMuteCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.Up:
                    if (!IsInsideSelector(e.OriginalSource) && !IsInsideSelector(Keyboard.FocusedElement))
                    {
                        ViewModel.IncreaseVolumeCommand.Execute(null);
                        e.Handled = true;
                    }
                    break;
                case Key.Down:
                    if (!IsInsideSelector(e.OriginalSource) && !IsInsideSelector(Keyboard.FocusedElement))
                    {
                        ViewModel.DecreaseVolumeCommand.Execute(null);
                        e.Handled = true;
                    }
                    break;
                case Key.A:
                    ViewModel.SetLoopACommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.B:
                    ViewModel.SetLoopBCommand.Execute(null);
                    e.Handled = true;
                    break;
            }
        }
        else if (modifiers == ModifierKeys.Shift)
        {
            switch (e.Key)
            {
                case Key.N:
                    ViewModel.NextTrackCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.P:
                    ViewModel.PreviousTrackCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.OemPeriod:
                    ViewModel.IncreaseTempoCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.OemComma:
                    ViewModel.DecreaseTempoCommand.Execute(null);
                    e.Handled = true;
                    break;
            }
        }
        else if (modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.Up:
                    ViewModel.IncreasePitchCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.Down:
                    ViewModel.DecreasePitchCommand.Execute(null);
                    e.Handled = true;
                    break;
            }
        }
    }

    private void MainWindow_DragOver(object sender, DragEventArgs e)
    {
        if (TryGetSupportedAudioFile(e.Data, out _))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
            return;
        }

        if (!IsTextInputElement(e.OriginalSource) && TryGetDroppedUrl(e.Data, out _))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
            return;
        }

        if (!IsTextInputElement(e.OriginalSource))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
        }
    }

    private void MainWindow_Drop(object sender, DragEventArgs e)
    {
        if (TryGetSupportedAudioFile(e.Data, out string? audioFile))
        {
            ViewModel.HandleDroppedFileCommand.Execute(audioFile);
            e.Handled = true;
            return;
        }

        if (!IsTextInputElement(e.OriginalSource) && TryGetDroppedUrl(e.Data, out string? url))
        {
            ViewModel.HandleDroppedUrlCommand.Execute(url);
            e.Handled = true;
        }
    }

    private static bool TryGetSupportedAudioFile(IDataObject data, out string? filePath)
    {
        filePath = null;
        if (!data.GetDataPresent(DataFormats.FileDrop))
        {
            return false;
        }

        if (data.GetData(DataFormats.FileDrop) is not string[] files)
        {
            return false;
        }

        filePath = files.FirstOrDefault(path =>
            !string.IsNullOrWhiteSpace(path)
            && File.Exists(path)
            && SupportedAudioExtensions.Contains(Path.GetExtension(path)));

        return filePath is not null;
    }

    private static bool TryGetDroppedUrl(IDataObject data, out string? url)
    {
        url = null;
        string? raw = null;

        if (data.GetDataPresent(DataFormats.UnicodeText))
        {
            raw = data.GetData(DataFormats.UnicodeText) as string;
        }
        else if (data.GetDataPresent(DataFormats.Text))
        {
            raw = data.GetData(DataFormats.Text) as string;
        }

        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        string candidate = raw.Trim().Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim()
            ?? string.Empty;

        if (Uri.TryCreate(candidate, UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            url = uri.ToString();
            return true;
        }

        return false;
    }

    private static bool IsInsideSelector(object? element)
    {
        DependencyObject? current = element as DependencyObject;
        while (current is not null)
        {
            if (current is Selector)
            {
                return true;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return false;
    }

    private static bool IsTextInputElement(object? element)
    {
        DependencyObject? current = element as DependencyObject;
        while (current is not null)
        {
            if (current is TextBoxBase
                or System.Windows.Controls.PasswordBox
                or System.Windows.Controls.RichTextBox)
            {
                return true;
            }

            if (current is ComboBox { IsEditable: true })
            {
                return true;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return false;
    }
}
