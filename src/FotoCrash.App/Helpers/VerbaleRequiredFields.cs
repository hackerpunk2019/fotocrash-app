using FotoCrash.App.Models;
using FotoCrash.App.ViewModels;

namespace FotoCrash.App.Helpers;

/// <summary>Checklist campi minimi prima della generazione Word.</summary>
public static class VerbaleRequiredFields
{
    public static IReadOnlyList<string> Validate(FotoCrashProjectData project)
    {
        var errors = new List<string>();
        var tipo = project.VerbaleTipo != VerbaleTipo.Nessuno
            ? project.VerbaleTipo
            : (project.InserisciVerbale ? VerbaleTipo.DispositivoConsegnato : VerbaleTipo.Nessuno);

        if (tipo == VerbaleTipo.Nessuno)
            return errors;

        var v = project.Verbale ?? new VerbaleDati();

        if (ContainsPersonalizza(v.OrigineDenuncia))
            errors.Add("Scegli o completa l'origine denuncia (non lasciare «(PERSONALIZZA TU)»).");
        if (tipo == VerbaleTipo.DispositivoConsegnato)
        {
            if (IsBlank(v.PersonaNome))
                errors.Add("Inserisci il nominativo della persona.");
            if (IsBlank(v.Dispositivo) || ContainsPersonalizza(v.Dispositivo))
                errors.Add("Indica il dispositivo consegnato.");
            if (IsBlank(v.Reato))
                errors.Add("Indica il reato / oggetto della querela.");
            if (!HasElencoContent(v.ElencoFile))
                errors.Add("Compila almeno una voce nell'elenco file.");
        }

        if (tipo == VerbaleTipo.ServizioDanneggiamento)
        {
            if (IsBlank(v.OggettoDanno) || ContainsPersonalizza(v.OggettoDanno))
                errors.Add("Indica l'oggetto danneggiato.");
            if (!HasElencoContent(v.ElencoDanni))
                errors.Add("Compila almeno una voce nell'elenco danni.");

            var isCo = (v.OrigineDenuncia ?? string.Empty)
                .Contains("Centrale Operativa", StringComparison.OrdinalIgnoreCase);
            if (!isCo && IsBlank(v.PersonaNome))
                errors.Add("Inserisci il nominativo del denunciante.");
            if (isCo && IsBlank(v.CentraleOperativa))
                errors.Add("Indica la sede della Centrale Operativa.");
            if (isCo && IsBlank(v.InterventoVia))
                errors.Add("Indica la via / indirizzo dell'intervento dalla Centrale.");
            if (isCo && IsBlank(v.InterventoComune))
                errors.Add("Indica il comune dell'intervento dalla Centrale.");

            if (v.EmerseTracceUtili)
            {
                if (IsBlank(v.OggettoSequestro) && !HasElencoContent(v.ElencoOggettiSequestro))
                    errors.Add("Sequestro attivo: indica l'oggetto sequestrato o compila l'elenco.");
                if (IsBlank(v.PersonaSequestro) && IsBlank(v.PersonaNome))
                    errors.Add("Sequestro attivo: indica il nominativo (a carico di / proprietario).");
                if (ContainsPersonalizza(v.PersonaSequestro)
                    || ContainsPersonalizza(v.OggettoSequestro)
                    || ContainsPersonalizza(v.ContestoProprietaSequestro))
                    errors.Add("Completa i campi sequestro lasciati su «(PERSONALIZZA TU)».");
            }
        }

        return errors;
    }

    private static bool IsBlank(string? value) => string.IsNullOrWhiteSpace(value);

    private static bool ContainsPersonalizza(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Contains(VerbaleViewModel.PersonalizzaTu, StringComparison.OrdinalIgnoreCase);

    private static bool HasElencoContent(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        foreach (var line in raw.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var t = line.Trim();
            if (string.IsNullOrWhiteSpace(t) || ContainsPersonalizza(t))
                continue;
            var m = System.Text.RegularExpressions.Regex.Match(t, @"^\d+[\)\.\-]\s*(.*)$");
            var body = m.Success ? m.Groups[1].Value.Trim() : t;
            if (!string.IsNullOrWhiteSpace(body) && !ContainsPersonalizza(body))
                return true;
        }

        return false;
    }
}
