using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Diagnostics;
using IpScanner.App.Models;
using IpScanner.App.Services;
using IpScanner.App.ViewModels;
using Microsoft.Win32;

namespace IpScanner.App;

public partial class MainWindow : Window
{
    private readonly MacVendorLookupService _macVendorLookupService = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }

    private MainViewModel ViewModel => (MainViewModel)DataContext;

    private void ExportSelectedCsv_Click(object sender, RoutedEventArgs e)
    {
        var selectedHosts = ResultsGrid.SelectedItems
            .OfType<HostScanResult>()
            .ToArray();

        if (selectedHosts.Length == 0)
        {
            MessageBox.Show(
                "Select one or more rows in the results table before exporting.",
                "No rows selected",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            DefaultExt = ".csv",
            FileName = $"ip-scan-{DateTime.Now:yyyyMMdd-HHmmss}.csv"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var csv = new StringBuilder();
        csv.AppendLine("IpAddress,Status,IsAlive,ResponseTimeMs,HostName,MacAddress,OpenPorts,Details");

        foreach (var host in selectedHosts)
        {
            csv.AppendLine(string.Join(",",
                EscapeCsv(host.IpAddress),
                EscapeCsv(host.Status),
                EscapeCsv(host.IsAlive.ToString()),
                EscapeCsv(host.ResponseTimeMs?.ToString() ?? string.Empty),
                EscapeCsv(host.HostName),
                EscapeCsv(host.MacAddress),
                EscapeCsv(host.OpenPorts),
                EscapeCsv(host.Details)));
        }

        File.WriteAllText(dialog.FileName, csv.ToString(), Encoding.UTF8);

        MessageBox.Show(
            $"Exported {selectedHosts.Length} row(s) to:\n{dialog.FileName}",
            "CSV exported",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private static string EscapeCsv(string value)
    {
        if (value.Contains('"'))
        {
            value = value.Replace("\"", "\"\"");
        }

        return value.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? $"\"{value}\""
            : value;
    }

    private void NewScan_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.PrepareNewScan();
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SettingsWindow(ViewModel.GetEditableSettings())
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true)
        {
            ViewModel.ApplySettings(dialog.Settings);
        }
    }

    private void About_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new AboutWindow
        {
            Owner = this
        };

        dialog.ShowDialog();
    }

    private void Disclaimer_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new DisclaimerWindow
        {
            Owner = this
        };

        dialog.ShowDialog();
    }

    private void ResultsGrid_LoadingRow(object sender, DataGridRowEventArgs e)
    {
        if (e.Row.ContextMenu is not null)
        {
            e.Row.ContextMenu.Opened -= HostContextMenu_Opened;
        }

        var menu = new ContextMenu
        {
            PlacementTarget = e.Row
        };

        menu.Opened += HostContextMenu_Opened;
        e.Row.ContextMenu = menu;
    }

    private void HostContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu)
        {
            return;
        }

        var host = menu.PlacementTarget switch
        {
            DataGridRow row when row.Item is HostScanResult result => result,
            _ when menu.DataContext is HostScanResult result => result,
            _ => null
        };

        if (host is null)
        {
            return;
        }

        menu.Items.Clear();

        var ports = GetOpenPorts(host);
        var hasItems = false;

        if (ports.Count == 0)
        {
            menu.Items.Add(new MenuItem
            {
                Header = "No port actions available",
                IsEnabled = false
            });
            hasItems = true;
        }

        hasItems = AddBrowserItems(menu, host, ports, hasItems);
        hasItems = AddDefaultAppItems(menu, host, ports, hasItems);

        if (ports.Contains(22))
        {
            AddSeparatorIfNeeded(menu, hasItems);
            menu.Items.Add(CreateActionItem("Open SSH in Terminal", (_, _) => OpenSshTerminal(host.IpAddress)));
            menu.Items.Add(CreateActionItem("Open in WinSCP", (_, _) => OpenWinScp(host.IpAddress)));
            hasItems = true;
        }

        if (ports.Contains(53))
        {
            AddSeparatorIfNeeded(menu, hasItems);
            menu.Items.Add(CreateActionItem("Open NSLookup", (_, _) => OpenNslookup(host.IpAddress)));
            hasItems = true;
        }

        if (ports.Contains(445))
        {
            AddSeparatorIfNeeded(menu, hasItems);
            menu.Items.Add(CreateActionItem("Open SMB Share", (_, _) => OpenSmbShare(host.IpAddress)));
            hasItems = true;
        }

        if (ports.Contains(3389))
        {
            AddSeparatorIfNeeded(menu, hasItems);
            menu.Items.Add(CreateActionItem("Open Remote Desktop", (_, _) => OpenRemoteDesktop(host.IpAddress)));
            hasItems = true;
        }

        AddSeparatorIfNeeded(menu, hasItems);
        if (!string.IsNullOrWhiteSpace(host.MacAddress))
        {
            menu.Items.Add(CreateActionItem("Lookup MAC Vendor", async (_, _) => await LookupMacVendorAsync(host.MacAddress)));
        }
        menu.Items.Add(CreateActionItem("Copy IP Address", (_, _) => CopyToClipboard(host.IpAddress, "IP address")));
        menu.Items.Add(CreateActionItem("Copy MAC Address", (_, _) => CopyToClipboard(host.MacAddress, "MAC address")));
        menu.Items.Add(CreateActionItem("Copy Hostname", (_, _) => CopyToClipboard(host.HostName, "Hostname")));
        menu.Items.Add(CreateActionItem("Copy All", (_, _) => CopyToClipboard(BuildHostSummary(host), "host details")));
    }

    private static bool AddBrowserItems(ContextMenu menu, HostScanResult host, IReadOnlyCollection<int> ports, bool hasItems)
    {
        var webPorts = ports
            .Where(port => port is 80 or 443 or 8080 or 8443)
            .OrderBy(port => port)
            .ToArray();

        if (webPorts.Length == 0)
        {
            return hasItems;
        }

        AddSeparatorIfNeeded(menu, hasItems);

        foreach (var port in webPorts)
        {
            menu.Items.Add(CreateActionItem(
                $"Open in Browser ({GetBrowserUrl(host.IpAddress, port)})",
                (_, _) => OpenBrowser(host.IpAddress, port)));
        }

        return true;
    }

    private static bool AddDefaultAppItems(ContextMenu menu, HostScanResult host, IReadOnlyCollection<int> ports, bool hasItems)
    {
        var defaultAppPorts = ports
            .Where(port => port is 20 or 21)
            .OrderBy(port => port)
            .ToArray();

        if (defaultAppPorts.Length == 0)
        {
            return hasItems;
        }

        AddSeparatorIfNeeded(menu, hasItems);

        foreach (var port in defaultAppPorts)
        {
            menu.Items.Add(CreateActionItem(
                $"Open with Default App ({GetDefaultAppUrl(host.IpAddress, port)})",
                (_, _) => OpenWithDefaultApp(host.IpAddress, port)));
        }

        return true;
    }

    private static void AddSeparatorIfNeeded(ContextMenu menu, bool hasItems)
    {
        if (hasItems)
        {
            menu.Items.Add(new Separator());
        }
    }

    private static MenuItem CreateActionItem(string header, RoutedEventHandler onClick)
    {
        var item = new MenuItem { Header = header };
        item.Click += onClick;
        return item;
    }

    private static HashSet<int> GetOpenPorts(HostScanResult host)
    {
        return host.OpenPorts
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(value => int.TryParse(value, out var port) ? port : -1)
            .Where(port => port > 0)
            .ToHashSet();
    }

    private static string GetBrowserUrl(string ipAddress, int port)
    {
        var scheme = port is 443 or 8443 ? "https" : "http";
        return $"{scheme}://{ipAddress}:{port}/";
    }

    private static void OpenBrowser(string ipAddress, int port)
    {
        StartShellTarget(GetBrowserUrl(ipAddress, port));
    }

    private static string GetDefaultAppUrl(string ipAddress, int port)
    {
        return port switch
        {
            20 or 21 => $"ftp://{ipAddress}:{port}/",
            _ => $"{ipAddress}:{port}"
        };
    }

    private static void OpenWithDefaultApp(string ipAddress, int port)
    {
        StartShellTarget(GetDefaultAppUrl(ipAddress, port));
    }

    private void OpenSshTerminal(string ipAddress)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/k ssh {ipAddress}",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ShowLaunchError("SSH terminal", ex);
        }
    }

    private void OpenNslookup(string ipAddress)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/k nslookup - {ipAddress}",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ShowLaunchError("NSLookup", ex);
        }
    }

    private void OpenWinScp(string ipAddress)
    {
        try
        {
            var winScpPath = ResolveWinScpPath();
            if (winScpPath is null)
            {
                MessageBox.Show(
                    "WinSCP was not found on this system.",
                    "WinSCP not found",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = winScpPath,
                Arguments = $"sftp://{ipAddress}/",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ShowLaunchError("WinSCP", ex);
        }
    }

    private static string? ResolveWinScpPath()
    {
        var candidates = new[]
        {
            "winscp.exe",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "WinSCP", "WinSCP.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WinSCP", "WinSCP.exe")
        };

        return candidates.FirstOrDefault(candidate =>
        {
            if (string.Equals(candidate, "winscp.exe", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    using var process = Process.Start(new ProcessStartInfo
                    {
                        FileName = "where",
                        Arguments = "winscp.exe",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    });

                    if (process is null)
                    {
                        return false;
                    }

                    var output = process.StandardOutput.ReadToEnd().Trim();
                    process.WaitForExit(1000);
                    return !string.IsNullOrWhiteSpace(output);
                }
                catch
                {
                    return false;
                }
            }

            return File.Exists(candidate);
        });
    }

    private void OpenSmbShare(string ipAddress)
    {
        try
        {
            StartShellTarget($@"\\{ipAddress}\");
        }
        catch (Exception ex)
        {
            ShowLaunchError("Explorer", ex);
        }
    }

    private void OpenRemoteDesktop(string ipAddress)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "mstsc.exe",
                Arguments = $"/v:{ipAddress}",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ShowLaunchError("Remote Desktop", ex);
        }
    }

    private static string BuildHostSummary(HostScanResult host)
    {
        return string.Join(Environment.NewLine, new[]
        {
            $"IP Address: {host.IpAddress}",
            $"Status: {host.Status}",
            $"Alive: {host.IsAlive}",
            $"Latency (ms): {host.ResponseTimeMs?.ToString() ?? string.Empty}",
            $"Host Name: {host.HostName}",
            $"MAC Address: {host.MacAddress}",
            $"Open Ports: {host.OpenPorts}",
            $"Details: {host.Details}"
        });
    }

    private async Task LookupMacVendorAsync(string macAddress)
    {
        try
        {
            Mouse.OverrideCursor = Cursors.Wait;
            var result = await _macVendorLookupService.LookupAsync(macAddress);

            var dialog = new MacVendorLookupWindow(result)
            {
                Owner = this
            };

            Mouse.OverrideCursor = null;
            dialog.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Unable to lookup vendor details for MAC address {macAddress}.{Environment.NewLine}{Environment.NewLine}{ex.Message}",
                "Vendor lookup failed",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
    }

    private static void CopyToClipboard(string? value, string label)
    {
        var text = string.IsNullOrWhiteSpace(value) ? string.Empty : value;

        try
        {
            Clipboard.SetText(text);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Unable to copy {label.ToLowerInvariant()} to the clipboard.{Environment.NewLine}{ex.Message}",
                "Copy failed",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private static void StartShellTarget(string target)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = target,
            UseShellExecute = true
        });
    }

    private void ShowLaunchError(string actionName, Exception ex)
    {
        MessageBox.Show(
            $"Could not launch {actionName}.\n\n{ex.Message}",
            "Launch failed",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }
}
