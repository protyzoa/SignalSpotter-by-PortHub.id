using SignalSpotter.Core.Signals;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Radios;

namespace SignalSpotter.Scanning.Bluetooth;

/// <summary>
/// BLE scanner built on the WinRT advertisement watcher (active scanning, so scan responses with
/// device names are requested too). Restarts automatically when the Bluetooth radio is turned back on.
/// </summary>
public sealed class BleSource : ISignalSource
{
    private BluetoothLEAdvertisementWatcher? _watcher;
    private Radio? _radio;
    private string? _adapterName;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _wanted;

    public SignalKind Kind => SignalKind.Ble;
    public SourceStatus Status { get; private set; } = SourceStatus.Stopped;
    public event Action<SignalObservation>? Observed;
    public event Action<SourceStatus>? StatusChanged;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            _wanted = true;
            await StartCoreAsync();
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task StartCoreAsync()
    {
        SetStatus(new SourceStatus(SourceState.Starting));
        try
        {
            var adapter = await BluetoothAdapter.GetDefaultAsync();
            if (adapter is null || !adapter.IsLowEnergySupported)
            {
                SetStatus(new SourceStatus(SourceState.Unavailable));
                return;
            }
            _adapterName = await TryGetAdapterNameAsync(adapter);

            if (_radio is null)
            {
                _radio = await adapter.GetRadioAsync();
                if (_radio is not null) _radio.StateChanged += OnRadioStateChanged;
            }
            if (_radio is { State: not RadioState.On })
            {
                SetStatus(new SourceStatus(SourceState.RadioOff, _adapterName));
                return;
            }

            StopWatcher();
            _watcher = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Active };
            try { _watcher.AllowExtendedAdvertisements = true; } catch { /* not supported on this build */ }
            _watcher.Received += OnReceived;
            _watcher.Stopped += OnStopped;
            _watcher.Start();
            SetStatus(new SourceStatus(SourceState.Running, _adapterName));
        }
        catch (UnauthorizedAccessException ex)
        {
            SetStatus(new SourceStatus(SourceState.AccessDenied, _adapterName, ex.HResult));
        }
        catch (Exception ex)
        {
            SetStatus(new SourceStatus(SourceState.Error, _adapterName, ex.HResult, ex.Message));
        }
    }

    public async Task StopAsync()
    {
        await _gate.WaitAsync();
        try
        {
            _wanted = false;
            StopWatcher();
            if (_radio is not null)
            {
                _radio.StateChanged -= OnRadioStateChanged;
                _radio = null;
            }
            SetStatus(SourceStatus.Stopped);
        }
        finally
        {
            _gate.Release();
        }
    }

    public ValueTask DisposeAsync() => new(StopAsync());

    private void StopWatcher()
    {
        if (_watcher is null) return;
        _watcher.Received -= OnReceived;
        _watcher.Stopped -= OnStopped;
        try { _watcher.Stop(); } catch { /* already stopped */ }
        _watcher = null;
    }

    private void OnReceived(BluetoothLEAdvertisementWatcher sender, BluetoothLEAdvertisementReceivedEventArgs args)
    {
        var address = RadioMath.FormatBluetoothAddress(args.BluetoothAddress);
        var ad = args.Advertisement;
        ushort? company = ad.ManufacturerData.Count > 0 ? ad.ManufacturerData[0].CompanyId : null;

        Observed?.Invoke(new SignalObservation("ble:" + address, SignalKind.Ble, address, ad.LocalName ?? "",
            args.RawSignalStrengthInDBm, args.Timestamp)
        {
            Band = RadioBand.Band24,
            TxPower = args.TransmitPowerLevelInDBm,
            CompanyId = company,
            IsRandomAddress = args.BluetoothAddressType == BluetoothAddressType.Random,
        });
    }

    private async void OnStopped(BluetoothLEAdvertisementWatcher sender, BluetoothLEAdvertisementWatcherStoppedEventArgs args)
    {
        var status = args.Error switch
        {
            BluetoothError.Success => SourceStatus.Stopped,
            BluetoothError.RadioNotAvailable => new SourceStatus(SourceState.RadioOff, _adapterName),
            BluetoothError.DisabledByPolicy or BluetoothError.DisabledByUser or BluetoothError.ConsentRequired
                => new SourceStatus(SourceState.AccessDenied, _adapterName, (int)args.Error),
            _ => new SourceStatus(SourceState.Error, _adapterName, (int)args.Error, args.Error.ToString()),
        };
        if (_wanted && args.Error == BluetoothError.Success) return; // our own restart
        SetStatus(status);

        // Transient errors (e.g. resource in use): retry a little later.
        if (_wanted && args.Error is BluetoothError.ResourceInUse or BluetoothError.OtherError)
        {
            await Task.Delay(TimeSpan.FromSeconds(3));
            await RestartIfWantedAsync();
        }
    }

    private async void OnRadioStateChanged(Radio sender, object args) => await RestartIfWantedAsync();

    private async Task RestartIfWantedAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (!_wanted) return;
            if (_radio is { State: not RadioState.On })
            {
                StopWatcher();
                SetStatus(new SourceStatus(SourceState.RadioOff, _adapterName));
            }
            else if (_watcher is null || _watcher.Status != BluetoothLEAdvertisementWatcherStatus.Started)
            {
                await StartCoreAsync();
            }
        }
        catch (Exception ex)
        {
            SetStatus(new SourceStatus(SourceState.Error, _adapterName, ex.HResult, ex.Message));
        }
        finally
        {
            _gate.Release();
        }
    }

    private static async Task<string?> TryGetAdapterNameAsync(BluetoothAdapter adapter)
    {
        try
        {
            var device = await Windows.Devices.Enumeration.DeviceInformation.CreateFromIdAsync(adapter.DeviceId);
            return device?.Name;
        }
        catch
        {
            return null;
        }
    }

    private void SetStatus(SourceStatus status)
    {
        if (status == Status) return;
        Status = status;
        StatusChanged?.Invoke(status);
    }
}
