using System.Collections.Specialized;
using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Windows.Data;
using System.Windows;
using IpScanner.App.Infrastructure;
using IpScanner.App.Models;
using IpScanner.App.Services;

namespace IpScanner.App.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly HostScanner _hostScanner = new();
    private string _targetRange = "192.168.1.0/24";
    private string _ports = "80,443,445,8080,8443,3389";
    private string _statusMessage = "Ready";
    private AdapterNetworkOption? _selectedTargetNetwork;
    private bool _showAliveOnly = true;
    private int _timeoutMs = 1000;
    private int _concurrency = 32;
    private bool _isScanning;
    private int _hostsScanned;
    private int _hostsAlive;
    private int _totalHosts;
    private CancellationTokenSource? _scanCancellation;
    private readonly AppSettings _settings;

    public MainViewModel()
    {
        _settings = AppSettingsService.Load();
        _ports = _settings.DefaultPorts;
        StartScanCommand = new RelayCommand(StartScan, () => !IsScanning);
        CancelScanCommand = new RelayCommand(CancelScan, () => IsScanning);
        ClearResultsCommand = new RelayCommand(ClearResults, () => !IsScanning && Results.Count > 0);

        LocalNetworks = new ObservableCollection<AdapterNetworkOption>();
        ResultsView = CollectionViewSource.GetDefaultView(Results);
        ResultsView.Filter = FilterResult;
        Results.CollectionChanged += Results_CollectionChanged;
        ReloadTargetRanges();

        if (LocalNetworks.Count > 0)
        {
            SelectedTargetNetwork = LocalNetworks[0];
        }
    }

    public ObservableCollection<AdapterNetworkOption> LocalNetworks { get; }

    public ObservableCollection<HostScanResult> Results { get; } = [];

    public ICollectionView ResultsView { get; }

    public RelayCommand StartScanCommand { get; }

    public RelayCommand CancelScanCommand { get; }

    public RelayCommand ClearResultsCommand { get; }

    public string TargetRange
    {
        get => _targetRange;
        set
        {
            if (SetProperty(ref _targetRange, value))
            {
                SyncSelectedTargetNetwork(value);
            }
        }
    }

    public string Ports
    {
        get => _ports;
        set => SetProperty(ref _ports, value);
    }

    public AdapterNetworkOption? SelectedTargetNetwork
    {
        get => _selectedTargetNetwork;
        set
        {
            if (SetProperty(ref _selectedTargetNetwork, value) && value is not null)
            {
                SetTargetRangeFromSelection(value);
            }
        }
    }

    public bool ShowAliveOnly
    {
        get => _showAliveOnly;
        set
        {
            if (SetProperty(ref _showAliveOnly, value))
            {
                ResultsView.Refresh();
                OnPropertyChanged(nameof(FilteredCountSummary));
            }
        }
    }

    public int TimeoutMs
    {
        get => _timeoutMs;
        set => SetProperty(ref _timeoutMs, Math.Clamp(value, 100, 10_000));
    }

    public int Concurrency
    {
        get => _concurrency;
        set => SetProperty(ref _concurrency, Math.Clamp(value, 1, 512));
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public int HostsScanned
    {
        get => _hostsScanned;
        private set
        {
            if (SetProperty(ref _hostsScanned, value))
            {
                OnPropertyChanged(nameof(Summary));
            }
        }
    }

    public int HostsAlive
    {
        get => _hostsAlive;
        private set
        {
            if (SetProperty(ref _hostsAlive, value))
            {
                OnPropertyChanged(nameof(Summary));
            }
        }
    }

    public int TotalHosts
    {
        get => _totalHosts;
        private set
        {
            if (SetProperty(ref _totalHosts, value))
            {
                OnPropertyChanged(nameof(ProgressMaximum));
                OnPropertyChanged(nameof(ProgressValue));
                OnPropertyChanged(nameof(FilteredCountSummary));
            }
        }
    }

    public bool IsScanning
    {
        get => _isScanning;
        private set
        {
            if (SetProperty(ref _isScanning, value))
            {
                StartScanCommand.NotifyCanExecuteChanged();
                CancelScanCommand.NotifyCanExecuteChanged();
                ClearResultsCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string Summary => $"{HostsAlive} alive / {HostsScanned} scanned";

    public int ProgressMaximum => Math.Max(TotalHosts, 1);

    public int ProgressValue => Math.Min(HostsScanned, ProgressMaximum);

    public string FilteredCountSummary => $"{ResultsView.Cast<object>().Count()} shown / {Results.Count} total";

    public void PrepareNewScan()
    {
        if (IsScanning)
        {
            CancelScan();
        }

        ClearResults();
        ShowAliveOnly = true;
        StatusMessage = "Ready for a new scan.";
    }

    public AppSettings GetEditableSettings()
    {
        return new AppSettings
        {
            DefaultPorts = _settings.DefaultPorts,
            DefaultRanges = [.. _settings.DefaultRanges]
        };
    }

    public void ApplySettings(AppSettings settings)
    {
        _settings.DefaultPorts = settings.DefaultPorts;
        _settings.DefaultRanges = settings.DefaultRanges
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        AppSettingsService.Save(_settings);
        Ports = _settings.DefaultPorts;
        ReloadTargetRanges();
        StatusMessage = "Settings saved.";
    }

    private async void StartScan()
    {
        IReadOnlyList<System.Net.IPAddress> addresses;
        IReadOnlyList<int> ports;

        try
        {
            addresses = IpRangeParser.Parse(TargetRange);
            ports = PortListParser.Parse(Ports);
        }
        catch (ArgumentException ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Invalid scan input", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Results.Clear();
        HostsScanned = 0;
        HostsAlive = 0;
        TotalHosts = addresses.Count;
        StatusMessage = $"Scanning {addresses.Count} hosts...";
        IsScanning = true;
        _scanCancellation = new CancellationTokenSource();
        _hostScanner.RefreshArpCache();

        var placeholders = addresses.Select(address => new HostScanResult(address.ToString())).ToArray();
        foreach (var result in placeholders)
        {
            Results.Add(result);
        }

        try
        {
            await Parallel.ForEachAsync(
                Enumerable.Range(0, addresses.Count),
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = Concurrency,
                    CancellationToken = _scanCancellation.Token
                },
                async (index, token) =>
                {
                    var snapshot = await _hostScanner.ScanAsync(addresses[index], ports, TimeoutMs, token);

                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        var result = placeholders[index];
                        result.Status = snapshot.Status;
                        result.IsAlive = snapshot.IsAlive;
                        result.ResponseTimeMs = snapshot.ResponseTimeMs;
                        result.HostName = snapshot.HostName;
                        result.MacAddress = snapshot.MacAddress;
                        result.OpenPorts = string.Join(", ", snapshot.OpenPorts);
                        result.Details = snapshot.Details;

                        HostsScanned++;
                        OnPropertyChanged(nameof(ProgressValue));
                        if (snapshot.IsAlive)
                        {
                            HostsAlive++;
                        }

                        StatusMessage = $"Scanning... {HostsScanned}/{addresses.Count}";
                        ResultsView.Refresh();
                        OnPropertyChanged(nameof(FilteredCountSummary));
                    });
                });

            StatusMessage = $"Scan complete. {HostsAlive} hosts responded.";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = $"Scan canceled after {HostsScanned} hosts.";
        }
        finally
        {
            _scanCancellation.Dispose();
            _scanCancellation = null;
            IsScanning = false;
        }
    }

    private void CancelScan() => _scanCancellation?.Cancel();

    private void ClearResults()
    {
        Results.Clear();
        HostsScanned = 0;
        HostsAlive = 0;
        TotalHosts = 0;
        StatusMessage = "Results cleared.";
        ClearResultsCommand.NotifyCanExecuteChanged();
        ResultsView.Refresh();
        OnPropertyChanged(nameof(ProgressValue));
        OnPropertyChanged(nameof(FilteredCountSummary));
    }

    private void SetTargetRangeFromSelection(AdapterNetworkOption option)
    {
        if (!string.Equals(TargetRange, option.Range, StringComparison.OrdinalIgnoreCase))
        {
            _targetRange = option.Range;
            OnPropertyChanged(nameof(TargetRange));
        }

        StatusMessage = $"Selected {option.DisplayName} -> {option.Range}.";
    }

    private void SyncSelectedTargetNetwork(string targetRange)
    {
        var match = LocalNetworks.FirstOrDefault(option =>
            string.Equals(option.Range, targetRange, StringComparison.OrdinalIgnoreCase));

        if (!EqualityComparer<AdapterNetworkOption?>.Default.Equals(_selectedTargetNetwork, match))
        {
            _selectedTargetNetwork = match;
            OnPropertyChanged(nameof(SelectedTargetNetwork));
        }
    }

    private bool FilterResult(object item)
    {
        if (item is not HostScanResult result)
        {
            return false;
        }

        return !ShowAliveOnly || result.IsAlive;
    }

    private void Results_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
        {
            foreach (HostScanResult result in e.NewItems)
            {
                result.PropertyChanged += Result_PropertyChanged;
            }
        }

        if (e.OldItems is not null)
        {
            foreach (HostScanResult result in e.OldItems)
            {
                result.PropertyChanged -= Result_PropertyChanged;
            }
        }

        OnPropertyChanged(nameof(FilteredCountSummary));
    }

    private void Result_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(HostScanResult.IsAlive) or nameof(HostScanResult.Status))
        {
            ResultsView.Refresh();
            OnPropertyChanged(nameof(FilteredCountSummary));
        }
    }

    private void ReloadTargetRanges()
    {
        var currentTargetRange = TargetRange;

        LocalNetworks.Clear();

        foreach (var option in BuildTargetRangeOptions())
        {
            LocalNetworks.Add(option);
        }

        if (!string.IsNullOrWhiteSpace(currentTargetRange))
        {
            SyncSelectedTargetNetwork(currentTargetRange);
        }
        else if (LocalNetworks.Count > 0)
        {
            SelectedTargetNetwork = LocalNetworks[0];
        }
    }

    private IEnumerable<AdapterNetworkOption> BuildTargetRangeOptions()
    {
        var options = new List<AdapterNetworkOption>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var range in _settings.DefaultRanges)
        {
            if (!string.IsNullOrWhiteSpace(range) && seen.Add(range))
            {
                options.Add(new AdapterNetworkOption($"Saved range ({range})", range));
            }
        }

        foreach (var adapter in LocalNetworkDiscoveryService.GetIpv4Networks())
        {
            if (seen.Add(adapter.Range))
            {
                options.Add(adapter);
            }
        }

        return options
            .OrderBy(option => GetRangeSortValue(option.Range))
            .ThenBy(option => option.Range, StringComparer.OrdinalIgnoreCase)
            .ThenBy(option => option.DisplayName, StringComparer.OrdinalIgnoreCase);
    }

    private static uint GetRangeSortValue(string range)
    {
        try
        {
            return IpRangeParser.ToUInt32(IpRangeParser.Parse(range)[0]);
        }
        catch
        {
            return uint.MaxValue;
        }
    }
}
