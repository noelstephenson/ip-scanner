namespace IpScanner.App.Models;

public sealed class AppSettings
{
    public string DefaultPorts { get; set; } = "80,443,445,8080,8443,3389";

    public List<string> DefaultRanges { get; set; } = [];
}
