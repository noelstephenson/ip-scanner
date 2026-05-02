using System.Collections.ObjectModel;
using System.Windows;
using IpScanner.App.Models;
using IpScanner.App.Services;

namespace IpScanner.App;

public partial class SettingsWindow : Window
{
    private readonly ObservableCollection<string> _defaultRanges;

    public SettingsWindow(AppSettings settings)
    {
        InitializeComponent();
        _defaultRanges = new ObservableCollection<string>(settings.DefaultRanges);
        Settings = new AppSettings
        {
            DefaultPorts = settings.DefaultPorts,
            DefaultRanges = _defaultRanges.ToList()
        };
        DataContext = Settings;
        DefaultRangesListBox.ItemsSource = _defaultRanges;
    }

    public AppSettings Settings { get; }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            PortListParser.Parse(Settings.DefaultPorts);
            foreach (var range in _defaultRanges)
            {
                IpRangeParser.Parse(range);
            }
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(ex.Message, "Invalid settings", MessageBoxButton.OK, MessageBoxImage.Warning);
            DefaultPortsTextBox.Focus();
            DefaultPortsTextBox.SelectAll();
            return;
        }

        Settings.DefaultRanges = _defaultRanges.ToList();
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void AddRange_Click(object sender, RoutedEventArgs e)
    {
        var value = NewRangeTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        try
        {
            IpRangeParser.Parse(value);
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(ex.Message, "Invalid range", MessageBoxButton.OK, MessageBoxImage.Warning);
            NewRangeTextBox.Focus();
            NewRangeTextBox.SelectAll();
            return;
        }

        if (_defaultRanges.Contains(value, StringComparer.OrdinalIgnoreCase))
        {
            MessageBox.Show("That range is already in the list.", "Duplicate range", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _defaultRanges.Add(value);
        Settings.DefaultRanges = _defaultRanges.ToList();
        NewRangeTextBox.Clear();
        NewRangeTextBox.Focus();
    }

    private void RemoveRange_Click(object sender, RoutedEventArgs e)
    {
        if (DefaultRangesListBox.SelectedItem is string selectedRange)
        {
            _defaultRanges.Remove(selectedRange);
            Settings.DefaultRanges = _defaultRanges.ToList();
        }
    }
}
