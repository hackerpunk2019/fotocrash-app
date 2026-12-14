using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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
        ApplyRoundedModuleArt(ModuleSinistriFrame, AppAssets.ModuleSinistriPath);
        ApplyRoundedModuleArt(ModuleReatiFrame, AppAssets.ModuleReatiPath);
        BadgeCarabinieri.Source = AppAssets.LoadBitmap(AppAssets.BadgeCarabinieriPath);
        BadgePoliziaStradale.Source = AppAssets.LoadBitmap(AppAssets.BadgePoliziaStradalePath);
        BadgeProcura.Source = AppAssets.LoadBitmap(AppAssets.BadgeProcuraPath);
        DataContextChanged += (_, _) => RefreshChrome();
        Loaded += (_, _) => RefreshChrome();
    }

    /// <summary>ImageBrush su Border: CornerRadius ritaglia davvero gli spigoli.</summary>
    private static void ApplyRoundedModuleArt(Border frame, string path)
    {
        var bmp = AppAssets.LoadBitmap(path);
        if (bmp is null)
        {
            frame.Background = null;
            return;
        }

        frame.Background = new ImageBrush(bmp)
        {
            Stretch = Stretch.UniformToFill,
            AlignmentX = AlignmentX.Center,
            AlignmentY = AlignmentY.Center
        };
    }

    private void RefreshChrome()
    {
        if (DataContext is HomeViewModel vm)
        {
            VersionLabel.Text = $"v{AppInfo.Version} · {vm.EditionLabel}";
            CreditsLabel.Text = AppInfo.CreditsFooter;
            vm.LicenseChanged -= OnLicenseChanged;
            vm.LicenseChanged += OnLicenseChanged;
        }
        else
        {
            VersionLabel.Text = $"v{AppInfo.Version} · Edizione Base";
            CreditsLabel.Text = AppInfo.CreditsFooter;
        }
    }

    private void OnLicenseChanged() => RefreshChrome();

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

    private void Projects_OnMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is HomeViewModel vm && vm.SelectedProject is ProjectListItem item)
            vm.OpenProjectCommand.Execute(item);
    }
}
