using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using IpScanner.App.Models;

namespace IpScanner.App.Services;

public sealed class MacVendorLookupService
{
    private static readonly HttpClient HttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<MacVendorLookupResult> LookupAsync(string macAddress, CancellationToken cancellationToken = default)
    {
        var normalizedMac = NormalizeMacAddress(macAddress);
        if (string.IsNullOrWhiteSpace(normalizedMac))
        {
            throw new ArgumentException("A valid MAC address is required for vendor lookup.", nameof(macAddress));
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"https://www.macvendorlookup.com/api/v2/{Uri.EscapeDataString(normalizedMac)}");
        request.Headers.UserAgent.ParseAdd("IpScanner.App/1.0");

        using var response = await HttpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            return MacVendorLookupResult.CreateNoMatch(normalizedMac);
        }

        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var payload = await JsonSerializer.DeserializeAsync<List<MacVendorApiItem>>(stream, JsonOptions, cancellationToken);
        var item = payload?.FirstOrDefault();
        if (item is null)
        {
            return MacVendorLookupResult.CreateNoMatch(normalizedMac);
        }

        return new MacVendorLookupResult
        {
            IsMatchFound = true,
            QueryMacAddress = normalizedMac,
            StartHex = item.StartHex,
            EndHex = item.EndHex,
            StartDec = item.StartDec,
            EndDec = item.EndDec,
            Company = item.Company,
            AddressL1 = item.AddressL1,
            AddressL2 = item.AddressL2,
            AddressL3 = item.AddressL3,
            Country = item.Country,
            Type = item.Type
        };
    }

    private static string NormalizeMacAddress(string macAddress)
    {
        var hexOnly = new string(macAddress
            .Where(Uri.IsHexDigit)
            .ToArray())
            .ToUpperInvariant();

        if (hexOnly.Length < 6)
        {
            return string.Empty;
        }

        return hexOnly.Length >= 12
            ? string.Join(":", Enumerable.Range(0, 6).Select(index => hexOnly.Substring(index * 2, 2)))
            : hexOnly;
    }

    private sealed class MacVendorApiItem
    {
        [JsonPropertyName("startHex")]
        public string StartHex { get; init; } = string.Empty;

        [JsonPropertyName("endHex")]
        public string EndHex { get; init; } = string.Empty;

        [JsonPropertyName("startDec")]
        public string StartDec { get; init; } = string.Empty;

        [JsonPropertyName("endDec")]
        public string EndDec { get; init; } = string.Empty;

        [JsonPropertyName("company")]
        public string Company { get; init; } = string.Empty;

        [JsonPropertyName("addressL1")]
        public string AddressL1 { get; init; } = string.Empty;

        [JsonPropertyName("addressL2")]
        public string AddressL2 { get; init; } = string.Empty;

        [JsonPropertyName("addressL3")]
        public string AddressL3 { get; init; } = string.Empty;

        [JsonPropertyName("country")]
        public string Country { get; init; } = string.Empty;

        [JsonPropertyName("type")]
        public string Type { get; init; } = string.Empty;
    }
}
