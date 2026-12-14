using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using FotoCrash.App.Models;
using FotoCrash.App.Services;
using FotoCrash.App.Views;

namespace FotoCrash.App.ViewModels;

public partial class MainViewModel : ObservableObject
{
    [ObservableProperty] private object? _currentViewModel;
    [ObservableProperty] private string _title = "PhotoCrash";

    public HomeViewModel Home { get; }
    public EditorViewModel Editor { get; }
    public SettingsStore SettingsStore { get; }
    public ProjectLibrary ProjectLibrary { get; }
    public LicenseService License { get; }

    public MainViewModel()
    {
        AppPaths.EnsureDirectories();
        SettingsStore = new SettingsStore();
        SettingsStore.EnsureLogoAvailable();
        ProjectLibrary = new ProjectLibrary();
        License = LicenseService.Current;
        var docx = new DocxGenerator();

        Home = new HomeViewModel(ProjectLibrary, SettingsStore, License);
        Editor = new EditorViewModel(ProjectLibrary, SettingsStore, docx);

        Home.RequestNewProject += kind =>
        {
            if (kind == DocumentKind.Identificativo && !EnsureDanneggiamentiLicense())
                return;
            Editor.NewProject(kind);
            CurrentViewModel = Editor;
            Title = Editor.WindowTitle;
        };
        Home.RequestOpenProject += path =>
        {
            var kind = ProjectLibrary.PeekKind(path);
            if (kind == DocumentKind.Identificativo && !EnsureDanneggiamentiLicense())
                return;

            Editor.OpenProject(path);
            CurrentViewModel = Editor;
            Title = Editor.WindowTitle;
        };
        Home.RequestOpenSettings += () => RequestOpenSettings?.Invoke();
        Editor.RequestGoHome += () =>
        {
            Home.RefreshProjects();
            Home.RefreshLicenseUi();
            CurrentViewModel = Home;
            Title = "PhotoCrash";
        };
        Editor.RequestOpenSettings += () => RequestOpenSettings?.Invoke();
        Editor.RequestUnlockLicense += () =>
        {
            if (EnsureDanneggiamentiLicense())
                Home.RefreshLicenseUi();
        };
        Editor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(EditorViewModel.WindowTitle) or nameof(EditorViewModel.IsDirty)
                or nameof(EditorViewModel.ProjectName))
                Title = Editor.WindowTitle;
        };

        CurrentViewModel = Home;
    }

    public event Action? RequestOpenSettings;

    public void NotifySettingsClosed() => Home.RefreshLicenseUi();

    public bool ConfirmClose() =>
        CurrentViewModel is not EditorViewModel || Editor.ConfirmDiscardIfDirty();

    private bool EnsureDanneggiamentiLicense()
    {
        if (License.IsDanneggiamentiUnlocked)
            return true;

        var ask = MessageBox.Show(
            "Il fascicolo fotografico reati vari richiede il Modulo Premium.\n\n" +
            $"Per la chiave di licenza contatta: {LicenseService.SupportEmail}\n\n" +
            "Vuoi inserire una chiave ora?",
            "PhotoCrash — Edizione Base",
            MessageBoxButton.YesNo,
            MessageBoxImage.Information);

        if (ask != MessageBoxResult.Yes)
            return false;

        var win = new LicenseWindow(License)
        {
            Owner = Application.Current?.MainWindow
        };
        if (win.ShowDialog() == true && win.LicenseActivated)
        {
            Home.RefreshLicenseUi();
            return true;
        }

        return false;
    }
}
