using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PitchDrop.Desktop.Services;
using PitchDrop.Desktop.Views.Pages;
using Wpf.Ui.Controls;

namespace PitchDrop.Desktop.ViewModels;

/// <summary>
/// ViewModel de la ventana principal que expone los elementos de navegación lateral,
/// mini-reproductor global, atajos globales y manejo de Drag &amp; Drop.
/// </summary>
public partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly IPlayerLauncher _playerLauncher;
    private readonly IDownloaderLauncher _downloaderLauncher;
    private bool _disposed;

    [ObservableProperty]
    private string _applicationTitle = "PitchDrop";

    [ObservableProperty]
    private bool _hasMissingTools;

    [ObservableProperty]
    private string _missingToolsMessage = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowMiniPlayer))]
    private bool _isOnPlayerPage = true;

    /// <summary>
    /// ViewModel del reproductor compartido para el mini-reproductor global.
    /// </summary>
    public PlayerViewModel Player { get; }

    /// <summary>
    /// Indica si debe mostrarse el mini-reproductor en la parte inferior de la ventana.
    /// </summary>
    public bool ShowMiniPlayer => !IsOnPlayerPage && Player.HasTrack;

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="MainWindowViewModel"/>.
    /// </summary>
    /// <param name="externalToolsService">Servicio de verificación de binarios externos.</param>
    /// <param name="playerLauncher">Servicio de control y lanzamiento del reproductor.</param>
    /// <param name="downloaderLauncher">Servicio de lanzamiento del módulo de descargas.</param>
    /// <param name="player">ViewModel compartido del reproductor.</param>
    public MainWindowViewModel(
        IExternalToolsService externalToolsService,
        IPlayerLauncher playerLauncher,
        IDownloaderLauncher downloaderLauncher,
        PlayerViewModel player)
    {
        ArgumentNullException.ThrowIfNull(externalToolsService);
        _playerLauncher = playerLauncher ?? throw new ArgumentNullException(nameof(playerLauncher));
        _downloaderLauncher = downloaderLauncher ?? throw new ArgumentNullException(nameof(downloaderLauncher));
        Player = player ?? throw new ArgumentNullException(nameof(player));

        HasMissingTools = !externalToolsService.AreAllToolsAvailable;
        MissingToolsMessage = externalToolsService.GetMissingToolsMessage();

        Player.PropertyChanged += OnPlayerPropertyChanged;
    }

    private void OnPlayerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerViewModel.HasTrack))
        {
            OnPropertyChanged(nameof(ShowMiniPlayer));
        }
    }

    /// <summary>
    /// Elementos principales del menú lateral de navegación.
    /// </summary>
    public ObservableCollection<object> MenuItems { get; } =
    [
        new NavigationViewItem
        {
            Content = "Reproductor",
            Icon = new SymbolIcon { Symbol = SymbolRegular.Play24, Foreground = new SolidColorBrush(Color.FromRgb(0x22, 0xD3, 0xEE)) },
            TargetPageType = typeof(PlayerPage)
        },
        new NavigationViewItem
        {
            Content = "Descargas",
            Icon = new SymbolIcon { Symbol = SymbolRegular.ArrowDownload24, Foreground = new SolidColorBrush(Color.FromRgb(0x34, 0xD3, 0x99)) },
            TargetPageType = typeof(DownloaderPage)
        },
        new NavigationViewItem
        {
            Content = "Biblioteca",
            Icon = new SymbolIcon { Symbol = SymbolRegular.Library24, Foreground = new SolidColorBrush(Color.FromRgb(0xA7, 0x8B, 0xFA)) },
            TargetPageType = typeof(LibraryPage)
        },
        new NavigationViewItem
        {
            Content = "Playlists",
            Icon = new SymbolIcon { Symbol = SymbolRegular.AppsList24, Foreground = new SolidColorBrush(Color.FromRgb(0xF4, 0x72, 0xB6)) },
            TargetPageType = typeof(PlaylistsPage)
        }
    ];

    /// <summary>
    /// Elementos del pie del menú lateral de navegación.
    /// </summary>
    public ObservableCollection<object> FooterMenuItems { get; } =
    [
        new NavigationViewItem
        {
            Content = "Configuración",
            Icon = new SymbolIcon { Symbol = SymbolRegular.Settings24, Foreground = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24)) },
            TargetPageType = typeof(SettingsPage)
        }
    ];

    [RelayCommand]
    private void TogglePlayPause() => _playerLauncher.TogglePlayPause();

    [RelayCommand]
    private void StopPlayback() => _playerLauncher.Stop();

    [RelayCommand]
    private void SeekBackward() => _playerLauncher.SeekRelative(TimeSpan.FromSeconds(-5));

    [RelayCommand]
    private void SeekForward() => _playerLauncher.SeekRelative(TimeSpan.FromSeconds(5));

    [RelayCommand]
    private void SeekBackwardLong() => _playerLauncher.SeekRelative(TimeSpan.FromSeconds(-10));

    [RelayCommand]
    private void SeekForwardLong() => _playerLauncher.SeekRelative(TimeSpan.FromSeconds(10));

    [RelayCommand]
    private void SeekToPercent(double ratio) => _playerLauncher.SeekToPercent(ratio);

    [RelayCommand]
    private void IncreaseVolume() => _playerLauncher.AdjustVolume(5.0);

    [RelayCommand]
    private void DecreaseVolume() => _playerLauncher.AdjustVolume(-5.0);

    [RelayCommand]
    private void ToggleMute() => _playerLauncher.ToggleMute();

    [RelayCommand]
    private void IncreaseTempo() => _playerLauncher.AdjustTempo(5.0);

    [RelayCommand]
    private void DecreaseTempo() => _playerLauncher.AdjustTempo(-5.0);

    [RelayCommand]
    private void NextTrack() => _playerLauncher.NextTrack();

    [RelayCommand]
    private void PreviousTrack() => _playerLauncher.PreviousTrack();

    [RelayCommand]
    private void IncreasePitch() => _playerLauncher.AdjustPitch(1.0);

    [RelayCommand]
    private void DecreasePitch() => _playerLauncher.AdjustPitch(-1.0);

    [RelayCommand]
    private void SetLoopA() => _playerLauncher.SetLoopA();

    [RelayCommand]
    private void SetLoopB() => _playerLauncher.SetLoopB();

    [RelayCommand]
    private void HandleDroppedFile(string? filePath)
    {
        if (!string.IsNullOrWhiteSpace(filePath))
        {
            _playerLauncher.LoadTrack(filePath, autoPlay: true);
        }
    }

    [RelayCommand]
    private void OpenPlayer() => _playerLauncher.OpenPlayer();

    [RelayCommand]
    private void HandleDroppedUrl(string? url)
    {
        if (!string.IsNullOrWhiteSpace(url))
        {
            _downloaderLauncher.OpenUrl(url, autoPreview: true);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Player.PropertyChanged -= OnPlayerPropertyChanged;
    }
}
