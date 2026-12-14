using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FotoCrash.App.Helpers;
using FotoCrash.App.Models;
using FotoCrash.App.Services;
using FotoCrash.App.Views;

namespace FotoCrash.App.ViewModels;

public partial class HomeViewModel : ObservableObject
{
    private readonly ProjectLibrary _library;
    private readonly SettingsStore _settingsStore;
    private readonly LicenseService _license;

    public event Action<DocumentKind>? RequestNewProject;
    public event Action<string>? RequestOpenProject;
    public event Action? RequestOpenSettings;
    public event Action? LicenseChanged;

    public ObservableCollection<ProjectListItem> Projects { get; } = new();

    [ObservableProperty] private ProjectListItem? _selectedProject;
    [ObservableProperty] private bool _updateAvailable;
    [ObservableProperty] private string _updateBannerText = string.Empty;

    public bool HasSelection => SelectedProject is not null;
    public bool HasProjects => Projects.Count > 0;
    public bool HasNoProjects => Projects.Count == 0;

    public bool IsDanneggiamentiUnlocked => _license.IsDanneggiamentiUnlocked;
    public bool IsDanneggiamentiLocked => !_license.IsDanneggiamentiUnlocked;
    public string EditionLabel => _license.EditionLabel;
    public string LicenseStatusText => _license.StatusText;

    public HomeViewModel(ProjectLibrary library, SettingsStore settingsStore, LicenseService? license = null)
    {
        _library = library;
        _settingsStore = settingsStore;
        _license = license ?? LicenseService.Current;
        _settingsStore.EnsureLogoAvailable();
        RefreshProjects();
        _ = CheckForUpdatesAsync();
    }

    private async Task CheckForUpdatesAsync()
    {
        try
        {
            var result = await UpdateCheckService.CheckAsync().ConfigureAwait(false);
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null)
                return;

            await dispatcher.InvokeAsync(() =>
            {
                if (result is null || !result.UpdateAvailable)
                {
                    UpdateAvailable = false;
                    UpdateBannerText = string.Empty;
                    return;
                }

                UpdateAvailable = true;
                UpdateBannerText =
                    $"Update fix disponibile: {result.LatestLabel} (tua v{AppInfo.Version}) — scarica portable da Releases";
            });
        }
        catch (Exception ex)
        {
            ErrorLog.Write("CheckForUpdates", ex);
        }
    }

    [RelayCommand]
    private void OpenUpdateFix() => AppInfo.OpenRepositoryInBrowser();

    public void RefreshLicenseUi()
    {
        _license.Reload();
        OnPropertyChanged(nameof(IsDanneggiamentiUnlocked));
        OnPropertyChanged(nameof(IsDanneggiamentiLocked));
        OnPropertyChanged(nameof(EditionLabel));
        OnPropertyChanged(nameof(LicenseStatusText));
        NewIdentificativoCommand.NotifyCanExecuteChanged();
        LicenseChanged?.Invoke();
    }

    public void RefreshProjects()
    {
        Projects.Clear();
        foreach (var item in _library.ListProjects())
            Projects.Add(item);
        OnPropertyChanged(nameof(HasProjects));
        OnPropertyChanged(nameof(HasNoProjects));
        OnPropertyChanged(nameof(HasSelection));
        OpenSelectedCommand.NotifyCanExecuteChanged();
        RenameSelectedCommand.NotifyCanExecuteChanged();
        DeleteSelectedCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedProjectChanged(ProjectListItem? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        OpenSelectedCommand.NotifyCanExecuteChanged();
        RenameSelectedCommand.NotifyCanExecuteChanged();
        DeleteSelectedCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void NewDescrittivo() => RequestNewProject?.Invoke(DocumentKind.Descrittivo);

    [RelayCommand(CanExecute = nameof(IsDanneggiamentiUnlocked))]
    private void NewIdentificativo() => RequestNewProject?.Invoke(DocumentKind.Identificativo);

    [RelayCommand]
    private void UnlockDanneggiamenti()
    {
        var win = new LicenseWindow(_license)
        {
            Owner = Application.Current?.MainWindow
        };
        if (win.ShowDialog() == true && win.LicenseActivated)
            RefreshLicenseUi();
    }

    [RelayCommand]
    private void RequestLicenseEmail()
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

    [RelayCommand(CanExecute = nameof(HasSelection))]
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

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void DeleteSelected()
    {
        if (SelectedProject is null)
            return;

        var name = SelectedProject.Name;
        if (MessageBox.Show(
                $"Eliminare il progetto \"{name}\"?",
                "PhotoCrash",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        _library.Delete(SelectedProject.Path);
        RefreshProjects();
        SelectedProject = null;
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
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
            MessageBox.Show(ex.Message, "PhotoCrash", MessageBoxButton.OK, MessageBoxImage.Error);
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
