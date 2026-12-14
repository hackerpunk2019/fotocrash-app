using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using FotoCrash.App.Helpers;
using FotoCrash.App.Models;

namespace FotoCrash.App.ViewModels;

public partial class VerbaleViewModel : ObservableObject
{
    private static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");
    private bool _syncing;

    public const string Ignoto = "ignoto";
    public const string PersonalizzaTu = "(PERSONALIZZA TU)";

    public static string[] OreOptions { get; } = BuildOreOptions();

    public static string[] DataSpecialOptions { get; } = ["", Ignoto];

    public static string[] TurnoOptions { get; } =
    [
        "",
        Ignoto,
        "08:00/14:00",
        "09:00/17:00",
        "14:00/20:00",
        "20:00/02:00",
        "00:00/08:00",
        "07:00/13:00",
        "13:00/19:00",
        PersonalizzaTu
    ];

    public static string[] ContestoProprietaSequestroOptions { get; } =
    [
        "nell'abitazione di proprietà di",
        "nell'autovettura di proprietà di",
        "nel giardino di proprietà di",
        "nel cortile di proprietà di",
        "nel terreno di proprietà di",
        "nel locale di proprietà di",
        "nel fondo di proprietà di",
        "nel garage / box di proprietà di",
        "nel magazzino di proprietà di",
        "nell'esercizio commerciale di proprietà di",
        "nell'area di pertinenza di proprietà di",
        PersonalizzaTu
    ];

    [ObservableProperty] private string _personaNome = string.Empty;
    [ObservableProperty] private string _personaNatoA = string.Empty;
    [ObservableProperty] private string _personaDataNascita = string.Empty;
    [ObservableProperty] private DateTime? _personaDataNascitaDate;
    [ObservableProperty] private string _personaResidenza = string.Empty;
    [ObservableProperty] private string _personaIndirizzoCivico = string.Empty;
    [ObservableProperty] private string _personaTel = string.Empty;
    [ObservableProperty] private string _personaStatoCivile = string.Empty;
    [ObservableProperty] private string _personaProfessione = string.Empty;
    [ObservableProperty] private string _documentoTipo = "carta d'identità elettronica";
    [ObservableProperty] private string _documentoNr = string.Empty;
    [ObservableProperty] private string _documentoRilascio = string.Empty;
    [ObservableProperty] private DateTime? _documentoRilascioDate;
    [ObservableProperty] private string _reato = string.Empty;
    [ObservableProperty] private string _dispositivo = "pennetta USB";
    [ObservableProperty] private string _dataVerbale = string.Empty;
    [ObservableProperty] private DateTime? _dataVerbaleDate;
    [ObservableProperty] private string _oraVerbale = string.Empty;
    [ObservableProperty] private string _luogoUfficio = string.Empty;
    [ObservableProperty] private string _verbalizzante = string.Empty;
    [ObservableProperty] private string _elencoFile = "1) \n2) \n3) \n4) \n5) ";
    [ObservableProperty] private string _tipoAtto = "Relazione di servizio";
    [ObservableProperty] private string _origineDenuncia = "Denuncia in Ufficio";
    [ObservableProperty] private string _centraleOperativa = string.Empty;
    [ObservableProperty] private string _interventoVia = string.Empty;
    [ObservableProperty] private string _interventoComune = string.Empty;
    [ObservableProperty] private string _oggettoDanno = string.Empty;
    [ObservableProperty] private string _veicoloMarca = string.Empty;
    [ObservableProperty] private string _veicoloModello = string.Empty;
    [ObservableProperty] private string _veicoloColore = string.Empty;
    [ObservableProperty] private string _veicoloTarga = string.Empty;
    [ObservableProperty] private string _descrizioneOggetto = string.Empty;
    [ObservableProperty] private string _oraIspezione = string.Empty;
    [ObservableProperty] private string _dataIspezione = string.Empty;
    [ObservableProperty] private DateTime? _dataIspezioneDate;
    [ObservableProperty] private string _anno = string.Empty;
    [ObservableProperty] private string _giorno = string.Empty;
    [ObservableProperty] private string _mese = string.Empty;
    [ObservableProperty] private string _luogoRelazione = string.Empty;
    [ObservableProperty] private string _oraRelazione = string.Empty;
    [ObservableProperty] private string _turno = string.Empty;
    [ObservableProperty] private string _oraInizioDanno = string.Empty;
    [ObservableProperty] private string _dataInizioDanno = string.Empty;
    [ObservableProperty] private DateTime? _dataInizioDannoDate;
    [ObservableProperty] private string _oraFineDanno = string.Empty;
    [ObservableProperty] private string _dataFineDanno = string.Empty;
    [ObservableProperty] private DateTime? _dataFineDannoDate;
    [ObservableProperty] private string _luogoOggetto = string.Empty;
    [ObservableProperty] private string _elencoDanni = VerbaleDati.DefaultElencoDanni;
    [ObservableProperty] private string _noteIspezione = VerbaleDati.NoteIspezioneNegative;
    [ObservableProperty] private bool _emerseTracceUtili;
    [ObservableProperty] private string _personaSequestro = string.Empty;
    [ObservableProperty] private string _oggettoSequestro = string.Empty;
    [ObservableProperty] private string _descrizioneOggettoSequestro = string.Empty;
    [ObservableProperty] private string _elencoOggettiSequestro = "1) \n2) \n3) ";
    [ObservableProperty] private string _modalitaRitrovo = "Perquisizione";
    [ObservableProperty] private string _contestoProprietaSequestro = "nell'abitazione di proprietà di";
    [ObservableProperty] private string _luogoRitrovo = string.Empty;
    [ObservableProperty] private string _luogoFattoSequestro = string.Empty;
    [ObservableProperty] private string _oraSequestro = string.Empty;
    [ObservableProperty] private string _oraFattoSequestro = string.Empty;
    [ObservableProperty] private string _dataSequestro = string.Empty;
    [ObservableProperty] private DateTime? _dataSequestroDate;
    [ObservableProperty] private string _validationMessage = string.Empty;

    public static string[] ModalitaRitrovoOptions { get; } =
    [
        "Perquisizione",
        "Sopralluogo / ispezione",
        PersonalizzaTu
    ];

    public static string[] OrigineDenunciaOptions { get; } =
    [
        "Denuncia in Ufficio",
        "Intervento Centrale Operativa",
        PersonalizzaTu
    ];

    public void Load(VerbaleDati? data)
    {
        data ??= new VerbaleDati();
        _syncing = true;
        try
        {
            PersonaNome = data.PersonaNome;
            PersonaNatoA = data.PersonaNatoA;
            PersonaDataNascita = data.PersonaDataNascita;
            PersonaDataNascitaDate = TryParseDate(data.PersonaDataNascita);
            PersonaResidenza = data.PersonaResidenza;
            PersonaIndirizzoCivico = data.PersonaIndirizzoCivico ?? string.Empty;
            PersonaTel = data.PersonaTel;
            PersonaStatoCivile = data.PersonaStatoCivile;
            PersonaProfessione = data.PersonaProfessione;
            DocumentoTipo = string.IsNullOrWhiteSpace(data.DocumentoTipo) ? "carta d'identità elettronica" : data.DocumentoTipo;
            DocumentoNr = data.DocumentoNr;
            DocumentoRilascio = data.DocumentoRilascio;
            DocumentoRilascioDate = TryParseDate(data.DocumentoRilascio);
            Reato = data.Reato;
            Dispositivo = string.IsNullOrWhiteSpace(data.Dispositivo) ? "pennetta USB" : data.Dispositivo;
            DataVerbale = data.DataVerbale;
            DataVerbaleDate = TryParseDate(data.DataVerbale);
            OraVerbale = NormalizeOra(data.OraVerbale);
            LuogoUfficio = data.LuogoUfficio;
            Verbalizzante = data.Verbalizzante;
            ElencoFile = string.IsNullOrWhiteSpace(data.ElencoFile)
                ? "1) \n2) \n3) \n4) \n5) "
                : data.ElencoFile;
            OrigineDenuncia = string.IsNullOrWhiteSpace(data.OrigineDenuncia)
                ? "Denuncia in Ufficio"
                : data.OrigineDenuncia;
            // Tipo atto sempre derivato dall'origine (non modificabile in UI).
            TipoAtto = TipoAttoFromOrigine(OrigineDenuncia);
            CentraleOperativa = data.CentraleOperativa;
            InterventoVia = data.InterventoVia ?? string.Empty;
            InterventoComune = data.InterventoComune ?? string.Empty;
            OggettoDanno = string.IsNullOrWhiteSpace(data.OggettoDanno)
                ? (HasLegacyVeicolo(data) ? "autovettura" : string.Empty)
                : data.OggettoDanno;
            VeicoloMarca = data.VeicoloMarca ?? string.Empty;
            VeicoloModello = data.VeicoloModello ?? string.Empty;
            VeicoloColore = data.VeicoloColore ?? string.Empty;
            VeicoloTarga = data.VeicoloTarga ?? string.Empty;
            // Dettagli aggiuntivi: non mischiare coi campi veicolo (restano separati).
            DescrizioneOggetto = data.DescrizioneOggetto ?? string.Empty;
            OraIspezione = NormalizeOra(data.OraIspezione);
            DataIspezione = data.DataIspezione;
            DataIspezioneDate = TryParseDate(data.DataIspezione);
            Anno = data.Anno;
            Giorno = data.Giorno;
            Mese = data.Mese;
            LuogoRelazione = data.LuogoRelazione;
            OraRelazione = NormalizeOra(data.OraRelazione);
            Turno = string.IsNullOrWhiteSpace(data.Turno) ? string.Empty : data.Turno.Trim();
            OraInizioDanno = NormalizeOra(data.OraInizioDanno);
            DataInizioDanno = data.DataInizioDanno;
            DataInizioDannoDate = TryParseDate(data.DataInizioDanno);
            OraFineDanno = NormalizeOra(data.OraFineDanno);
            DataFineDanno = data.DataFineDanno;
            DataFineDannoDate = TryParseDate(data.DataFineDanno);
            LuogoOggetto = string.IsNullOrWhiteSpace(data.LuogoOggetto) ? data.LuoghiParcheggio : data.LuogoOggetto;
            ElencoDanni = string.IsNullOrWhiteSpace(data.ElencoDanni)
                ? VerbaleDati.DefaultElencoDanni
                : data.ElencoDanni;
            EmerseTracceUtili = data.EmerseTracceUtili
                || VerbaleDati.LooksLikePositiveTracce(data.NoteIspezione);
            // Checkbox = fonte di verità: allinea la formula standard (evita «non sono emerse» con sequestro).
            NoteIspezione = VerbaleDati.ResolveNoteIspezione(EmerseTracceUtili, data.NoteIspezione);
            PersonaSequestro = data.PersonaSequestro ?? string.Empty;
            OggettoSequestro = data.OggettoSequestro;
            DescrizioneOggettoSequestro = data.DescrizioneOggettoSequestro;
            ElencoOggettiSequestro = string.IsNullOrWhiteSpace(data.ElencoOggettiSequestro)
                ? "1) \n2) \n3) "
                : data.ElencoOggettiSequestro;
            ModalitaRitrovo = string.IsNullOrWhiteSpace(data.ModalitaRitrovo)
                ? "Perquisizione"
                : data.ModalitaRitrovo;
            ContestoProprietaSequestro = string.IsNullOrWhiteSpace(data.ContestoProprietaSequestro)
                ? "nell'abitazione di proprietà di"
                : data.ContestoProprietaSequestro;
            LuogoRitrovo = data.LuogoRitrovo;
            LuogoFattoSequestro = data.LuogoFattoSequestro;
            OraSequestro = NormalizeOra(data.OraSequestro);
            OraFattoSequestro = NormalizeOra(data.OraFattoSequestro);
            DataSequestro = data.DataSequestro;
            DataSequestroDate = TryParseDate(data.DataSequestro);
        }
        finally
        {
            _syncing = false;
        }
    }

    public VerbaleDati ToData() => new()
    {
        PersonaNome = PersonaNome,
        PersonaNatoA = PersonaNatoA,
        PersonaDataNascita = PersonaDataNascita,
        PersonaResidenza = PersonaResidenza,
        PersonaIndirizzoCivico = PersonaIndirizzoCivico,
        PersonaTel = PersonaTel,
        PersonaStatoCivile = PersonaStatoCivile,
        PersonaProfessione = PersonaProfessione,
        DocumentoTipo = DocumentoTipo,
        DocumentoNr = DocumentoNr,
        DocumentoRilascio = DocumentoRilascio,
        Reato = Reato,
        Dispositivo = Dispositivo,
        DataVerbale = DataVerbale,
        OraVerbale = OraVerbale,
        LuogoUfficio = LuogoUfficio,
        Verbalizzante = Verbalizzante,
        ElencoFile = ElencoFile,
        TipoAtto = TipoAtto,
        OrigineDenuncia = OrigineDenuncia,
        CentraleOperativa = CentraleOperativa,
        InterventoVia = InterventoVia,
        InterventoComune = InterventoComune,
        OggettoDanno = OggettoDanno,
        VeicoloMarca = VeicoloMarca,
        VeicoloModello = VeicoloModello,
        VeicoloColore = VeicoloColore,
        VeicoloTarga = VeicoloTarga,
        DescrizioneOggetto = DescrizioneOggetto,
        OraIspezione = OraIspezione,
        DataIspezione = DataIspezione,
        Anno = Anno,
        Giorno = Giorno,
        Mese = Mese,
        LuogoRelazione = LuogoRelazione,
        OraRelazione = OraRelazione,
        Turno = Turno,
        OraInizioDanno = OraInizioDanno,
        DataInizioDanno = DataInizioDanno,
        OraFineDanno = OraFineDanno,
        DataFineDanno = DataFineDanno,
        LuogoOggetto = LuogoOggetto,
        ElencoDanni = ElencoDanni,
        NoteIspezione = VerbaleDati.ResolveNoteIspezione(EmerseTracceUtili, NoteIspezione),
        EmerseTracceUtili = EmerseTracceUtili,
        PersonaSequestro = PersonaSequestro,
        OggettoSequestro = OggettoSequestro,
        DescrizioneOggettoSequestro = DescrizioneOggettoSequestro,
        ElencoOggettiSequestro = ElencoOggettiSequestro,
        ModalitaRitrovo = ModalitaRitrovo,
        ContestoProprietaSequestro = ContestoProprietaSequestro,
        LuogoRitrovo = LuogoRitrovo,
        LuogoFattoSequestro = LuogoFattoSequestro,
        OraSequestro = OraSequestro,
        OraFattoSequestro = OraFattoSequestro,
        DataSequestro = DataSequestro
    };

    public void Reset() => Load(new VerbaleDati());

    public string DataSequestroMarker
    {
        get => MarkerFrom(DataSequestro);
        set => ApplyDateMarker(value, () => DataSequestro, v => DataSequestro = v, () => DataSequestroDate = null, nameof(DataSequestroMarker));
    }

    partial void OnOrigineDenunciaChanged(string value)
    {
        if (_syncing) return;
        TipoAtto = TipoAttoFromOrigine(value);
    }

    partial void OnEmerseTracceUtiliChanged(bool value)
    {
        if (_syncing) return;
        NoteIspezione = VerbaleDati.ResolveNoteIspezione(value, NoteIspezione);
    }

    partial void OnDataSequestroDateChanged(DateTime? value)
    {
        if (_syncing) return;
        if (value is not null)
        {
            DataSequestro = FormatDate(value, "dd/MM/yyyy");
            Anno = value.Value.Year.ToString();
            Giorno = value.Value.Day.ToString();
            Mese = value.Value.ToString("MMMM", It);
        }
        else if (!IsIgnoto(DataSequestro))
            DataSequestro = string.Empty;
        OnPropertyChanged(nameof(DataSequestroMarker));
    }

    public void AppendElencoOggettiSequestroItem(string item)
    {
        if (string.IsNullOrWhiteSpace(item))
            return;
        var lines = (ElencoOggettiSequestro ?? string.Empty)
            .Replace("\r\n", "\n")
            .Split('\n')
            .ToList();
        var placed = false;
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i].TrimEnd();
            var m = System.Text.RegularExpressions.Regex.Match(line, @"^(\d+)\)\s*(.*)$");
            if (m.Success && string.IsNullOrWhiteSpace(m.Groups[2].Value))
            {
                lines[i] = $"{m.Groups[1].Value}) {item.Trim()}";
                placed = true;
                break;
            }
        }
        if (!placed)
        {
            var next = 1;
            foreach (var line in lines)
            {
                var m = System.Text.RegularExpressions.Regex.Match(line.Trim(), @"^(\d+)\)");
                if (m.Success && int.TryParse(m.Groups[1].Value, out var n) && n >= next)
                    next = n + 1;
            }
            lines.Add($"{next}) {item.Trim()}");
        }
        ElencoOggettiSequestro = string.Join(Environment.NewLine, lines);
    }

    public string PersonaDataNascitaMarker
    {
        get => MarkerFrom(PersonaDataNascita);
        set => ApplyDateMarker(value, () => PersonaDataNascita, v => PersonaDataNascita = v, () => PersonaDataNascitaDate = null, nameof(PersonaDataNascitaMarker));
    }

    public string DocumentoRilascioMarker
    {
        get => MarkerFrom(DocumentoRilascio);
        set => ApplyDateMarker(value, () => DocumentoRilascio, v => DocumentoRilascio = v, () => DocumentoRilascioDate = null, nameof(DocumentoRilascioMarker));
    }

    public string DataVerbaleMarker
    {
        get => MarkerFrom(DataVerbale);
        set => ApplyDateMarker(value, () => DataVerbale, v => DataVerbale = v, () => DataVerbaleDate = null, nameof(DataVerbaleMarker));
    }

    public string DataIspezioneMarker
    {
        get => MarkerFrom(DataIspezione);
        set => ApplyDateMarker(value, () => DataIspezione, v => DataIspezione = v, () => DataIspezioneDate = null, nameof(DataIspezioneMarker));
    }

    public string DataInizioDannoMarker
    {
        get => MarkerFrom(DataInizioDanno);
        set => ApplyDateMarker(value, () => DataInizioDanno, v => DataInizioDanno = v, () => DataInizioDannoDate = null, nameof(DataInizioDannoMarker));
    }

    public string DataFineDannoMarker
    {
        get => MarkerFrom(DataFineDanno);
        set => ApplyDateMarker(value, () => DataFineDanno, v => DataFineDanno = v, () => DataFineDannoDate = null, nameof(DataFineDannoMarker));
    }

    partial void OnPersonaDataNascitaDateChanged(DateTime? value)
    {
        if (_syncing) return;
        if (value is not null)
            PersonaDataNascita = FormatDate(value, "dd/MM/yyyy");
        else if (!IsIgnoto(PersonaDataNascita))
            PersonaDataNascita = string.Empty;
        OnPropertyChanged(nameof(PersonaDataNascitaMarker));
    }

    partial void OnDocumentoRilascioDateChanged(DateTime? value)
    {
        if (_syncing) return;
        if (value is not null)
            DocumentoRilascio = FormatDate(value, "dd/MM/yyyy");
        else if (!IsIgnoto(DocumentoRilascio))
            DocumentoRilascio = string.Empty;
        OnPropertyChanged(nameof(DocumentoRilascioMarker));
    }

    partial void OnDataVerbaleDateChanged(DateTime? value)
    {
        if (_syncing) return;
        if (value is not null)
            DataVerbale = FormatDate(value, "dd MMMM yyyy");
        else if (!IsIgnoto(DataVerbale))
            DataVerbale = string.Empty;
        OnPropertyChanged(nameof(DataVerbaleMarker));
    }

    partial void OnDataIspezioneDateChanged(DateTime? value)
    {
        if (_syncing) return;
        if (value is not null)
        {
            DataIspezione = FormatDate(value, "dd.MM.yyyy");
            Anno = value.Value.Year.ToString();
            Giorno = value.Value.Day.ToString();
            Mese = value.Value.ToString("MMMM", It);
        }
        else if (!IsIgnoto(DataIspezione))
            DataIspezione = string.Empty;
        OnPropertyChanged(nameof(DataIspezioneMarker));
    }

    partial void OnDataInizioDannoDateChanged(DateTime? value)
    {
        if (_syncing) return;
        if (value is not null)
            DataInizioDanno = FormatDate(value, "dd/MM/yyyy");
        else if (!IsIgnoto(DataInizioDanno))
            DataInizioDanno = string.Empty;
        OnPropertyChanged(nameof(DataInizioDannoMarker));
        EnsureIntervalOrder();
    }

    partial void OnDataFineDannoDateChanged(DateTime? value)
    {
        if (_syncing) return;
        if (value is not null)
            DataFineDanno = FormatDate(value, "dd/MM/yyyy");
        else if (!IsIgnoto(DataFineDanno))
            DataFineDanno = string.Empty;
        OnPropertyChanged(nameof(DataFineDannoMarker));
        EnsureIntervalOrder();
    }

    partial void OnOraInizioDannoChanged(string value)
    {
        if (_syncing) return;
        EnsureIntervalOrder();
    }

    partial void OnOraFineDannoChanged(string value)
    {
        if (_syncing) return;
        EnsureIntervalOrder();
    }

    /// <summary>Se fine &lt; inizio, allinea la fine all'inizio e aggiorna ValidationMessage.</summary>
    public void EnsureIntervalOrder()
    {
        if (_syncing) return;
        var fixedInterval = TryAutoFixDamageInterval();
        RefreshValidationMessage(VerbaleTipo.ServizioDanneggiamento);
        if (fixedInterval && string.IsNullOrWhiteSpace(ValidationMessage))
            ValidationMessage = "Intervallo corretto: la fine del danno non può precedere l'inizio.";
    }

    /// <summary>Allinea fine→inizio se l'intervallo è invertito. Usare con cautela (side-effect su campi).</summary>
    public bool TryAutoFixDamageInterval()
    {
        if (!VerbaleTemporalValidator.IsStrictlyBefore(
                DataFineDanno, OraFineDanno,
                DataInizioDanno, OraInizioDanno))
            return false;

        var inizioDate = VerbaleTemporalValidator.TryParseDate(DataInizioDanno);
        if (inizioDate is null)
            return false;

        _syncing = true;
        try
        {
            DataFineDannoDate = inizioDate.Value.Date;
            DataFineDanno = FormatDate(inizioDate.Value.Date, "dd/MM/yyyy");
            if (!IsIgnoto(OraInizioDanno) && !string.IsNullOrWhiteSpace(OraInizioDanno)
                && VerbaleTemporalValidator.HasKnownTime(OraFineDanno))
                OraFineDanno = OraInizioDanno;
            OnPropertyChanged(nameof(DataFineDannoMarker));
        }
        finally
        {
            _syncing = false;
        }

        return true;
    }

    public IReadOnlyList<string> GetValidationErrors(VerbaleTipo tipo) =>
        VerbaleTemporalValidator.ValidateViewModel(this, tipo);

    public void RefreshValidationMessage(VerbaleTipo tipo)
    {
        var errors = GetValidationErrors(tipo);
        ValidationMessage = errors.Count == 0 ? string.Empty : string.Join(" ", errors);
    }

    /// <summary>Inserisce una voce nell'elenco numerato 1) 2) … (prima riga vuota o in coda).</summary>
    public void AppendElencoDanniItem(string item) =>
        ElencoDanni = AppendNumberedListItem(ElencoDanni, item);

    /// <summary>Inserisce un tipo file (jpg/mp4/pdf/…) nell'elenco acquisiti.</summary>
    public void AppendElencoFileItem(string item) =>
        ElencoFile = AppendNumberedListItem(ElencoFile, item);

    private static string AppendNumberedListItem(string? raw, string item)
    {
        if (string.IsNullOrWhiteSpace(item))
            return raw ?? string.Empty;
        var lines = (raw ?? string.Empty)
            .Replace("\r\n", "\n")
            .Split('\n')
            .ToList();
        var placed = false;
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i].TrimEnd();
            var m = System.Text.RegularExpressions.Regex.Match(line, @"^(\d+)\)\s*(.*)$");
            if (m.Success && string.IsNullOrWhiteSpace(m.Groups[2].Value))
            {
                lines[i] = $"{m.Groups[1].Value}) {item.Trim()}";
                placed = true;
                break;
            }
        }
        if (!placed)
        {
            var next = 1;
            foreach (var line in lines)
            {
                var m = System.Text.RegularExpressions.Regex.Match(line.Trim(), @"^(\d+)\)");
                if (m.Success && int.TryParse(m.Groups[1].Value, out var n) && n >= next)
                    next = n + 1;
            }
            lines.Add($"{next}) {item.Trim()}");
        }
        return string.Join(Environment.NewLine, lines);
    }

    private static string[] BuildOreOptions()
    {
        var list = new List<string> { string.Empty, Ignoto };
        for (var h = 0; h < 24; h++)
        {
            for (var m = 0; m < 60; m += 5)
                list.Add($"{h:00}:{m:00}");
        }
        return list.ToArray();
    }

    private void ApplyDateMarker(
        string? value,
        Func<string> getText,
        Action<string> setText,
        Action clearDate,
        string markerPropertyName)
    {
        if (_syncing) return;
        _syncing = true;
        try
        {
            if (IsIgnoto(value))
            {
                clearDate();
                setText(Ignoto);
            }
            else if (IsIgnoto(getText()))
            {
                clearDate();
                setText(string.Empty);
            }
        }
        finally
        {
            _syncing = false;
        }
        OnPropertyChanged(markerPropertyName);
    }

    private static string FormatDate(DateTime? value, string format) =>
        value is null ? string.Empty : value.Value.ToString(format, It);

    private static DateTime? TryParseDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || IsIgnoto(raw))
            return null;

        var formats = new[]
        {
            "dd/MM/yyyy", "d/M/yyyy", "dd.MM.yyyy", "d.M.yyyy",
            "dd-MM-yyyy", "yyyy-MM-dd", "dd MMMM yyyy", "d MMMM yyyy"
        };
        if (DateTime.TryParseExact(raw.Trim(), formats, It, DateTimeStyles.None, out var dt))
            return dt.Date;
        if (DateTime.TryParse(raw, It, DateTimeStyles.None, out dt))
            return dt.Date;
        return null;
    }

    private static string NormalizeOra(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;
        var t = raw.Trim();
        if (IsIgnoto(t))
            return Ignoto;
        t = t.Replace('.', ':');
        if (TimeSpan.TryParseExact(t, new[] { "h\\:mm", "hh\\:mm", "h\\:mm\\:ss", "hh\\:mm\\:ss" }, It, out var ts)
            || TimeSpan.TryParse(t, It, out ts))
        {
            // arrotonda ai 5 minuti più vicini per matchare la tendina
            var total = (int)Math.Round(ts.TotalMinutes / 5.0) * 5;
            if (total >= 24 * 60) total = 24 * 60 - 5;
            if (total < 0) total = 0;
            return $"{total / 60:00}:{total % 60:00}";
        }
        return t;
    }

    private static bool IsIgnoto(string? value) =>
        string.Equals(value?.Trim(), Ignoto, StringComparison.OrdinalIgnoreCase);

    private static string MarkerFrom(string? value) => IsIgnoto(value) ? Ignoto : string.Empty;

    private static string TipoAttoFromOrigine(string? origine)
    {
        if (!string.IsNullOrWhiteSpace(origine)
            && origine.Contains("Centrale Operativa", StringComparison.OrdinalIgnoreCase))
            return "Annotazione di P.G.";
        return "Relazione di servizio";
    }

    private static bool HasLegacyVeicolo(VerbaleDati data) =>
        !string.IsNullOrWhiteSpace(data.VeicoloMarca)
        || !string.IsNullOrWhiteSpace(data.VeicoloModello)
        || !string.IsNullOrWhiteSpace(data.VeicoloTarga);
}
