using System.Windows;
using IpScanner.App.Models;

namespace IpScanner.App;

public partial class MacVendorLookupWindow : Window
{
    private readonly MacVendorLookupResult _result;

    public MacVendorLookupWindow(MacVendorLookupResult result)
    {
        InitializeComponent();
        _result = result;
        DataContext = result;
    }

    private void CopyDetails_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(_result.DetailsText);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Unable to copy vendor details to the clipboard.{Environment.NewLine}{ex.Message}",
                "Copy failed",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
