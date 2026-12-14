using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using FotoCrash.App.Models;

namespace FotoCrash.App.ViewModels;

public partial class MisurazioniViewModel : ObservableObject
{
    public event Action? Changed;

    [ObservableProperty] private bool _includi;
    [ObservableProperty] private int _a = 1;
    [ObservableProperty] private int _b = 1;
    [ObservableProperty] private int _c = 1;
    [ObservableProperty] private int _d = 1;
    [ObservableProperty] private string _abMetri = string.Empty;
    [ObservableProperty] private bool _tracceEmatiche;
    [ObservableProperty] private string _aTeMetri = string.Empty;
    [ObservableProperty] private string _bTeMetri = string.Empty;
    [ObservableProperty] private string _ppuAMetri = string.Empty;
    [ObservableProperty] private string _ppuBMetri = string.Empty;
    [ObservableProperty] private string _carreggiataTipo = MisurazioniDati.CarreggiataBanchina;
    [ObservableProperty] private string _carreggiataSu = "A";
    [ObservableProperty] private string _carreggiataMetri = string.Empty;
    [ObservableProperty] private bool _segniFrenataScarrocciamento;
    [ObservableProperty] private string _frenataScarrocciamentoMetri = string.Empty;

    public ObservableCollection<MisurazioniPuntoItem> PuntiA { get; } = new();
    public ObservableCollection<MisurazioniPuntoItem> PuntiB { get; } = new();
    public ObservableCollection<MisurazioniPuntoItem> PuntiC { get; } = new();
    public ObservableCollection<MisurazioniPuntoItem> PuntiD { get; } = new();

    public int[] IndiciPuntoOptions { get; } = Enumerable.Range(1, 20).ToArray();

    public string[] CarreggiataTipoOptions { get; } =
    [
        MisurazioniDati.CarreggiataBanchina,
        MisurazioniDati.CarreggiataMezza
    ];

    public string[] CarreggiataSuOptions { get; } = ["A", "B", "C", "D"];

    public string AnteprimaCarreggiataSu => CarreggiataSu?.Trim().ToUpperInvariant() switch
    {
        "B" => $"B{Math.Max(1, B)}",
        "C" => $"C{Math.Max(1, C)}",
        "D" => $"D{Math.Max(1, D)}",
        _ => $"A{Math.Max(1, A)}"
    };

    public MisurazioniViewModel()
    {
        SyncSerie('A', PuntiA, 1, null);
        SyncSerie('B', PuntiB, 1, null);
        SyncSerie('C', PuntiC, 1, null);
        SyncSerie('D', PuntiD, 1, null);
    }

    public void Reset()
    {
        Includi = false;
        A = 1;
        B = 1;
        C = 1;
        D = 1;
        AbMetri = string.Empty;
        TracceEmatiche = false;
        ATeMetri = string.Empty;
        BTeMetri = string.Empty;
        PpuAMetri = string.Empty;
        PpuBMetri = string.Empty;
        CarreggiataTipo = MisurazioniDati.CarreggiataBanchina;
        CarreggiataSu = "A";
        CarreggiataMetri = string.Empty;
        SegniFrenataScarrocciamento = false;
        FrenataScarrocciamentoMetri = string.Empty;
        SyncSerie('A', PuntiA, 1, null);
        SyncSerie('B', PuntiB, 1, null);
        SyncSerie('C', PuntiC, 1, null);
        SyncSerie('D', PuntiD, 1, null);
        OnPropertyChanged(nameof(AnteprimaCarreggiataSu));
    }

    public void Load(MisurazioniDati? data)
    {
        data ??= new MisurazioniDati();
        Includi = data.Includi;
        A = data.A is >= 1 and <= 20 ? data.A : 1;
        B = data.B is >= 1 and <= 20 ? data.B : 1;
        C = data.C is >= 1 and <= 20 ? data.C : 1;
        D = data.D is >= 1 and <= 20 ? data.D : 1;
        AbMetri = data.AbMetri ?? string.Empty;
        TracceEmatiche = data.TracceEmatiche;
        ATeMetri = data.ATeMetri ?? string.Empty;
        BTeMetri = data.BTeMetri ?? string.Empty;
        PpuAMetri = data.PpuAMetri ?? string.Empty;
        PpuBMetri = data.PpuBMetri ?? string.Empty;
        CarreggiataTipo = string.IsNullOrWhiteSpace(data.CarreggiataTipo)
            ? MisurazioniDati.CarreggiataBanchina
            : data.CarreggiataTipo;
        CarreggiataSu = string.IsNullOrWhiteSpace(data.CarreggiataSu) ? "A" : data.CarreggiataSu.Trim().ToUpperInvariant();
        if (CarreggiataSu is not ("A" or "B" or "C" or "D"))
            CarreggiataSu = "A";
        CarreggiataMetri = data.CarreggiataMetri ?? string.Empty;
        SegniFrenataScarrocciamento = data.SegniFrenataScarrocciamento;
        FrenataScarrocciamentoMetri = data.FrenataScarrocciamentoMetri ?? string.Empty;
        SyncSerie('A', PuntiA, A, data.MetriA);
        SyncSerie('B', PuntiB, B, data.MetriB);
        SyncSerie('C', PuntiC, C, data.MetriC);
        SyncSerie('D', PuntiD, D, data.MetriD);
        OnPropertyChanged(nameof(AnteprimaCarreggiataSu));
    }

    public MisurazioniDati ToData() => new()
    {
        Includi = Includi,
        A = A,
        B = B,
        C = C,
        D = D,
        MetriA = PuntiA.Select(p => NormalizeInput(p.Valore)).ToList(),
        MetriB = PuntiB.Select(p => NormalizeInput(p.Valore)).ToList(),
        MetriC = PuntiC.Select(p => NormalizeInput(p.Valore)).ToList(),
        MetriD = PuntiD.Select(p => NormalizeInput(p.Valore)).ToList(),
        AbMetri = NormalizeInput(AbMetri),
        TracceEmatiche = TracceEmatiche,
        ATeMetri = TracceEmatiche ? NormalizeInput(ATeMetri) : string.Empty,
        BTeMetri = TracceEmatiche ? NormalizeInput(BTeMetri) : string.Empty,
        PpuAMetri = NormalizeInput(PpuAMetri),
        PpuBMetri = NormalizeInput(PpuBMetri),
        CarreggiataTipo = CarreggiataTipo,
        CarreggiataSu = CarreggiataSu,
        CarreggiataMetri = NormalizeInput(CarreggiataMetri),
        SegniFrenataScarrocciamento = SegniFrenataScarrocciamento,
        FrenataScarrocciamentoMetri = SegniFrenataScarrocciamento
            ? NormalizeInput(FrenataScarrocciamentoMetri)
            : string.Empty
    };

    /// <summary>Formatta sempre decimali it-IT e suffisso fisso « mt ».</summary>
    public static string FormatMetriMt(string? raw)
    {
        var t = (raw ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(t))
            return "________ mt";

        t = t.Replace("mt", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("m.", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Trim();

        if (TryParseMetri(t, out var value))
            return value.ToString("0.00", CultureInfo.GetCultureInfo("it-IT")) + " mt";

        return t + " mt";
    }

    public static string NormalizeInput(string? raw)
    {
        var t = (raw ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(t))
            return string.Empty;

        t = t.Replace("mt", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("m.", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Trim();

        return TryParseMetri(t, out var value)
            ? value.ToString("0.00", CultureInfo.GetCultureInfo("it-IT"))
            : t;
    }

    private static bool TryParseMetri(string raw, out decimal value)
    {
        var normalized = raw.Replace(',', '.');
        return decimal.TryParse(
                   normalized,
                   NumberStyles.Number,
                   CultureInfo.InvariantCulture,
                   out value)
               || decimal.TryParse(
                   raw,
                   NumberStyles.Number,
                   CultureInfo.GetCultureInfo("it-IT"),
                   out value);
    }

    partial void OnAChanged(int value)
    {
        SyncSerie('A', PuntiA, value, PuntiA.Select(p => p.Valore).ToList());
        OnPropertyChanged(nameof(AnteprimaCarreggiataSu));
        RaiseChanged();
    }

    partial void OnBChanged(int value)
    {
        SyncSerie('B', PuntiB, value, PuntiB.Select(p => p.Valore).ToList());
        OnPropertyChanged(nameof(AnteprimaCarreggiataSu));
        RaiseChanged();
    }

    partial void OnCChanged(int value)
    {
        SyncSerie('C', PuntiC, value, PuntiC.Select(p => p.Valore).ToList());
        OnPropertyChanged(nameof(AnteprimaCarreggiataSu));
        RaiseChanged();
    }

    partial void OnDChanged(int value)
    {
        SyncSerie('D', PuntiD, value, PuntiD.Select(p => p.Valore).ToList());
        OnPropertyChanged(nameof(AnteprimaCarreggiataSu));
        RaiseChanged();
    }

    partial void OnIncludiChanged(bool value) => RaiseChanged();
    partial void OnAbMetriChanged(string value) => RaiseChanged();
    partial void OnTracceEmaticheChanged(bool value)
    {
        if (!value)
        {
            ATeMetri = string.Empty;
            BTeMetri = string.Empty;
        }

        RaiseChanged();
    }

    partial void OnATeMetriChanged(string value) => RaiseChanged();
    partial void OnBTeMetriChanged(string value) => RaiseChanged();
    partial void OnPpuAMetriChanged(string value) => RaiseChanged();
    partial void OnPpuBMetriChanged(string value) => RaiseChanged();
    partial void OnCarreggiataTipoChanged(string value) => RaiseChanged();
    partial void OnCarreggiataSuChanged(string value)
    {
        OnPropertyChanged(nameof(AnteprimaCarreggiataSu));
        RaiseChanged();
    }

    partial void OnCarreggiataMetriChanged(string value) => RaiseChanged();
    partial void OnSegniFrenataScarrocciamentoChanged(bool value)
    {
        if (!value)
            FrenataScarrocciamentoMetri = string.Empty;
        RaiseChanged();
    }

    partial void OnFrenataScarrocciamentoMetriChanged(string value) => RaiseChanged();

    private void SyncSerie(
        char lettera,
        ObservableCollection<MisurazioniPuntoItem> target,
        int count,
        IReadOnlyList<string>? valori)
    {
        var n = Math.Clamp(count, 1, 20);
        while (target.Count > n)
        {
            var last = target[^1];
            last.Changed -= RaiseChanged;
            target.RemoveAt(target.Count - 1);
        }

        for (var i = 0; i < n; i++)
        {
            var etichetta = $"{lettera}{i + 1}";
            var val = valori is not null && i < valori.Count ? valori[i] ?? string.Empty : string.Empty;
            if (i < target.Count)
            {
                if (!string.Equals(target[i].Etichetta, etichetta, StringComparison.Ordinal))
                {
                    target[i].Changed -= RaiseChanged;
                    var keep = valori is null ? target[i].Valore : val;
                    var item = new MisurazioniPuntoItem(etichetta, keep);
                    item.Changed += RaiseChanged;
                    target[i] = item;
                }
                else if (valori is not null)
                {
                    target[i].Valore = val;
                }
            }
            else
            {
                var item = new MisurazioniPuntoItem(etichetta, val);
                item.Changed += RaiseChanged;
                target.Add(item);
            }
        }
    }

    private void RaiseChanged() => Changed?.Invoke();
}
