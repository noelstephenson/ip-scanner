using IpScanner.App.Infrastructure;

namespace IpScanner.App.Models;

public sealed class HostScanResult : ObservableObject
{
    private string _status = "Pending";
    private string _hostName = string.Empty;
    private string _macAddress = string.Empty;
    private bool _isAlive;
    private long? _responseTimeMs;
    private string _openPorts = string.Empty;
    private string _details = string.Empty;

    public HostScanResult(string ipAddress)
    {
        IpAddress = ipAddress;
    }

    public string IpAddress { get; }

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    public string HostName
    {
        get => _hostName;
        set => SetProperty(ref _hostName, value);
    }

    public string MacAddress
    {
        get => _macAddress;
        set => SetProperty(ref _macAddress, value);
    }

    public bool IsAlive
    {
        get => _isAlive;
        set => SetProperty(ref _isAlive, value);
    }

    public long? ResponseTimeMs
    {
        get => _responseTimeMs;
        set => SetProperty(ref _responseTimeMs, value);
    }

    public string OpenPorts
    {
        get => _openPorts;
        set => SetProperty(ref _openPorts, value);
    }

    public string Details
    {
        get => _details;
        set => SetProperty(ref _details, value);
    }
}
