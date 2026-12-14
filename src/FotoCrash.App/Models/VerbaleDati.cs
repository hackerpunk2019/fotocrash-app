namespace FotoCrash.App.Models;

/// <summary>Campi modificabili per i verbali del fascicolo identificativo.</summary>
public sealed class VerbaleDati
{
    // Persona (condiviso)
    public string PersonaNome { get; set; } = string.Empty;
    public string PersonaNatoA { get; set; } = string.Empty;
    public string PersonaDataNascita { get; set; } = string.Empty;
    public string PersonaResidenza { get; set; } = string.Empty;
    /// <summary>Via e numero civico (es. Via Roma n. 12).</summary>
    public string PersonaIndirizzoCivico { get; set; } = string.Empty;
    public string PersonaTel { get; set; } = string.Empty;
    public string PersonaStatoCivile { get; set; } = string.Empty;
    public string PersonaProfessione { get; set; } = string.Empty;

    // Documento identità (dispositivo)
    public string DocumentoTipo { get; set; } = "carta d'identità elettronica";
    public string DocumentoNr { get; set; } = string.Empty;
    public string DocumentoRilascio { get; set; } = string.Empty;

    // Dispositivo / acquisizione
    public string Reato { get; set; } = string.Empty;
    public string Dispositivo { get; set; } = "pennetta USB";
    public string DataVerbale { get; set; } = string.Empty;
    public string OraVerbale { get; set; } = string.Empty;
    public string LuogoUfficio { get; set; } = string.Empty;
    public string Verbalizzante { get; set; } = string.Empty;
    public string ElencoFile { get; set; } = "1) \n2) \n3) \n4) \n5) ";

    // Relazione / annotazione di servizio (oggetto generico: auto, muretto, porta, …)
    /// <summary>Derivato dall'origine: Relazione di servizio (Ufficio) / Annotazione di P.G. (Centrale).</summary>
    public string TipoAtto { get; set; } = "Relazione di servizio";
    /// <summary>
    /// "Denuncia in Ufficio" oppure "Intervento Centrale Operativa".
    /// </summary>
    public string OrigineDenuncia { get; set; } = "Denuncia in Ufficio";
    /// <summary>Es. "Marcianise", "Bari" — usato se OrigineDenuncia = Intervento Centrale Operativa.</summary>
    public string CentraleOperativa { get; set; } = string.Empty;
    /// <summary>Via/piazza dell'intervento segnalato dalla Centrale Operativa.</summary>
    public string InterventoVia { get; set; } = string.Empty;
    /// <summary>Comune dell'intervento segnalato dalla Centrale Operativa.</summary>
    public string InterventoComune { get; set; } = string.Empty;
    /// <summary>Cosa è stato danneggiato: autovettura, muretto, porta, cancello, …</summary>
    public string OggettoDanno { get; set; } = string.Empty;
    /// <summary>Dettagli oggetto (marca/modello/targa, materiale, ubicazione, …).</summary>
    public string DescrizioneOggetto { get; set; } = string.Empty;
    public string OraIspezione { get; set; } = string.Empty;
    public string DataIspezione { get; set; } = string.Empty;
    // Legacy veicolo (compatibilità progetti vecchi → confluiti in DescrizioneOggetto)
    public string VeicoloMarca { get; set; } = string.Empty;
    public string VeicoloModello { get; set; } = string.Empty;
    public string VeicoloColore { get; set; } = string.Empty;
    public string VeicoloTarga { get; set; } = string.Empty;
    public string Anno { get; set; } = string.Empty;
    public string Giorno { get; set; } = string.Empty;
    public string Mese { get; set; } = string.Empty;
    public string LuogoRelazione { get; set; } = string.Empty;
    public string OraRelazione { get; set; } = string.Empty;
    public string Turno { get; set; } = string.Empty;
    public string OraInizioDanno { get; set; } = string.Empty;
    public string DataInizioDanno { get; set; } = string.Empty;
    public string OraFineDanno { get; set; } = string.Empty;
    public string DataFineDanno { get; set; } = string.Empty;
    /// <summary>Dove si trovava l'oggetto al momento del danno / ispezione.</summary>
    public string LuogoOggetto { get; set; } = string.Empty;
    /// <summary>Legacy alias di LuogoOggetto.</summary>
    public string LuoghiParcheggio
    {
        get => LuogoOggetto;
        set
        {
            if (!string.IsNullOrWhiteSpace(value) && string.IsNullOrWhiteSpace(LuogoOggetto))
                LuogoOggetto = value;
        }
    }
    public string ElencoDanni { get; set; } = DefaultElencoDanni;
    public string NoteIspezione { get; set; } = NoteIspezioneNegative;

    /// <summary>Elenco danni precompilato (modificabile in editor).</summary>
    public const string DefaultElencoDanni =
        "1) taglio / lacerazione\n" +
        "2) piegatura\n" +
        "3) bruciatura / combustione";

    /// <summary>Se true: note positive + genera verbale di sequestro.</summary>
    public bool EmerseTracceUtili { get; set; }

    public const string NoteIspezioneNegative =
        "Dall'ispezione effettuata non sono emerse tracce utili per addivenire all'identificazione degli autori del gesto delittuoso.";

    public const string NoteIspezionePositive =
        "Dall'ispezione effettuata sono emerse tracce utili per addivenire all'identificazione degli autori del gesto delittuoso. " +
        "Le cose rinvenute venivano poste a sequestro penale e messe a disposizione dell'A.G. con atto a parte.";

    public const string SequestroAgPhrase =
        "Le cose rinvenute venivano poste a sequestro penale e messe a disposizione dell'A.G. con atto a parte.";

    /// <summary>
    /// Allinea la nota alla checkbox solo se vuota o formula standard esatta.
    /// Testo personalizzato (anche se contiene «sono emerse…») non viene mai cancellato.
    /// </summary>
    public static string ResolveNoteIspezione(bool emerseTracceUtili, string? current)
    {
        var expected = emerseTracceUtili ? NoteIspezionePositive : NoteIspezioneNegative;
        if (string.IsNullOrWhiteSpace(current) || IsExactStandardNoteIspezione(current))
            return expected;

        var note = current.Trim();
        if (emerseTracceUtili
            && !note.Contains("sequestro penale", StringComparison.OrdinalIgnoreCase)
            && !note.Contains("atto a parte", StringComparison.OrdinalIgnoreCase))
        {
            note = note.TrimEnd() + " " + SequestroAgPhrase;
        }

        return note;
    }

    public static bool LooksLikePositiveTracce(string? note)
    {
        if (string.IsNullOrWhiteSpace(note)) return false;
        var n = NormalizeApostrophes(note);
        return n.Contains("sono emerse tracce utili", StringComparison.OrdinalIgnoreCase)
               && !n.Contains("non sono emerse", StringComparison.OrdinalIgnoreCase);
    }

    public static bool LooksLikeNegativeTracce(string? note)
    {
        if (string.IsNullOrWhiteSpace(note)) return false;
        var n = NormalizeApostrophes(note);
        return n.Contains("non sono emerse tracce utili", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>True solo se coincide esattamente con una delle due formule ufficiali.</summary>
    public static bool IsExactStandardNoteIspezione(string? note)
    {
        if (string.IsNullOrWhiteSpace(note)) return false;
        var n = NormalizeApostrophes(note);
        return string.Equals(n, NormalizeApostrophes(NoteIspezioneNegative), StringComparison.OrdinalIgnoreCase)
               || string.Equals(n, NormalizeApostrophes(NoteIspezionePositive), StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeApostrophes(string value) =>
        value.Replace('\u2019', '\'').Replace('\u2018', '\'').Replace('`', '\'').Trim();

    // Verbale di sequestro (art. 354 c.p.p.)
    /// <summary>
    /// Nominativo della persona a carico della quale / di proprietà (non il centralinista CO).
    /// Se vuoto in generazione si usa PersonaNome, altrimenti «la persona in atti».
    /// </summary>
    public string PersonaSequestro { get; set; } = string.Empty;
    public string OggettoSequestro { get; set; } = string.Empty;
    public string DescrizioneOggettoSequestro { get; set; } = string.Empty;
    public string ElencoOggettiSequestro { get; set; } = "1) \n2) \n3) ";
    /// <summary>"Perquisizione" oppure "Sopralluogo / ispezione".</summary>
    public string ModalitaRitrovo { get; set; } = "Perquisizione";
    /// <summary>
    /// Per sopralluogo: es. "nell'abitazione di proprietà di", "nell'autovettura di proprietà di".
    /// Per perquisizione non usato (resta "operato a carico di").
    /// </summary>
    public string ContestoProprietaSequestro { get; set; } = "nell'abitazione di proprietà di";
    /// <summary>Dove occultato (perquisizione) o dove trovato (sopralluogo).</summary>
    public string LuogoRitrovo { get; set; } = string.Empty;
    public string LuogoFattoSequestro { get; set; } = string.Empty;
    public string OraSequestro { get; set; } = string.Empty;
    public string OraFattoSequestro { get; set; } = string.Empty;
    public string DataSequestro { get; set; } = string.Empty;
}
