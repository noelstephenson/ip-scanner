# IP Scanner

Native Windows LAN scanner built with WPF and .NET 8. The goal is a desktop experience in the same space as Angry IP Scanner, but without depending on the Java runtime.

## Current MVP

- Scan a single IPv4, CIDR block, or explicit start-end range
- Discover active local IPv4 adapter ranges and apply them to the target field
- Run concurrent ping checks across the selected range
- Resolve reverse DNS names for responsive hosts
- Probe common TCP ports or custom port lists/ranges
- Surface MAC addresses when they are visible through the local ARP cache
- Cancel active scans and review live-updating results in a WPF grid

## Run

```powershell
dotnet run --project .\IpScanner.App\IpScanner.App.csproj
```

## Notes

- This is an MVP focused on local-network discovery and responsive scanning behavior.
- ARP-derived MAC detection depends on the target being visible in the local ARP table, so it will not populate in every environment.
- Large subnets are allowed, but very large scans will still be bounded by timeout and concurrency settings.
