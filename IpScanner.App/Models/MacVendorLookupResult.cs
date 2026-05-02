namespace IpScanner.App.Models;

public sealed class MacVendorLookupResult
{
    public bool IsMatchFound { get; init; } = true;

    public string StartHex { get; init; } = string.Empty;

    public string EndHex { get; init; } = string.Empty;

    public string StartDec { get; init; } = string.Empty;

    public string EndDec { get; init; } = string.Empty;

    public string Company { get; init; } = string.Empty;

    public string AddressL1 { get; init; } = string.Empty;

    public string AddressL2 { get; init; } = string.Empty;

    public string AddressL3 { get; init; } = string.Empty;

    public string Country { get; init; } = string.Empty;

    public string Type { get; init; } = string.Empty;

    public string QueryMacAddress { get; init; } = string.Empty;

    public static MacVendorLookupResult CreateNoMatch(string queryMacAddress)
    {
        return new MacVendorLookupResult
        {
            IsMatchFound = false,
            QueryMacAddress = queryMacAddress,
            Company = "No vendor match found",
            Type = "No match",
            AddressL1 = "The lookup API did not return a vendor record for this MAC address."
        };
    }

    public string AddressBlock
    {
        get
        {
            var lines = new[] { AddressL1, AddressL2, AddressL3, Country }
                .Where(line => !string.IsNullOrWhiteSpace(line));

            return string.Join(Environment.NewLine, lines);
        }
    }

    public string DetailsText
    {
        get
        {
            var lines = new[]
            {
                $"Query MAC: {QueryMacAddress}",
                $"Company: {Company}",
                $"Type: {Type}",
                $"Start Hex: {StartHex}",
                $"End Hex: {EndHex}",
                $"Start Dec: {StartDec}",
                $"End Dec: {EndDec}",
                "Address:",
                AddressBlock
            }
            .Where(line => !string.IsNullOrWhiteSpace(line));

            return string.Join(Environment.NewLine, lines);
        }
    }
}
