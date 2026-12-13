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

    public SettingsWindow(SettingsStore store)
    {
        InitializeComponent();
        _vm = new SettingsViewModel(store);
        DataContext = _vm;
        CreditApp.Text = $"{AppInfo.ProductName}  v{AppInfo.Version}";
        CreditDev.Text = AppInfo.Developer;
        RepoLink.NavigateUri = new Uri(AppInfo.RepositoryUrl);
    }

    private void RepoLink_OnRequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch
        {
            MessageBox.Show(
                $"Apri nel browser:\n{AppInfo.RepositoryUrl}",
                "FotoCrash",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        e.Handled = true;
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
