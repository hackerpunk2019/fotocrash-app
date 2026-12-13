using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FotoCrash.App.Models;
using FotoCrash.App.Services;
using Microsoft.Win32;

namespace FotoCrash.App.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsStore _store;

    [ObservableProperty] private string _operante1 = string.Empty;
    [ObservableProperty] private string _operante2 = string.Empty;
    [ObservableProperty] private string _nomeComandante = string.Empty;
    [ObservableProperty] private string _nomeViceComandante = string.Empty;
    [ObservableProperty] private string _timbroLineareRiga1 = string.Empty;
    [ObservableProperty] private string _timbroLineareRiga2 = string.Empty;
    [ObservableProperty] private string _timbroLineareRiga3 = string.Empty;
    [ObservableProperty] private string _timbroLineareRiga4 = string.Empty;
    [ObservableProperty] private string _etichettaComandante = "Il Comandante";
    [ObservableProperty] private string _etichettaViceComandante = "Il Vice Comandante";
    [ObservableProperty] private string _headerImagePath = string.Empty;
    [ObservableProperty] private BitmapImage? _logoPreview;

    public SettingsViewModel(SettingsStore store)
    {
        _store = store;
        Load();
    }

    public void Load()
    {
        var s = _store.Load();
        _store.EnsureLogoAvailable(s);
        Operante1 = s.Operante1;
        Operante2 = s.Operante2;
        NomeComandante = s.NomeComandante;
        NomeViceComandante = s.NomeViceComandante;
        TimbroLineareRiga1 = s.TimbroLineareRiga1;
        TimbroLineareRiga2 = s.TimbroLineareRiga2;
        TimbroLineareRiga3 = s.TimbroLineareRiga3;
        TimbroLineareRiga4 = s.TimbroLineareRiga4;
        EtichettaComandante = s.EtichettaComandante;
        EtichettaViceComandante = s.EtichettaViceComandante;
        HeaderImagePath = AppPaths.ResolveLogoPath(s.HeaderImagePath);
        RefreshLogoPreview();
    }

    [RelayCommand]
    private void BrowseHeaderImage()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Logo / stemma intestazione",
            Filter = "Immagini|*.jpg;*.jpeg;*.png;*.bmp|Tutti i file|*.*"
        };
        if (dlg.ShowDialog() != true)
            return;

        HeaderImagePath = _store.ImportLogo(dlg.FileName);
        RefreshLogoPreview();
    }

    [RelayCommand]
    private void ResetDefaultLogo()
    {
        AppPaths.EnsureDirectories();
        if (File.Exists(AppPaths.DefaultLogoPath))
            File.Copy(AppPaths.DefaultLogoPath, AppPaths.UserLogoPath, overwrite: true);
        else
            PgFotoDocLogoImporter.TryImportBundledLogoFromLegacySettings(AppPaths.UserLogoPath);

        HeaderImagePath = AppPaths.ResolveLogoPath(AppPaths.UserLogoPath);
        RefreshLogoPreview();
    }

    public AppSettings ToSettings()
    {
        return new AppSettings
        {
            Operante1 = Operante1,
            Operante2 = Operante2,
            NomeComandante = NomeComandante,
            NomeViceComandante = NomeViceComandante,
            TimbroLineareRiga1 = TimbroLineareRiga1,
            TimbroLineareRiga2 = TimbroLineareRiga2,
            TimbroLineareRiga3 = TimbroLineareRiga3,
            TimbroLineareRiga4 = TimbroLineareRiga4,
            EtichettaComandante = EtichettaComandante,
            EtichettaViceComandante = EtichettaViceComandante,
            HeaderImagePath = HeaderImagePath
        };
    }

    public void Save()
    {
        _store.Save(ToSettings());
    }

    private void RefreshLogoPreview()
    {
        var path = AppPaths.ResolveLogoPath(HeaderImagePath);
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            LogoPreview = null;
            return;
        }

        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.UriSource = new Uri(path);
        bmp.DecodePixelWidth = 160;
        bmp.EndInit();
        bmp.Freeze();
        LogoPreview = bmp;
    }
}
