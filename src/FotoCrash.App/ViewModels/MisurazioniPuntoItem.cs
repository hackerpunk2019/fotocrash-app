using CommunityToolkit.Mvvm.ComponentModel;

namespace FotoCrash.App.ViewModels;

public partial class MisurazioniPuntoItem : ObservableObject
{
    public event Action? Changed;

    public string Etichetta { get; }

    [ObservableProperty] private string _valore = string.Empty;

    public MisurazioniPuntoItem(string etichetta, string? valore = null)
    {
        Etichetta = etichetta;
        _valore = valore ?? string.Empty;
    }

    partial void OnValoreChanged(string value) => Changed?.Invoke();
}
