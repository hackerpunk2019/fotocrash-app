namespace FotoCrash.App.Models;

public sealed class AppSettings
{
    public string Operante1 { get; set; } = string.Empty;
    public string Operante2 { get; set; } = string.Empty;
    public string NomeComandante { get; set; } = string.Empty;
    public string NomeViceComandante { get; set; } = string.Empty;
    public string TimbroLineareRiga1 { get; set; } = string.Empty;
    public string TimbroLineareRiga2 { get; set; } = string.Empty;
    public string TimbroLineareRiga3 { get; set; } = string.Empty;
    public string TimbroLineareRiga4 { get; set; } = string.Empty;
    public string EtichettaComandante { get; set; } = "Il Comandante";
    public string EtichettaViceComandante { get; set; } = "Il Vice Comandante";
    /// <summary>Relative or absolute path to logo; empty = use bundled/default.</summary>
    public string HeaderImagePath { get; set; } = string.Empty;

    // Legacy compatibility when reading old settings.json
    public string NomeUtente
    {
        get => Operante1;
        set
        {
            if (string.IsNullOrWhiteSpace(Operante1) && !string.IsNullOrWhiteSpace(value))
                Operante1 = value;
        }
    }

    public string Comandante
    {
        get => EtichettaComandante;
        set
        {
            if (!string.IsNullOrWhiteSpace(value))
                EtichettaComandante = value;
        }
    }

    public string ViceComandante
    {
        get => EtichettaViceComandante;
        set
        {
            if (!string.IsNullOrWhiteSpace(value))
                EtichettaViceComandante = value;
        }
    }
}
