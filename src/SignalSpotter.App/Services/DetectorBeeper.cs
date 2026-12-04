using System.IO;
using System.Media;
using System.Windows.Media;
using System.Windows.Threading;
using SignalSpotter.Core.Hunt;

namespace SignalSpotter.App.Services;

/// <summary>
/// Metal-detector style beeping for Hunt mode: the closer, the faster the beep (timing from
/// <see cref="HuntMath.Beep"/>). The built-in tone also rises in pitch; it is synthesized in memory.
/// A user-chosen WAV/MP3 can replace it: it is played at the same rhythm, at its own pitch.
/// Create on the UI thread (the custom sound uses a WPF <see cref="MediaPlayer"/>).
/// </summary>
public sealed class DetectorBeeper : IDisposable
{
    private const int SampleRate = 22050;
    private const double BeepSeconds = 0.09;
    private const int FrequencyStepHz = 20;

    private readonly Dictionary<int, SoundPlayer> _players = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly MediaPlayer _media = new();
    private readonly object _gate = new();
    private bool _active;
    private double _proximity;
    private string? _customPath;

    public DetectorBeeper()
    {
        _ = Task.Run(() => LoopAsync(_cts.Token));
    }

    /// <summary>Beep only while true (sound enabled, Hunt page visible, target present).</summary>
    public bool Active
    {
        get { lock (_gate) return _active; }
        set { lock (_gate) _active = value; }
    }

    /// <summary>Current proximity 0..100.</summary>
    public double Proximity
    {
        get { lock (_gate) return _proximity; }
        set { lock (_gate) _proximity = value; }
    }

    /// <summary>Custom beep file, or null for the built-in tone. Call on the UI thread.</summary>
    public string? CustomSoundPath
    {
        get { lock (_gate) return _customPath; }
        set
        {
            lock (_gate) _customPath = value;
            _media.Close(); // releases the previous file
            if (value is not null) _media.Open(new Uri(value, UriKind.Absolute));
        }
    }

    /// <summary>Plays one beep now (the Test button), as heard at the given proximity.</summary>
    public void PlayOnce(double proximity = 70) => Play(HuntMath.Beep(proximity).FrequencyHz);

    private async Task LoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var delay = TimeSpan.FromMilliseconds(200);
            if (Active)
            {
                var (interval, frequency) = HuntMath.Beep(Proximity);
                Play(frequency);
                delay = interval;
            }
            try { await Task.Delay(delay, ct); }
            catch (OperationCanceledException) { return; }
        }
    }

    private void Play(double frequency)
    {
        try
        {
            if (CustomSoundPath is not null)
            {
                _dispatcher.BeginInvoke(() =>
                {
                    _media.Stop(); // restart from the beginning even if the previous beep is still playing
                    _media.Play();
                });
            }
            else
            {
                PlayerFor(frequency).Play();
            }
        }
        catch
        {
            // No audio device or unreadable file: stay silent rather than crash.
        }
    }

    private SoundPlayer PlayerFor(double frequency)
    {
        var key = (int)Math.Round(frequency / FrequencyStepHz) * FrequencyStepHz;
        lock (_players)
        {
            if (!_players.TryGetValue(key, out var player))
            {
                player = new SoundPlayer(new MemoryStream(Tone(key)));
                player.Load();
                _players[key] = player;
            }
            return player;
        }
    }

    /// <summary>16-bit mono PCM WAV of a short sine beep with a fast attack and exponential decay.</summary>
    private static byte[] Tone(double frequency)
    {
        var samples = (int)(SampleRate * BeepSeconds);
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8); w.Write(36 + samples * 2); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(SampleRate); w.Write(SampleRate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(samples * 2);
        for (var i = 0; i < samples; i++)
        {
            var t = i / (double)SampleRate;
            var envelope = Math.Min(1, t / 0.008) * Math.Exp(-t * 35);
            w.Write((short)(Math.Sin(2 * Math.PI * frequency * t) * envelope * 0.3 * short.MaxValue));
        }
        w.Flush();
        return ms.ToArray();
    }

    public void Dispose()
    {
        _cts.Cancel();
        _media.Close();
        lock (_players)
        {
            foreach (var p in _players.Values) p.Dispose();
        }
    }
}
