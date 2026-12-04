using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using SignalSpotter.Core.Signals;

namespace SignalSpotter.App.Services;

public enum AppTheme
{
    System,
    Dark,
    Light,
}

/// <summary>User preferences, persisted as JSON in %APPDATA%\SignalSpotter\settings.json.</summary>
public sealed record AppSettings
{
    /// <summary>"en" or "id"; null means "pick from Windows on first run".</summary>
    public string? Language { get; init; }

    public AppTheme Theme { get; init; } = AppTheme.Dark;

    public DistanceSettings Distance { get; init; } = new();

    public double SmoothingAlpha { get; init; } = 0.35;

    public bool ShowWifi { get; init; } = true;

    public bool ShowBle { get; init; } = true;

    /// <summary>Radar zoom: distance of the outer ring in meters.</summary>
    public double RadarRange { get; init; } = SignalSpotter.Core.Radar.RadarMath.DefaultMaxMeters;

    /// <summary>Per-signal 1 m calibration: signal id → measured RSSI at 1 m (dBm). Treat as immutable; replace to change.</summary>
    public IReadOnlyDictionary<string, double> Calibrations { get; init; } = new Dictionary<string, double>();

    /// <summary>Detector sound in Hunt mode.</summary>
    public bool HuntSound { get; init; }

    /// <summary>App-owned copy of the user's custom beep (under %APPDATA%\SignalSpotter\sounds); null = built-in tone.</summary>
    public string? CustomBeepPath { get; init; }

    /// <summary>Original file name of the custom beep, for display.</summary>
    public string? CustomBeepName { get; init; }
}

/// <summary>Loads and saves <see cref="AppSettings"/>. A missing or corrupt file yields defaults.</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public SettingsStore(string? path = null)
    {
        FilePath = path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SignalSpotter", "settings.json");
    }

    public string FilePath { get; }

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Json) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // Fall back to defaults; the next save overwrites the bad file.
        }
        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(settings, Json));
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Settings are a convenience; never crash the app over them.
        }
    }
}
