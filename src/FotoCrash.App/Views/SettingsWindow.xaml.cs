using System.Windows;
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
