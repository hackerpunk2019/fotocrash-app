using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;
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
        RepoLink.NavigateUri = new Uri(AppInfo.RepositoryUrl);
        RefreshLicenseStatus();
    }

    private void RepoLink_OnClick(object sender, RoutedEventArgs e)
    {
        OpenRepository();
        e.Handled = true;
    }

    private void RepoLink_OnRequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        OpenRepository();
        e.Handled = true;
    }

    private static void OpenRepository()
    {
        try
        {
            AppInfo.OpenRepositoryInBrowser();
        }
        catch
        {
            MessageBox.Show(
                $"Apri nel browser:\n{AppInfo.RepositoryUrl}",
                "PhotoCrash",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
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
