namespace IpScanner.App.Services;

public static class PortListParser
{
    public static IReadOnlyList<int> Parse(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return Array.Empty<int>();
        }

        var ports = new SortedSet<int>();

        foreach (var segment in input.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment.Contains('-'))
            {
                var parts = segment.Split('-', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != 2 ||
                    !int.TryParse(parts[0], out var start) ||
                    !int.TryParse(parts[1], out var end) ||
                    start is < 1 or > 65535 ||
                    end is < 1 or > 65535 ||
                    end < start)
                {
                    throw new ArgumentException($"Invalid port range: {segment}");
                }

                for (var port = start; port <= end; port++)
                {
                    ports.Add(port);
                }
            }
            else
            {
                if (!int.TryParse(segment, out var port) || port is < 1 or > 65535)
                {
                    throw new ArgumentException($"Invalid port: {segment}");
                }

                ports.Add(port);
            }
        }

        return ports.ToArray();
    }
}
