namespace FotoCrash.App.Models;

public sealed class PhotoItemData
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string FileName { get; set; } = string.Empty;
    /// <summary>Titolo didascalia (es. Panoramica direzione di marcia).</summary>
    public string Tipo { get; set; } = string.Empty;
    public string Descrizione { get; set; } = string.Empty;
    public int RotationDegrees { get; set; }
    public int SortIndex { get; set; }
}
