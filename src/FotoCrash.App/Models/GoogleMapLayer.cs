namespace FotoCrash.App.Models;

/// <summary>Livelli tile Google Maps (parametro lyrs).</summary>
public sealed record GoogleMapLayer(string Code, string Label)
{
    public const string Satellite = "s";
    public const string Hybrid = "y";
    public const string Roadmap = "m";
    public const string Terrain = "t";

    public static IReadOnlyList<GoogleMapLayer> All { get; } =
    [
        new(Satellite, "Satellitare"),
        new(Hybrid, "Ibrida (satellite + etichette)"),
        new(Roadmap, "Stradale"),
        new(Terrain, "Rilievo / terrain")
    ];

    public static string LabelFor(string? code)
    {
        var c = string.IsNullOrWhiteSpace(code) ? Satellite : code.Trim();
        return All.FirstOrDefault(x => x.Code.Equals(c, StringComparison.OrdinalIgnoreCase))?.Label
               ?? All[0].Label;
    }

    public static string Normalize(string? code)
    {
        var c = (code ?? string.Empty).Trim();
        return All.Any(x => x.Code.Equals(c, StringComparison.OrdinalIgnoreCase))
            ? c
            : Satellite;
    }
}
