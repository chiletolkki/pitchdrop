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
    public bool IsAdvancedMode { get; set; }

    /// <inheritdoc />
    public int? LastPlaylistId { get; set; }

    /// <inheritdoc />
    public string? LastTrackFilePath { get; set; }

    /// <inheritdoc />
    public double VolumePercent { get; set; } = 100.0;

    /// <inheritdoc />
    public List<string> PracticeCardOrder { get; set; } = ["Loop", "SpeedTrainer", "CountIn", "Equalizer"];

    /// <inheritdoc />
    public double[] EqBandGains { get; set; } = new double[7];

    /// <inheritdoc />
    public bool IsVocalRemoverEnabled { get; set; }

    /// <inheritdoc />
    public bool IsPlaylistPanelVisible { get; set; } = true;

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
                : DownloadDirectory,
            IsAdvancedMode = IsAdvancedMode,
            LastPlaylistId = LastPlaylistId,
            LastTrackFilePath = LastTrackFilePath,
            VolumePercent = Math.Clamp(VolumePercent, 0.0, 100.0),
            PracticeCardOrder = PracticeCardOrder is { Count: > 0 }
                ? [.. PracticeCardOrder]
                : ["Loop", "SpeedTrainer", "CountIn", "Equalizer"],
            EqBandGains = NormalizeEqGains(EqBandGains),
            IsVocalRemoverEnabled = IsVocalRemoverEnabled,
            IsPlaylistPanelVisible = IsPlaylistPanelVisible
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

            if (data is not null)
            {
                IsAdvancedMode = data.IsAdvancedMode;
                LastPlaylistId = data.LastPlaylistId;
                LastTrackFilePath = data.LastTrackFilePath;
                if (data.VolumePercent.HasValue)
                {
                    VolumePercent = Math.Clamp(data.VolumePercent.Value, 0.0, 100.0);
                }

                if (data.PracticeCardOrder is { Count: > 0 })
                {
                    PracticeCardOrder = [.. data.PracticeCardOrder];
                }

                if (data.EqBandGains is { Length: > 0 })
                {
                    EqBandGains = NormalizeEqGains(data.EqBandGains);
                }

                IsVocalRemoverEnabled = data.IsVocalRemoverEnabled;
                if (data.IsPlaylistPanelVisible.HasValue)
                {
                    IsPlaylistPanelVisible = data.IsPlaylistPanelVisible.Value;
                }
            }
        }
        catch
        {
            DownloadDirectory = _defaultDownloadDirectory;
        }
    }

    private static double[] NormalizeEqGains(double[]? gains)
    {
        double[] normalized = new double[7];
        if (gains is null)
        {
            return normalized;
        }

        int count = Math.Min(gains.Length, 7);
        for (int i = 0; i < count; i++)
        {
            normalized[i] = Math.Clamp(gains[i], -12.0, 12.0);
        }

        return normalized;
    }

    private sealed class SettingsData
    {
        public string? DownloadDirectory { get; set; }
        public bool IsAdvancedMode { get; set; }
        public int? LastPlaylistId { get; set; }
        public string? LastTrackFilePath { get; set; }
        public double? VolumePercent { get; set; }
        public List<string>? PracticeCardOrder { get; set; }
        public double[]? EqBandGains { get; set; }
        public bool IsVocalRemoverEnabled { get; set; }
        public bool? IsPlaylistPanelVisible { get; set; }
    }
}
