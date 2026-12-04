using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using SignalSpotter.App.Localization;
using SignalSpotter.App.Services;

namespace SignalSpotter.App.ViewModels;

/// <summary>Settings → Detector sound: use a custom beep file or the built-in tone.</summary>
public sealed partial class MainViewModel
{
    private readonly CustomSoundStore _sounds = new();

    /// <summary>Last validation problem, kept as key + args so it re-translates on a language switch.</summary>
    private (string Key, object?[] Args)? _beepError;

    public bool HasCustomBeep => _settings.CustomBeepPath is not null;

    public string BeepSoundName => _settings.CustomBeepName ?? Loc.Instance["Sound_Default"];

    public string BeepError => _beepError is { } e ? Loc.Instance.Format(e.Key, e.Args) : "";

    public bool HasBeepError => _beepError is not null;

    /// <summary>Applies the stored custom beep at startup; falls back to the built-in tone if the copy is gone.</summary>
    private void InitBeepSound()
    {
        if (_settings.CustomBeepPath is { } path && File.Exists(path))
        {
            _beeper.CustomSoundPath = path;
        }
        else if (_settings.CustomBeepPath is not null)
        {
            _settings = _settings with { CustomBeepPath = null, CustomBeepName = null };
            _store.Save(_settings);
        }
    }

    [RelayCommand]
    private async Task ChooseBeepFileAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = Loc.Instance["Settings_Sound"],
            Filter = $"{Loc.Instance["Sound_FileFilter"]} (*.wav;*.mp3)|*.wav;*.mp3",
            CheckFileExists = true,
        };
        if (dialog.ShowDialog() != true) return;

        var (rejection, duration) = await _sounds.ValidateAsync(dialog.FileName);
        if (rejection != SoundRejection.None)
        {
            SetBeepError(rejection switch
            {
                SoundRejection.UnsupportedType or SoundRejection.Unreadable => ("Sound_ErrorUnreadable", []),
                SoundRejection.TooLarge => ("Sound_ErrorTooLarge", [CustomSoundStore.MaxBytes / (1024 * 1024)]),
                _ => ("Sound_ErrorTooLong", [duration?.TotalSeconds ?? 0, CustomSoundStore.MaxDuration.TotalSeconds]),
            });
            return;
        }

        try
        {
            _beeper.CustomSoundPath = null; // release the previous copy before replacing it
            var copy = _sounds.Import(dialog.FileName);
            _sounds.DeleteAllExcept(copy);
            _settings = _settings with { CustomBeepPath = copy, CustomBeepName = Path.GetFileName(dialog.FileName) };
            _store.Save(_settings);
            _beeper.CustomSoundPath = copy;
            SetBeepError(null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _beeper.CustomSoundPath = _settings.CustomBeepPath;
            SetBeepError(("Sound_ErrorUnreadable", []));
        }
        OnBeepSoundChanged();
    }

    [RelayCommand]
    private void TestBeep() => _beeper.PlayOnce();

    [RelayCommand]
    private void ResetBeep()
    {
        _beeper.CustomSoundPath = null;
        _sounds.DeleteAllExcept(null);
        _settings = _settings with { CustomBeepPath = null, CustomBeepName = null };
        _store.Save(_settings);
        SetBeepError(null);
        OnBeepSoundChanged();
    }

    private void SetBeepError((string Key, object?[] Args)? error)
    {
        _beepError = error;
        OnPropertyChanged(nameof(BeepError));
        OnPropertyChanged(nameof(HasBeepError));
    }

    private void OnBeepSoundChanged()
    {
        OnPropertyChanged(nameof(HasCustomBeep));
        OnPropertyChanged(nameof(BeepSoundName));
    }
}
