using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FotoCrash.App.Models;
using FotoCrash.App.Services;

namespace FotoCrash.App.ViewModels;

public partial class HomeViewModel : ObservableObject
{
    private readonly ProjectLibrary _library;
    private readonly SettingsStore _settingsStore;

    public event Action<DocumentKind>? RequestNewProject;
    public event Action<string>? RequestOpenProject;
    public event Action? RequestOpenSettings;

    public ObservableCollection<ProjectListItem> Projects { get; } = new();

    [ObservableProperty] private ProjectListItem? _selectedProject;

    public HomeViewModel(ProjectLibrary library, SettingsStore settingsStore)
    {
        _library = library;
        _settingsStore = settingsStore;
        _settingsStore.EnsureLogoAvailable();
        RefreshProjects();
    }

    public void RefreshProjects()
    {
        Projects.Clear();
        foreach (var item in _library.ListProjects())
            Projects.Add(item);
    }

    [RelayCommand]
    private void NewDescrittivo() => RequestNewProject?.Invoke(DocumentKind.Descrittivo);

    [RelayCommand]
    private void NewIdentificativo() => RequestNewProject?.Invoke(DocumentKind.Identificativo);

    [RelayCommand]
    private void OpenSelected()
    {
        if (SelectedProject is null)
            return;
        RequestOpenProject?.Invoke(SelectedProject.Path);
    }

    [RelayCommand]
    private void OpenProject(ProjectListItem? item)
    {
        if (item is null)
            return;
        RequestOpenProject?.Invoke(item.Path);
    }

    [RelayCommand]
    private void DeleteSelected()
    {
        if (SelectedProject is null)
            return;

        var name = SelectedProject.Name;
        if (MessageBox.Show(
                $"Eliminare il progetto \"{name}\"?",
                "FotoCrash",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        _library.Delete(SelectedProject.Path);
        RefreshProjects();
        SelectedProject = null;
    }

    [RelayCommand]
    private void RenameSelected()
    {
        if (SelectedProject is null)
            return;

        var input = PromptName("Rinomina progetto", SelectedProject.Name);
        if (string.IsNullOrWhiteSpace(input) ||
            string.Equals(input, SelectedProject.Name, StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            _library.Rename(SelectedProject.Path, input);
            RefreshProjects();
            SelectedProject = Projects.FirstOrDefault(p =>
                string.Equals(p.Name, ProjectLibrary.Sanitize(input), StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "FotoCrash", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    [RelayCommand]
    private void OpenSettings() => RequestOpenSettings?.Invoke();

    private static string? PromptName(string title, string current)
    {
        var win = new Window
        {
            Title = title,
            Width = 420,
            Height = 160,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Owner = Application.Current?.MainWindow
        };

        var box = new System.Windows.Controls.TextBox
        {
            Text = current,
            Margin = new Thickness(16, 16, 16, 8)
        };
        var ok = new System.Windows.Controls.Button
        {
            Content = "OK",
            Width = 90,
            Margin = new Thickness(0, 0, 8, 0),
            IsDefault = true
        };
        var cancel = new System.Windows.Controls.Button
        {
            Content = "Annulla",
            Width = 90,
            IsCancel = true
        };

        string? result = null;
        ok.Click += (_, _) =>
        {
            result = box.Text?.Trim();
            win.DialogResult = true;
            win.Close();
        };
        cancel.Click += (_, _) =>
        {
            win.DialogResult = false;
            win.Close();
        };

        var buttons = new System.Windows.Controls.StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(16, 8, 16, 16)
        };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var panel = new System.Windows.Controls.DockPanel();
        System.Windows.Controls.DockPanel.SetDock(buttons, System.Windows.Controls.Dock.Bottom);
        panel.Children.Add(buttons);
        panel.Children.Add(box);
        win.Content = panel;
        box.SelectAll();
        box.Focus();
        return win.ShowDialog() == true ? result : null;
    }
}
