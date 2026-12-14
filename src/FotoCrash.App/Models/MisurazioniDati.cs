namespace FotoCrash.App.Models;

/// <summary>
/// Rilievo misure per fascicolo sinistri (punti A/B/C/D, TE, A–B, A–TE, B–TE, PPU, carreggiata).
/// </summary>
public sealed class MisurazioniDati
{
    /// <summary>Se true, genera la pagina misurazioni nel Word.</summary>
    public bool Includi { get; set; }

    /// <summary>Quanti punti A (genera A1…An).</summary>
    public int A { get; set; } = 1;

    public int B { get; set; } = 1;
    public int C { get; set; } = 1;
    public int D { get; set; } = 1;

    /// <summary>Metri per A1…An (stesso ordine).</summary>
    public List<string> MetriA { get; set; } = new();

    public List<string> MetriB { get; set; } = new();
    public List<string> MetriC { get; set; } = new();
    public List<string> MetriD { get; set; } = new();

    /// <summary>Distanza A–B in metri (decimali ammessi).</summary>
    public string AbMetri { get; set; } = string.Empty;

    /// <summary>True se presenti tracce ematiche (TE).</summary>
    public bool TracceEmatiche { get; set; }

    /// <summary>Distanza A–TE (tracce ematiche) in metri.</summary>
    public string ATeMetri { get; set; } = string.Empty;

    /// <summary>Distanza B–TE (tracce ematiche) in metri.</summary>
    public string BTeMetri { get; set; } = string.Empty;

    public string PpuAMetri { get; set; } = string.Empty;
    public string PpuBMetri { get; set; } = string.Empty;

    public const string TeLabel = "TE";
    public const string TeDescrizione = "Tracce ematiche";

    /// <summary>
    /// «Larghezza carreggiata (banchina a banchina)» oppure «1/2 carreggiata».
    /// </summary>
    public string CarreggiataTipo { get; set; } = CarreggiataBanchina;

    /// <summary>Punto di riferimento carreggiata: A, B, C o D.</summary>
    public string CarreggiataSu { get; set; } = "A";

    public string CarreggiataMetri { get; set; } = string.Empty;

    /// <summary>True se presenti segni di frenata/scarrocciamento.</summary>
    public bool SegniFrenataScarrocciamento { get; set; }

    /// <summary>Lunghezza segni di frenata/scarrocciamento (mt), se presenti.</summary>
    public string FrenataScarrocciamentoMetri { get; set; } = string.Empty;

    public const string CarreggiataBanchina = "Larghezza carreggiata (banchina a banchina)";
    public const string CarreggiataMezza = "1/2 carreggiata";

    public string EtichettaCarreggiataSu => CarreggiataSu?.Trim().ToUpperInvariant() switch
    {
        "B" => $"B{Math.Max(1, B)}",
        "C" => $"C{Math.Max(1, C)}",
        "D" => $"D{Math.Max(1, D)}",
        _ => $"A{Math.Max(1, A)}"
    };
}
