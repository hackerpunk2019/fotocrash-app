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

    /// <summary>True se la foto è una panoramica satellitare Google Maps.</summary>
    public bool IsSatelliteMap { get; set; }

    /// <summary>Codice livello Google (s/y/m/t).</summary>
    public string MapLayer { get; set; } = "s";

    public double? MapLat { get; set; }
    public double? MapLon { get; set; }
}
