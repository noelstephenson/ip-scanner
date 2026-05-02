namespace IpScanner.App.Models;

public sealed record AdapterNetworkOption(string DisplayName, string Range)
{
    public override string ToString() => Range;
}
