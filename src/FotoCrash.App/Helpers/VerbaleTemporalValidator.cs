using System.Globalization;
using FotoCrash.App.Models;
using FotoCrash.App.ViewModels;

namespace FotoCrash.App.Helpers;

/// <summary>Controlla date/orari contraddittori nei verbali (intervalli e sequenze logiche).</summary>
public static class VerbaleTemporalValidator
{
    private static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");
    private static readonly string[] DateFormats =
    [
        "dd/MM/yyyy", "d/M/yyyy", "dd.MM.yyyy", "d.M.yyyy",
        "dd-MM-yyyy", "yyyy-MM-dd", "dd MMMM yyyy", "d MMMM yyyy"
    ];

    public static IReadOnlyList<string> Validate(VerbaleDati? dati, VerbaleTipo tipo)
    {
        var errors = new List<string>();
        if (dati is null || tipo == VerbaleTipo.Nessuno)
            return errors;

        var nascita = TryParseDate(dati.PersonaDataNascita);
        if (nascita is DateTime n && n.Date > DateTime.Today)
            errors.Add("La data di nascita non può essere futura.");

        var rilascio = TryParseDate(dati.DocumentoRilascio);
        if (rilascio is DateTime r)
        {
            if (r.Date > DateTime.Today.AddDays(1))
                errors.Add("La data di rilascio del documento è futura.");
            if (nascita is DateTime n2 && r.Date < n2.Date)
                errors.Add("La data di rilascio del documento è precedente alla nascita.");
        }

        if (tipo == VerbaleTipo.ServizioDanneggiamento)
        {
            // Con ora «ignoto» si confrontano solo le date (ignoto ≠ 00:00).
            if (IsStrictlyBefore(
                    dati.DataFineDanno, dati.OraFineDanno,
                    dati.DataInizioDanno, dati.OraInizioDanno))
                errors.Add("L'intervallo del danno non è valido: la fine è precedente all'inizio.");

            if (IsStrictlyBefore(
                    dati.DataIspezione, dati.OraIspezione,
                    dati.DataFineDanno, dati.OraFineDanno))
                errors.Add("La data/ora di ispezione è precedente alla fine dell'intervallo del danno.");
            else if (TryParseDate(dati.DataFineDanno) is null
                     && IsStrictlyBefore(
                         dati.DataIspezione, dati.OraIspezione,
                         dati.DataInizioDanno, dati.OraInizioDanno))
                errors.Add("La data/ora di ispezione è precedente all'inizio dell'intervallo del danno.");

            if (dati.EmerseTracceUtili
                && IsStrictlyBefore(
                    dati.DataSequestro, dati.OraSequestro,
                    dati.DataIspezione, dati.OraIspezione))
                errors.Add("La data/ora del sequestro è precedente all'ispezione.");
        }

        return errors;
    }

    public static IReadOnlyList<string> ValidateViewModel(VerbaleViewModel vm, VerbaleTipo tipo) =>
        Validate(vm.ToData(), tipo);

    /// <summary>
    /// Se fine &lt; inizio e entrambi valorizzati, riporta la fine all'inizio (stessa data/ora).
    /// Restituisce true se ha corretto qualcosa.
    /// </summary>
    public static bool TryAutoFixInterval(VerbaleViewModel vm) =>
        vm.TryAutoFixDamageInterval();

    /// <summary>
    /// True se a è strettamente precedente a b.
    /// Se manca una data → non confrontabile (false).
    /// Se un'ora è ignoto/vuota → confronto solo sulle date.
    /// </summary>
    public static bool IsStrictlyBefore(
        string? dateA, string? timeA,
        string? dateB, string? timeB)
    {
        var da = TryParseDate(dateA);
        var db = TryParseDate(dateB);
        if (da is null || db is null)
            return false;

        if (!HasKnownTime(timeA) || !HasKnownTime(timeB))
            return da.Value.Date < db.Value.Date;

        var a = da.Value.Date.Add(ParseTime(timeA!.Trim())!.Value);
        var b = db.Value.Date.Add(ParseTime(timeB!.Trim())!.Value);
        return a < b;
    }

    public static DateTime? Combine(string? dateRaw, string? timeRaw)
    {
        var date = TryParseDate(dateRaw);
        if (date is null)
            return null;

        if (string.IsNullOrWhiteSpace(timeRaw) || IsIgnoto(timeRaw))
            return date.Value.Date;

        var ts = ParseTime(timeRaw);
        return ts is null ? date.Value.Date : date.Value.Date.Add(ts.Value);
    }

    public static DateTime? TryParseDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || IsIgnoto(raw))
            return null;

        if (DateTime.TryParseExact(raw.Trim(), DateFormats, It, DateTimeStyles.None, out var dt))
            return dt.Date;
        if (DateTime.TryParse(raw, It, DateTimeStyles.None, out dt))
            return dt.Date;
        return null;
    }

    public static bool HasKnownTime(string? value) =>
        !string.IsNullOrWhiteSpace(value) && !IsIgnoto(value) && ParseTime(value) is not null;

    private static TimeSpan? ParseTime(string raw)
    {
        var t = raw.Trim().Replace('.', ':');
        if (TimeSpan.TryParseExact(t, new[] { "h\\:mm", "hh\\:mm", "h\\:mm\\:ss", "hh\\:mm\\:ss" }, It, out var ts)
            || TimeSpan.TryParse(t, It, out ts))
        {
            if (ts < TimeSpan.Zero || ts >= TimeSpan.FromDays(1))
                return null;
            return ts;
        }

        return null;
    }

    private static bool IsIgnoto(string? value) =>
        string.Equals(value?.Trim(), VerbaleViewModel.Ignoto, StringComparison.OrdinalIgnoreCase);
}
