using SignalSpotter.Core.Signals;

namespace SignalSpotter.Scanning;

/// <summary>Lifecycle state of a radio source.</summary>
public enum SourceState
{
    Stopped,
    Starting,
    Running,
    /// <summary>No adapter / radio hardware or service missing.</summary>
    Unavailable,
    /// <summary>Radio exists but is switched off.</summary>
    RadioOff,
    /// <summary>Blocked by Windows privacy settings or policy (e.g. Location access for WiFi).</summary>
    AccessDenied,
    Error,
}

/// <summary>Status of a source. <see cref="ErrorCode"/> is a Win32 / WinRT code when relevant.</summary>
public sealed record SourceStatus(SourceState State, string? AdapterName = null, int? ErrorCode = null, string? Detail = null)
{
    public static readonly SourceStatus Stopped = new(SourceState.Stopped);
}

/// <summary>A radio scanner that pushes observations as they arrive.</summary>
public interface ISignalSource : IAsyncDisposable
{
    SignalKind Kind { get; }

    SourceStatus Status { get; }

    /// <summary>Raised on a background thread for every new reading.</summary>
    event Action<SignalObservation>? Observed;

    /// <summary>Raised on a background thread when <see cref="Status"/> changes.</summary>
    event Action<SourceStatus>? StatusChanged;

    Task StartAsync(CancellationToken cancellationToken = default);

    Task StopAsync();
}
