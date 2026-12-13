using System.ComponentModel;
using System.Windows;
using FotoCrash.App.Helpers;
using FotoCrash.App.ViewModels;
using FotoCrash.App.Views;

namespace FotoCrash.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm = new();

    public MainWindow()
    {
        InitializeComponent();
        Icon = AppAssets.LoadIconFrame(AppAssets.IconPath);
        DataContext = _vm;
        _vm.RequestOpenSettings += OpenSettings;
        Closing += OnClosing;
    }

    private void OpenSettings()
    {
        var win = new SettingsWindow(_vm.SettingsStore) { Owner = this };
        win.ShowDialog();
        _vm.NotifySettingsClosed();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_vm.ConfirmClose())
            e.Cancel = true;
    }
}
