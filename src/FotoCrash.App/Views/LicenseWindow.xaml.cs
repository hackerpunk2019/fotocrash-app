using System.Diagnostics;
using System.Windows;
using FotoCrash.App.Services;

namespace FotoCrash.App.Views;

public partial class LicenseWindow : Window
{
    private readonly LicenseService _license;

    public bool LicenseActivated { get; private set; }

    public LicenseWindow(LicenseService? license = null)
    {
        InitializeComponent();
        _license = license ?? LicenseService.Current;
        if (!string.IsNullOrWhiteSpace(_license.LicensedUserId))
            UserIdBox.Text = _license.LicensedUserId;
        StatusText.Text = _license.StatusText;
        UserIdBox.Focus();
    }

    private void Activate_Click(object sender, RoutedEventArgs e)
    {
        if (_license.TryActivate(KeyBox.Text, UserIdBox.Text, out var message))
        {
            LicenseActivated = true;
            MessageBox.Show(message, "PhotoCrash", MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
            Close();
            return;
        }

        StatusText.Text = message;
        StatusText.Foreground = System.Windows.Media.Brushes.Firebrick;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Mail_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(LicenseService.SupportMailto) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Impossibile aprire il client e-mail.\nScrivi a: {LicenseService.SupportEmail}\n\n{ex.Message}",
                "PhotoCrash",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }
}
