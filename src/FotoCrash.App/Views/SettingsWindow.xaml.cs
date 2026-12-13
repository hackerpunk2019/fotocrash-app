using System.Diagnostics;
using System.Windows;
using FotoCrash.App.Helpers;
using FotoCrash.App.Services;
using FotoCrash.App.ViewModels;

namespace FotoCrash.App.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _vm;
    private readonly LicenseService _license = LicenseService.Current;

    public SettingsWindow(SettingsStore store)
    {
        InitializeComponent();
        Icon = AppAssets.LoadIconFrame(AppAssets.IconPath);
        _vm = new SettingsViewModel(store);
        DataContext = _vm;
        CreditApp.Text = $"{AppInfo.ProductName}  v{AppInfo.Version}";
        CreditDev.Text = AppInfo.Developer;
        CreditLicense.Text = AppInfo.LicenseName;
        CreditSupport.Text = AppInfo.SupportEmail;
        CreditLicenseSummary.Text = AppInfo.LicenseSummary;
        RefreshLicenseStatus();
    }

    private void OpenRepository_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            AppInfo.OpenRepositoryInBrowser();
            try
            {
                Clipboard.SetText(AppInfo.ReleasesUrl);
            }
            catch
            {
                /* ignore */
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Impossibile aprire il browser.\nCopia questo indirizzo:\n{AppInfo.ReleasesUrl}\n\n{ex.Message}",
                "PhotoCrash",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void RefreshLicenseStatus()
    {
        _license.Reload();
        LicenseStatusText.Text =
            $"{_license.EditionLabel}\n{_license.StatusText}";
    }

    private void ActivateLicense_Click(object sender, RoutedEventArgs e)
    {
        var win = new LicenseWindow(_license) { Owner = this };
        if (win.ShowDialog() == true)
            RefreshLicenseStatus();
    }

    private void RequestLicense_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(LicenseService.SupportMailto) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Scrivi a: {LicenseService.SupportEmail}\n\n{ex.Message}",
                "PhotoCrash",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        _vm.Save();
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
