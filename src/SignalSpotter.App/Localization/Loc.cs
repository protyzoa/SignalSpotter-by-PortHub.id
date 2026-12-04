using System.ComponentModel;
using System.Globalization;
using System.Resources;

namespace SignalSpotter.App.Localization;

/// <summary>
/// Runtime-switchable UI strings. XAML binds through <see cref="TrExtension"/> (indexer binding), so
/// changing <see cref="Language"/> re-translates every open view without restarting.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();

    /// <summary>Supported UI languages: code → native display name.</summary>
    public static IReadOnlyList<LanguageOption> Languages { get; } =
    [
        new("en", "English"),
        new("id", "Bahasa Indonesia"),
    ];

    private static readonly ResourceManager Resources =
        new("SignalSpotter.App.Resources.Strings", typeof(Loc).Assembly);

    private CultureInfo _culture = CultureInfo.GetCultureInfo("en");

    private Loc() { }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised after the language changed (view models refresh their formatted text).</summary>
    public event EventHandler? LanguageChanged;

    public string this[string key] => Resources.GetString(key, _culture) ?? $"[{key}]";

    /// <summary>Culture used for both strings and number formatting.</summary>
    public CultureInfo Culture => _culture;

    public string Language
    {
        get => _culture.TwoLetterISOLanguageName;
        set
        {
            var code = Normalize(value);
            if (code == Language) return;
            _culture = CultureInfo.GetCultureInfo(code);
            CultureInfo.CurrentUICulture = _culture;
            CultureInfo.DefaultThreadCurrentUICulture = _culture;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Culture)));
            LanguageChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public string Format(string key, params object?[] args) => string.Format(_culture, this[key], args);

    /// <summary>Maps any culture name to a supported language, defaulting to English.</summary>
    public static string Normalize(string? code)
    {
        var two = string.IsNullOrWhiteSpace(code) ? "en" : code.Split('-')[0].ToLowerInvariant();
        return Languages.Any(l => l.Code == two) ? two : "en";
    }

    /// <summary>The language to use on first run: Indonesian on Indonesian Windows, otherwise English.</summary>
    public static string SystemDefault() => Normalize(CultureInfo.InstalledUICulture.Name);
}

public sealed record LanguageOption(string Code, string DisplayName);
