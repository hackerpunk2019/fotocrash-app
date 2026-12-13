namespace FotoCrash.App.Models;

/// <summary>Tipologie didascalia (titolo in grassetto) per tipo fascicolo.</summary>
public static class PhotoTipoOpzioni
{
    // Sinistri
    public const string PanoramicaMarcia = "Panoramica direzione di marcia";
    public const string PuntoUrto = "Punto d'urto";

    // Danneggiamenti
    public const string PanoramicaSemplice = "Panoramica semplice";
    public const string PuntoEffrazione = "Punto di effrazione";

    // Comuni
    public const string Dettaglio = "Dettaglio/particolare";
    public const string PanoramicaAlto = "Panoramica dall'alto";
    public const string AltreProspettive = "Altre prospettive";

    public static IReadOnlyList<string> Sinistri { get; } =
    [
        PanoramicaMarcia,
        Dettaglio,
        PanoramicaAlto,
        PuntoUrto,
        AltreProspettive
    ];

    public static IReadOnlyList<string> Danneggiamenti { get; } =
    [
        PanoramicaSemplice,
        Dettaglio,
        PanoramicaAlto,
        PuntoEffrazione,
        AltreProspettive
    ];

    public static IReadOnlyList<string> ForKind(DocumentKind kind) =>
        kind == DocumentKind.Identificativo ? Danneggiamenti : Sinistri;

    public static string DefaultForKind(DocumentKind kind) =>
        ForKind(kind)[0];
}
