using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace IpScanner.App.Services;

public sealed class HostScanner
{
    private const int PingAttempts = 3;
    private Lazy<ConcurrentDictionary<string, string>> _arpEntries = CreateArpEntriesLoader();

    public void RefreshArpCache()
    {
        _arpEntries = CreateArpEntriesLoader();
    }

    public async Task<ScanSnapshot> ScanAsync(
        IPAddress ipAddress,
        IReadOnlyList<int> ports,
        int timeoutMs,
        CancellationToken cancellationToken)
    {
        var details = new List<string>();
        string hostName = string.Empty;
        string macAddress = string.Empty;
        long? responseTime = null;
        var pingOutcome = await TryPingHostAsync(ipAddress, timeoutMs, cancellationToken);
        var isAlive = pingOutcome.IsAlive;
        responseTime = pingOutcome.ResponseTimeMs;
        if (!string.IsNullOrWhiteSpace(pingOutcome.Detail))
        {
            details.Add(pingOutcome.Detail);
        }

        var openPorts = ports.Count > 0
            ? await ScanPortsAsync(ipAddress, ports, timeoutMs, cancellationToken)
            : Array.Empty<int>();

        if (!isAlive && openPorts.Count > 0)
        {
            isAlive = true;
            details.Add("Reachable via TCP probe");
        }

        if (isAlive)
        {
            hostName = await TryResolveHostNameAsync(ipAddress, timeoutMs, cancellationToken);
            macAddress = TryLookupMacAddress(ipAddress, _arpEntries.Value);
        }

        return new ScanSnapshot(
            ipAddress.ToString(),
            isAlive,
            isAlive ? "Up" : "Down",
            responseTime,
            hostName,
            macAddress,
            openPorts,
            string.Join("; ", details.Where(detail => !string.IsNullOrWhiteSpace(detail))));
    }

    private static async Task<PingOutcome> TryPingHostAsync(IPAddress ipAddress, int timeoutMs, CancellationToken cancellationToken)
    {
        var statuses = new List<string>();
        var attemptTimeoutMs = Math.Max(250, timeoutMs);

        for (var attempt = 1; attempt <= PingAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            using var ping = new Ping();

            try
            {
                var reply = await ping.SendPingAsync(ipAddress, attemptTimeoutMs);
                if (reply.Status == IPStatus.Success)
                {
                    return new PingOutcome(true, reply.RoundtripTime, attempt > 1 ? $"Ping succeeded on attempt {attempt}" : string.Empty);
                }

                statuses.Add(reply.Status.ToString());
            }
            catch (PingException ex)
            {
                statuses.Add(ex.InnerException?.Message ?? ex.Message);
            }
        }

        return new PingOutcome(
            false,
            null,
            statuses.Count > 0 ? $"Ping failed after {PingAttempts} attempts: {string.Join(", ", statuses.Distinct())}" : "Ping failed");
    }

    private static async Task<string> TryResolveHostNameAsync(IPAddress ipAddress, int timeoutMs, CancellationToken cancellationToken)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeoutMs);
            var entry = await Dns.GetHostEntryAsync(ipAddress).WaitAsync(timeoutCts.Token);
            return entry.HostName;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string TryLookupMacAddress(IPAddress ipAddress, IReadOnlyDictionary<string, string> arpEntries)
    {
        try
        {
            return arpEntries.TryGetValue(ipAddress.ToString(), out var mac) ? mac : string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static ConcurrentDictionary<string, string> GetArpEntries()
    {
        var arpEntries = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "arp",
                    Arguments = "-a",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(2000);

            foreach (var line in output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 && IPAddress.TryParse(parts[0], out _))
                {
                    arpEntries[parts[0]] = parts[1].Replace('-', ':');
                }
            }
        }
        catch
        {
        }

        return arpEntries;
    }

    private static Lazy<ConcurrentDictionary<string, string>> CreateArpEntriesLoader()
    {
        return new Lazy<ConcurrentDictionary<string, string>>(GetArpEntries, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    private static async Task<IReadOnlyList<int>> ScanPortsAsync(
        IPAddress ipAddress,
        IReadOnlyList<int> ports,
        int timeoutMs,
        CancellationToken cancellationToken)
    {
        var openPorts = new ConcurrentBag<int>();

        await Parallel.ForEachAsync(
            ports,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = Math.Min(ports.Count, 16),
                CancellationToken = cancellationToken
            },
            async (port, token) =>
            {
                using var client = new TcpClient();
                try
                {
                    using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                    timeoutCts.CancelAfter(timeoutMs);
                    await client.ConnectAsync(ipAddress, port, timeoutCts.Token);
                    openPorts.Add(port);
                }
                catch
                {
                }
            });

        return openPorts.OrderBy(port => port).ToArray();
    }

    private sealed record PingOutcome(
        bool IsAlive,
        long? ResponseTimeMs,
        string Detail);
}

public sealed record ScanSnapshot(
    string IpAddress,
    bool IsAlive,
    string Status,
    long? ResponseTimeMs,
    string HostName,
    string MacAddress,
    IReadOnlyList<int> OpenPorts,
    string Details);
