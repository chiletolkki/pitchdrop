using System.IO;
using System.Windows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PitchDrop.Audio;
using PitchDrop.Core.Interfaces;
using PitchDrop.Core.Services;
using PitchDrop.Data;
using PitchDrop.Desktop.Services;
using PitchDrop.Desktop.ViewModels;
using PitchDrop.Desktop.Views.Pages;
using PitchDrop.Desktop.Views.Windows;
using PitchDrop.Downloader;
using Wpf.Ui;
using Wpf.Ui.Abstractions;
using Wpf.Ui.Appearance;

namespace PitchDrop.Desktop;

/// <summary>
/// Punto de entrada de la aplicación WPF con configuración de inyección de dependencias.
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _serviceProvider;

    /// <inheritdoc />
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Aplicar acento azul eléctrico vibrante (#3B82F6) sobre el tema oscuro
        ApplicationAccentColorManager.Apply(
            System.Windows.Media.Color.FromRgb(0x3B, 0x82, 0xF6),
            ApplicationTheme.Dark);

        var services = new ServiceCollection();
        ConfigureServices(services);
        _serviceProvider = services.BuildServiceProvider();

        InitializeDatabase(_serviceProvider);

        var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }

    /// <inheritdoc />
    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        // Navegación y notificaciones WPF-UI
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<INavigationViewPageProvider, ServiceProviderPageProvider>();
        services.AddSingleton<ISnackbarService, SnackbarService>();
        services.AddSingleton<INotificationService, NotificationService>();

        // Ventana principal
        services.AddSingleton<MainWindow>();
        services.AddSingleton<MainWindowViewModel>();

        // Servicios de Fase 1 (Audio y diálogos)
        services.AddSingleton<IAudioEngine, NAudioEngine>();
        services.AddSingleton<ICountInService, CountInClickService>();
        services.AddSingleton<IWaveformGenerator, WaveformGenerator>();
        services.AddSingleton<IFileDialogService, FileDialogService>();

        // Servicios de Fase 2 (Descargas y configuración)
        services.AddSingleton<IExternalToolsService, ExternalToolsService>();
        services.AddSingleton<IAppSettingsService, AppSettingsService>();
        services.AddSingleton<IPlayerLauncher, PlayerLauncher>();
        services.AddSingleton<IDownloaderLauncher, DownloaderLauncher>();
        services.AddSingleton<IMediaDownloader>(sp =>
            new YtDlpDownloader(sp.GetRequiredService<IExternalToolsService>().ToolsDirectory));

        // Servicios de Fase 3 (Base de datos SQLite y biblioteca)
        string appDataRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PitchDrop");
        Directory.CreateDirectory(appDataRoot);
        string dbPath = Path.Combine(appDataRoot, "pitchdrop.db");

        services.AddDbContextFactory<PitchDropDbContext>(options =>
            options.UseSqlite($"Data Source={dbPath}"));
        services.AddSingleton<ITrackRepository, TrackRepository>();
        services.AddSingleton<IDownloadHistoryRepository, DownloadHistoryRepository>();
        services.AddSingleton<IPlaylistRepository, PlaylistRepository>();
        services.AddSingleton<IPlaybackQueueService, PlaybackQueueService>();
        services.AddSingleton<ILibraryNotifier, LibraryNotifier>();
        services.AddSingleton<IPlaylistNotifier, PlaylistNotifier>();

        // Páginas y ViewModels
        services.AddSingleton<PlayerPage>();
        services.AddSingleton<PlayerViewModel>();
        services.AddSingleton<DownloaderPage>();
        services.AddSingleton<DownloaderViewModel>();
        services.AddSingleton<LibraryPage>();
        services.AddSingleton<LibraryViewModel>();
        services.AddSingleton<PlaylistsPage>();
        services.AddSingleton<PlaylistsViewModel>();
        services.AddSingleton<SettingsPage>();
        services.AddSingleton<SettingsViewModel>();

        // Servicios de Fase 4 (Exportación offline)
        services.AddSingleton<IAudioExporter>(sp =>
            new AudioExporter(sp.GetRequiredService<IExternalToolsService>().ToolsDirectory));
    }

    private static void InitializeDatabase(IServiceProvider serviceProvider)
    {
        var factory = serviceProvider.GetRequiredService<IDbContextFactory<PitchDropDbContext>>();
        using PitchDropDbContext db = factory.CreateDbContext();
        db.Database.Migrate();
    }
}
