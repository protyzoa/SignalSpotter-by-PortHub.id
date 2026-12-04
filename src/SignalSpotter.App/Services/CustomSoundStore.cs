using System.IO;
using System.Windows.Media;

namespace SignalSpotter.App.Services;

/// <summary>Why a sound file was rejected.</summary>
public enum SoundRejection
{
    None,
    UnsupportedType,
    TooLarge,
    TooLong,
    Unreadable,
}

/// <summary>
/// Validates a user-chosen beep and keeps an app-owned copy in %APPDATA%\SignalSpotter\sounds,
/// so the sound keeps working if the original file is moved or deleted.
/// </summary>
public sealed class CustomSoundStore
{
    public const long MaxBytes = 5 * 1024 * 1024;
    public static readonly TimeSpan MaxDuration = TimeSpan.FromSeconds(3);
    public static readonly string[] Extensions = [".wav", ".mp3"];

    public CustomSoundStore(string? folder = null)
    {
        Folder = folder ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SignalSpotter", "sounds");
    }

    public string Folder { get; }

    /// <summary>
    /// Checks type, size and that Windows can actually decode it (and how long it is).
    /// Must run on the UI thread (uses a WPF <see cref="MediaPlayer"/>).
    /// </summary>
    public async Task<(SoundRejection Rejection, TimeSpan? Duration)> ValidateAsync(string path)
    {
        if (!Extensions.Contains(Path.GetExtension(path).ToLowerInvariant()))
            return (SoundRejection.UnsupportedType, null);
        var info = new FileInfo(path);
        if (!info.Exists) return (SoundRejection.Unreadable, null);
        if (info.Length > MaxBytes) return (SoundRejection.TooLarge, null);

        var duration = await ProbeDurationAsync(path);
        if (duration is null) return (SoundRejection.Unreadable, null);
        if (duration > MaxDuration) return (SoundRejection.TooLong, duration);
        return (SoundRejection.None, duration);
    }

    /// <summary>Copies the file into the app folder under a fresh name and returns the copy's path.</summary>
    public string Import(string sourcePath)
    {
        Directory.CreateDirectory(Folder);
        var target = Path.Combine(Folder, $"custom-beep-{DateTime.UtcNow:yyyyMMddHHmmssfff}{Path.GetExtension(sourcePath).ToLowerInvariant()}");
        File.Copy(sourcePath, target, overwrite: true);
        return target;
    }

    /// <summary>Deletes stored custom beeps except <paramref name="keep"/> (best effort: a file may still be open).</summary>
    public void DeleteAllExcept(string? keep)
    {
        if (!Directory.Exists(Folder)) return;
        foreach (var file in Directory.EnumerateFiles(Folder, "custom-beep-*"))
        {
            if (keep is not null && string.Equals(Path.GetFullPath(file), Path.GetFullPath(keep), StringComparison.OrdinalIgnoreCase))
                continue;
            try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private static async Task<TimeSpan?> ProbeDurationAsync(string path)
    {
        var player = new MediaPlayer { Volume = 0 };
        var done = new TaskCompletionSource<TimeSpan?>();
        player.MediaOpened += (_, _) => done.TrySetResult(player.NaturalDuration.HasTimeSpan ? player.NaturalDuration.TimeSpan : null);
        player.MediaFailed += (_, _) => done.TrySetResult(null);
        try
        {
            player.Open(new Uri(path, UriKind.Absolute));
            var finished = await Task.WhenAny(done.Task, Task.Delay(TimeSpan.FromSeconds(5)));
            return finished == done.Task ? done.Task.Result : null;
        }
        finally
        {
            player.Close();
        }
    }
}
