using System.Text.RegularExpressions;

namespace FotoCrash.App.Helpers;

/// <summary>
/// Estrae via + nr/km e comune solo da «Dettagli contenuto» (mai dal luogo di protocollazione).
/// </summary>
public static partial class SinistroAddressParser
{
    [GeneratedRegex(
        @"in\s+via\s+(?<via>.+?)\s+(?<kind>nr\./km|nr\.?|n\.?|numero|km\.?)\s*(?<ref>[^\s,]+)\s+del\s+comune\s+di\s+(?<comune>.+?)(?=,|\.|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ViaRefComuneRegex();

    [GeneratedRegex(
        @"in\s+via\s+(?<via>.+?)\s+del\s+comune\s+di\s+(?<comune>.+?)(?=,|\.|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ViaComuneRegex();

    /// <summary>Query da campi strutturati (preferito).</summary>
    public static bool TryBuildQueryFromFields(
        string? via,
        string? rifTipo,
        string? rifValore,
        string? comune,
        out string query,
        out string label)
    {
        query = string.Empty;
        label = string.Empty;
        via = Clean(via);
        comune = Clean(comune);
        rifValore = Clean(rifValore);
        if (string.IsNullOrWhiteSpace(via) || string.IsNullOrWhiteSpace(comune))
            return false;

        var isKm = (rifTipo ?? string.Empty).Contains("km", StringComparison.OrdinalIgnoreCase);
        var street = via!;
        if (!string.IsNullOrWhiteSpace(rifValore))
            street = isKm ? $"{via} km {rifValore}" : $"{via} {rifValore}";

        query = $"{street}, {comune}, Italia";
        label = string.IsNullOrWhiteSpace(rifValore)
            ? $"{via}, {comune}"
            : isKm
                ? $"{via} km {rifValore}, {comune}"
                : $"{via} nr. {rifValore}, {comune}";
        return true;
    }

    /// <summary>
    /// Fallback: parsing testo libero «Dettagli contenuto».
    /// </summary>
    public static bool TryBuildQueryFromDettagli(
        string? dettagliContenuto,
        out string query,
        out string label)
    {
        query = string.Empty;
        label = string.Empty;

        var text = (dettagliContenuto ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string? via = null;
        string? refNum = null;
        var isKm = false;
        string? comune = null;

        var mRef = ViaRefComuneRegex().Match(text);
        if (mRef.Success)
        {
            via = Clean(mRef.Groups["via"].Value);
            refNum = Clean(mRef.Groups["ref"].Value);
            comune = Clean(mRef.Groups["comune"].Value);
            var kind = mRef.Groups["kind"].Value;
            isKm = kind.Contains("km", StringComparison.OrdinalIgnoreCase)
                   && !kind.Contains("nr", StringComparison.OrdinalIgnoreCase);
            if (kind.Contains("nr./km", StringComparison.OrdinalIgnoreCase)
                && refNum is not null
                && (refNum.Contains(',') || refNum.Contains('.')))
                isKm = true;
        }
        else
        {
            var m2 = ViaComuneRegex().Match(text);
            if (m2.Success)
            {
                via = Clean(m2.Groups["via"].Value);
                comune = Clean(m2.Groups["comune"].Value);
            }
        }

        return TryBuildQueryFromFields(via, isKm ? "km" : "nr.", refNum, comune, out query, out label);
    }

    public static void TryParseIntoFields(
        string? dettagliContenuto,
        out DateTime? data,
        out string ore,
        out string via,
        out string rifTipo,
        out string rifValore,
        out string comune)
    {
        data = null;
        ore = string.Empty;
        via = string.Empty;
        rifTipo = "nr.";
        rifValore = string.Empty;
        comune = string.Empty;

        var text = dettagliContenuto ?? string.Empty;
        var mData = Regex.Match(
            text,
            @"in\s+data\s+(?<d>\d{1,2}[./-]\d{1,2}[./-]\d{2,4})",
            RegexOptions.IgnoreCase);
        if (mData.Success && DateTime.TryParse(mData.Groups["d"].Value.Replace('.', '/'), out var dt))
            data = dt;

        var mOre = Regex.Match(
            text,
            @"ore\s+(?<o>\d{1,2}[:.]\d{2})",
            RegexOptions.IgnoreCase);
        if (mOre.Success)
            ore = mOre.Groups["o"].Value.Replace('.', ':');

        var mRef = ViaRefComuneRegex().Match(text);
        if (mRef.Success)
        {
            via = Clean(mRef.Groups["via"].Value) ?? string.Empty;
            rifValore = Clean(mRef.Groups["ref"].Value) ?? string.Empty;
            comune = Clean(mRef.Groups["comune"].Value) ?? string.Empty;
            var kind = mRef.Groups["kind"].Value;
            rifTipo = kind.Contains("km", StringComparison.OrdinalIgnoreCase)
                      && !kind.StartsWith("nr", StringComparison.OrdinalIgnoreCase)
                ? "km"
                : "nr.";
            return;
        }

        var m2 = ViaComuneRegex().Match(text);
        if (m2.Success)
        {
            via = Clean(m2.Groups["via"].Value) ?? string.Empty;
            comune = Clean(m2.Groups["comune"].Value) ?? string.Empty;
        }
    }

    private static string? Clean(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;
        var t = raw.Trim().Trim(',', '.', ';');
        t = t.Replace('_', ' ').Trim();
        while (t.Contains("  ", StringComparison.Ordinal))
            t = t.Replace("  ", " ", StringComparison.Ordinal);
        if (string.IsNullOrWhiteSpace(t) || IsBlankPlaceholder(t))
            return null;
        return t;
    }

    private static bool IsBlankPlaceholder(string t) =>
        t.All(c => c is ' ' or '-' or '.' or '_')
        || t.Contains("____", StringComparison.Ordinal);
}
