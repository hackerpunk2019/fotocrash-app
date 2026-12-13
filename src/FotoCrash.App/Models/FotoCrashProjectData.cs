namespace FotoCrash.App.Models;

public sealed class FotoCrashProjectData
{
    public int Version { get; set; } = 1;
    public string Name { get; set; } = "Nuovo progetto";
    public DocumentKind Kind { get; set; } = DocumentKind.Descrittivo;
    public string Oggetto { get; set; } = string.Empty;
    public string Descrizione { get; set; } = string.Empty;
    public string Luogo { get; set; } = string.Empty;
    public DateTime Data { get; set; } = DateTime.Today;
    public string NrFascicolo { get; set; } = string.Empty;
    public string Legenda { get; set; } = string.Empty;
    public string Operante1 { get; set; } = string.Empty;
    public string Operante2 { get; set; } = string.Empty;
    public bool UsaComandante { get; set; } = true;
    /// <summary>Legacy: se true e VerbaleTipo=Nessuno, usa DispositivoConsegnato.</summary>
    public bool InserisciVerbale { get; set; }
    public VerbaleTipo VerbaleTipo { get; set; } = VerbaleTipo.Nessuno;
    public VerbaleDati Verbale { get; set; } = new();
    public int FotoPerPagina { get; set; } = 1;
    public List<PhotoItemData> Photos { get; set; } = new();
}
