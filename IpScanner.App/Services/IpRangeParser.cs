using System.Net;
using System.Net.Sockets;

namespace IpScanner.App.Services;

public static class IpRangeParser
{
    public static IReadOnlyList<IPAddress> Parse(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            throw new ArgumentException("Enter an IPv4 address, CIDR block, or start-end range.");
        }

        input = input.Trim();

        if (input.Contains('/'))
        {
            return ParseCidr(input);
        }

        if (input.Contains('-'))
        {
            return ParseRange(input);
        }

        if (IPAddress.TryParse(input, out var singleIp) && singleIp.AddressFamily == AddressFamily.InterNetwork)
        {
            return [singleIp];
        }

        throw new ArgumentException("Unsupported range format. Try 192.168.1.0/24 or 192.168.1.1-192.168.1.254.");
    }

    private static IReadOnlyList<IPAddress> ParseCidr(string cidr)
    {
        var parts = cidr.Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || !IPAddress.TryParse(parts[0], out var networkIp) || networkIp.AddressFamily != AddressFamily.InterNetwork)
        {
            throw new ArgumentException("Invalid CIDR notation.");
        }

        if (!int.TryParse(parts[1], out var prefixLength) || prefixLength is < 0 or > 32)
        {
            throw new ArgumentException("CIDR prefix length must be between 0 and 32.");
        }

        var mask = prefixLength == 0 ? 0u : uint.MaxValue << (32 - prefixLength);
        var baseAddress = ToUInt32(networkIp) & mask;
        var hostCount = prefixLength == 32 ? 1u : 1u << (32 - prefixLength);

        return Enumerate(baseAddress, hostCount, prefixLength);
    }

    private static IReadOnlyList<IPAddress> ParseRange(string input)
    {
        var parts = input.Split('-', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 ||
            !IPAddress.TryParse(parts[0], out var startIp) ||
            !IPAddress.TryParse(parts[1], out var endIp) ||
            startIp.AddressFamily != AddressFamily.InterNetwork ||
            endIp.AddressFamily != AddressFamily.InterNetwork)
        {
            throw new ArgumentException("Invalid IP range.");
        }

        var start = ToUInt32(startIp);
        var end = ToUInt32(endIp);

        if (end < start)
        {
            throw new ArgumentException("Range end must be greater than or equal to the range start.");
        }

        var total = end - start + 1;
        if (total > int.MaxValue)
        {
            throw new ArgumentException("Range is too large for this desktop scanner.");
        }

        return Enumerable.Range(0, (int)total)
            .Select(offset => FromUInt32(start + (uint)offset))
            .ToArray();
    }

    private static IReadOnlyList<IPAddress> Enumerate(uint baseAddress, uint hostCount, int prefixLength)
    {
        var includeNetworkAndBroadcast = prefixLength >= 31;
        var start = includeNetworkAndBroadcast ? 0u : 1u;
        var endExclusive = includeNetworkAndBroadcast ? hostCount : hostCount - 1;

        if (endExclusive <= start)
        {
            return [FromUInt32(baseAddress)];
        }

        if (endExclusive - start > int.MaxValue)
        {
            throw new ArgumentException("Range is too large for this desktop scanner.");
        }

        return Enumerable.Range(0, (int)(endExclusive - start))
            .Select(offset => FromUInt32(baseAddress + start + (uint)offset))
            .ToArray();
    }

    public static uint ToUInt32(IPAddress ipAddress)
    {
        var bytes = ipAddress.GetAddressBytes();
        return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
    }

    public static IPAddress FromUInt32(uint value)
    {
        return new IPAddress(
        [
            (byte)(value >> 24),
            (byte)(value >> 16),
            (byte)(value >> 8),
            (byte)value
        ]);
    }
}
