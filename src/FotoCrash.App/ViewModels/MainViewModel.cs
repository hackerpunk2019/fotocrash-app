using CommunityToolkit.Mvvm.ComponentModel;
using FotoCrash.App.Models;
using FotoCrash.App.Services;

namespace FotoCrash.App.ViewModels;

public partial class MainViewModel : ObservableObject
{
    [ObservableProperty] private object? _currentViewModel;
    [ObservableProperty] private string _title = "FotoCrash";

    public HomeViewModel Home { get; }
    public EditorViewModel Editor { get; }
    public SettingsStore SettingsStore { get; }
    public ProjectLibrary ProjectLibrary { get; }

    public MainViewModel()
    {
        AppPaths.EnsureDirectories();
        SettingsStore = new SettingsStore();
        SettingsStore.EnsureLogoAvailable();
        ProjectLibrary = new ProjectLibrary();
        var docx = new DocxGenerator();

        Home = new HomeViewModel(ProjectLibrary, SettingsStore);
        Editor = new EditorViewModel(ProjectLibrary, SettingsStore, docx);

        Home.RequestNewProject += kind =>
        {
            Editor.NewProject(kind);
            CurrentViewModel = Editor;
            Title = Editor.WindowTitle;
        };
        Home.RequestOpenProject += path =>
        {
            Editor.OpenProject(path);
            CurrentViewModel = Editor;
            Title = Editor.WindowTitle;
        };
        Home.RequestOpenSettings += () => RequestOpenSettings?.Invoke();
        Editor.RequestGoHome += () =>
        {
            Home.RefreshProjects();
            CurrentViewModel = Home;
            Title = "FotoCrash";
        };
        Editor.RequestOpenSettings += () => RequestOpenSettings?.Invoke();
        Editor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(EditorViewModel.WindowTitle) or nameof(EditorViewModel.IsDirty)
                or nameof(EditorViewModel.ProjectName))
                Title = Editor.WindowTitle;
        };

        CurrentViewModel = Home;
    }

    public event Action? RequestOpenSettings;

    public bool ConfirmClose() =>
        CurrentViewModel is not EditorViewModel || Editor.ConfirmDiscardIfDirty();
}
