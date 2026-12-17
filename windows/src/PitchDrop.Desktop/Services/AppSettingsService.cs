using System.IO;
using System.Text.Json;

namespace PitchDrop.Desktop.Services;

/// <summary>
/// Implementación de <see cref="IAppSettingsService"/> que persiste la configuración en
/// <c>%LocalAppData%\PitchDrop\settings.json</c>.
/// </summary>
public sealed class AppSettingsService : IAppSettingsService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _settingsFilePath;
    private readonly string _defaultDownloadDirectory;

    /// <summary>
    /// Inicializa una nueva instancia de <see cref="AppSettingsService"/> cargando la configuración existente.
    /// </summary>
    public AppSettingsService()
    {
        string appDataRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PitchDrop");

        _settingsFilePath = Path.Combine(appDataRoot, "settings.json");
        _defaultDownloadDirectory = Path.Combine(appDataRoot, "Library");
        DownloadDirectory = _defaultDownloadDirectory;

        Load();
    }

    /// <inheritdoc />
    public string DownloadDirectory { get; set; }

    /// <inheritdoc />
    public event EventHandler? SettingsChanged;

    /// <inheritdoc />
    public void Save()
    {
        string? directory = Path.GetDirectoryName(_settingsFilePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var data = new SettingsData
        {
            DownloadDirectory = string.IsNullOrWhiteSpace(DownloadDirectory)
                ? _defaultDownloadDirectory
                : DownloadDirectory
        };

        string json = JsonSerializer.Serialize(data, SerializerOptions);
        File.WriteAllText(_settingsFilePath, json);
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Load()
    {
        if (!File.Exists(_settingsFilePath))
        {
            return;
        }

        try
        {
            string json = File.ReadAllText(_settingsFilePath);
            SettingsData? data = JsonSerializer.Deserialize<SettingsData>(json);
            if (!string.IsNullOrWhiteSpace(data?.DownloadDirectory))
            {
                DownloadDirectory = data.DownloadDirectory;
            }
        }
        catch
        {
            DownloadDirectory = _defaultDownloadDirectory;
        }
    }

    private sealed class SettingsData
    {
        public string? DownloadDirectory { get; set; }
    }
}
