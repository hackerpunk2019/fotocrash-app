using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Navigation;
using FotoCrash.App.Helpers;
using FotoCrash.App.Services;
using FotoCrash.App.ViewModels;

namespace FotoCrash.App.Views;

public partial class HomeView : UserControl
{
    public HomeView()
    {
        InitializeComponent();
        BrandImage.Source = AppAssets.LoadBitmap(AppAssets.BrandPath);
        HomeRepoLink.NavigateUri = new Uri(AppInfo.RepositoryUrl);
        DataContextChanged += (_, _) => RefreshChrome();
        Loaded += (_, _) => RefreshChrome();
    }

    private void RefreshChrome()
    {
        if (DataContext is HomeViewModel vm)
        {
            VersionLabel.Text = $"v{AppInfo.Version} · {vm.EditionLabel}";
            CreditsLabel.Text =
                $"{AppInfo.CreditsLine}  ·  {AppInfo.LicenseName}  ·  Chiavi: {AppInfo.SupportEmail}";
            vm.LicenseChanged -= OnLicenseChanged;
            vm.LicenseChanged += OnLicenseChanged;
        }
        else
        {
            VersionLabel.Text = $"v{AppInfo.Version} · Edizione Base";
            CreditsLabel.Text = $"{AppInfo.CreditsLine}  ·  {AppInfo.LicenseName}";
        }
    }

    private void OnLicenseChanged() => RefreshChrome();

    private void HomeRepoLink_OnRequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch
        {
            /* ignore */
        }

        e.Handled = true;
    }

    private void Projects_OnMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is HomeViewModel vm && vm.SelectedProject is ProjectListItem item)
            vm.OpenProjectCommand.Execute(item);
    }
}
