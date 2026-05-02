using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using IpScanner.App.Models;

namespace IpScanner.App.Services;

public static class LocalNetworkDiscoveryService
{
    public static IReadOnlyList<AdapterNetworkOption> GetIpv4Networks()
    {
        return NetworkInterface.GetAllNetworkInterfaces()
            .Where(nic =>
                nic.OperationalStatus == OperationalStatus.Up &&
                nic.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(CreateOptions)
            .Distinct()
            .OrderBy(option => option.DisplayName)
            .ToArray();
    }

    private static IEnumerable<AdapterNetworkOption> CreateOptions(NetworkInterface networkInterface)
    {
        var properties = networkInterface.GetIPProperties();

        foreach (var unicast in properties.UnicastAddresses)
        {
            if (unicast.Address.AddressFamily != AddressFamily.InterNetwork || unicast.IPv4Mask is null)
            {
                continue;
            }

            var address = unicast.Address;
            var mask = unicast.IPv4Mask;
            var network = IpRangeParser.ToUInt32(address) & IpRangeParser.ToUInt32(mask);
            var prefixLength = CountPrefixBits(mask);
            var cidr = $"{IpRangeParser.FromUInt32(network)}/{prefixLength}";
            var display = $"{networkInterface.Name} ({address})";
            yield return new AdapterNetworkOption(display, cidr);
        }
    }

    private static int CountPrefixBits(IPAddress mask)
    {
        var bits = 0;
        foreach (var octet in mask.GetAddressBytes())
        {
            var value = octet;
            while (value > 0)
            {
                bits += value & 1;
                value >>= 1;
            }
        }

        return bits;
    }
}
