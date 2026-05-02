# IP Scanner

Native Windows LAN scanner built with WPF and .NET 8. It targets the same general use case as Angry IP Scanner, but runs as a native desktop application without requiring the Java runtime.

## Screenshots

### Main Window

![IP Scanner main window](docs/images/main-empty.png)

### Scan Results

![IP Scanner scan results](docs/images/main-results.png)

## Features

- Native WPF desktop UI with a dark theme
- Scan a single IPv4 address, CIDR block, or explicit start-end range
- Populate the target range picker from:
  - detected local adapter networks
  - saved custom default ranges from `settings.json`
- Concurrent host scanning with configurable timeout and concurrency
- Multi-attempt ping probing for more reliable routed-host detection
- Reverse DNS lookup for responsive hosts
- ARP-based MAC address discovery where available
- TCP port probing with configurable default ports
- Live progress bar and scan summary
- `Alive only` filtering directly in the grid header
- CSV export for selected grid rows
- Persistent app settings for:
  - default ports
  - default IP/CIDR ranges
- Context-menu actions based on detected ports
- MAC vendor lookup using the MAC Vendor Lookup API

## Supported Scan Inputs

The target range field accepts:

- Single IP address
- CIDR range such as `192.168.10.0/24`
- Explicit start-end range such as `192.168.10.10-192.168.10.50`

The target range combo box is editable, so you can either choose a detected/saved network or type a custom range manually.

## Port-Aware Actions

Right-clicking a host row shows actions based on the open ports detected for that host.

- `80`, `443`, `8080`, `8443`
  - Open in browser
- `20`, `21`
  - Open with default app using `ftp://`
- `22`
  - Open SSH in terminal
  - Open in WinSCP
- `53`
  - Open NSLookup against the selected host as the DNS server
- `445`
  - Open SMB share in Explorer
- `3389`
  - Open Remote Desktop

Copy actions are always available for every host:

- Copy IP Address
- Copy MAC Address
- Copy Hostname
- Copy All

## MAC Vendor Lookup

When a host has a MAC address, the row context menu includes `Lookup MAC Vendor`.

This opens a dedicated results window that:

- queries `https://www.macvendorlookup.com/api/v2/{MAC_Address}`
- displays the returned vendor details
- shows a friendly `No vendor match found` result when the API has no match
- includes a `Copy Details` button

## Settings

The app includes a settings dialog under `Edit > Settings`.

Current persisted settings:

- `defaultPorts`
- `defaultRanges`

These values are stored in:

```text
IpScanner.App/settings.json
```

On startup, saved default ranges are merged with detected adapter networks and shown in the target range combo box.

## Build and Run

### Requirements

- Windows
- .NET 8 SDK

### Run from source

```powershell
dotnet run --project .\IpScanner.App\IpScanner.App.csproj
```

### Build

```powershell
dotnet build .\IpScanner.slnx
```

## Project Structure

```text
IpScanner.App/
  Infrastructure/   MVVM helpers
  Models/           UI and service models
  Services/         scanning, parsing, settings, vendor lookup
  ViewModels/       main application view model
  MainWindow.*      main scanner UI
  SettingsWindow.*  settings dialog
```

## Notes and Limitations

- MAC address detection depends on what is visible in the local ARP cache, so it will not populate for every host or every routed network.
- Some hosts may not answer ICMP even when they are reachable on TCP ports.
- Port-specific context menu actions appear only when those ports are detected as open.
- WinSCP actions require WinSCP to be installed and discoverable on the machine.
- Very large ranges are supported, but scan duration still depends on timeout, concurrency, and target responsiveness.

## License

This project is licensed under the GNU General Public License, version 3.

See [LICENSE](LICENSE) for the full text.

## Status

This project is already usable as a native LAN scanner and includes export, filtering, persistent settings, port-aware launch actions, and MAC vendor lookup.
