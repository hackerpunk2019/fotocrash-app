using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FotoCrash.App.Helpers;
using FotoCrash.App.Models;
using FotoCrash.App.Services;
using Microsoft.Win32;

namespace FotoCrash.App.ViewModels;

public partial class EditorViewModel : ObservableObject
{
    private readonly ProjectLibrary _library;
    private readonly SettingsStore _settingsStore;
    private readonly DocxGenerator _docxGenerator;
    private readonly SatelliteMapService _satelliteMap = new();
    private string? _tempExtractFolder;
    private bool _suppressDirty;
    private bool _satelliteBusy;
    private bool _syncingContenuto;

    public event Action? RequestGoHome;
    public event Action? RequestOpenSettings;
    public event Action? RequestUnlockLicense;

    [ObservableProperty] private string _projectName = "Nuovo progetto";
    [ObservableProperty] private string? _projectPath;
    [ObservableProperty] private bool _isDirty;
    [ObservableProperty] private DocumentKind _kind = DocumentKind.Descrittivo;
    [ObservableProperty] private string _oggetto = string.Empty;
    [ObservableProperty] private string _descrizione = string.Empty;
    [ObservableProperty] private DateTime? _sinistroDataEvento;
    [ObservableProperty] private string _sinistroOre = string.Empty;
    [ObservableProperty] private string _sinistroVia = string.Empty;
    [ObservableProperty] private string _sinistroRifTipo = "nr.";
    [ObservableProperty] private string _sinistroRifValore = string.Empty;
    [ObservableProperty] private string _sinistroComune = string.Empty;
    [ObservableProperty] private string _sinistroDispositivo = "tablet Samsung Galaxy (odino)";
    [ObservableProperty] private string _sinistroPattuglia = string.Empty;
    [ObservableProperty] private string _luogo = string.Empty;
    [ObservableProperty] private DateTime _data = DateTime.Today;
    [ObservableProperty] private string _nrFascicolo = string.Empty;
    [ObservableProperty] private string _legenda = string.Empty;
    [ObservableProperty] private string _operante1 = string.Empty;
    [ObservableProperty] private string _operante2 = string.Empty;
    [ObservableProperty] private bool _usaComandante = true;
    [ObservableProperty] private bool _inserisciVerbale;
    [ObservableProperty] private VerbaleTipo _verbaleTipo = VerbaleTipo.Nessuno;
    [ObservableProperty] private int _fotoPerPagina = 1;
    [ObservableProperty] private PhotoItemViewModel? _selectedPhoto;
    [ObservableProperty] private string _statusMessage = "Pronto";
    [ObservableProperty] private string? _lastGeneratedDocxPath;

    public bool HasLastGeneratedDocx =>
        !string.IsNullOrWhiteSpace(LastGeneratedDocxPath) && File.Exists(LastGeneratedDocxPath);

    public ObservableCollection<PhotoItemViewModel> Photos { get; } = new();
    public VerbaleViewModel Verbale { get; } = new();
    public MisurazioniViewModel Misurazioni { get; } = new();
    public int[] FotoPerPaginaOptions { get; } = [1, 2, 3, 4];
    public VerbaleTipoOption[] VerbaleTipoOptions { get; } =
    [
        new(VerbaleTipo.Nessuno, "Nessun verbale"),
        new(VerbaleTipo.DispositivoConsegnato, "Acquisizione da dispositivo consegnato"),
        new(VerbaleTipo.ServizioDanneggiamento, "Relazione / annotazione di servizio")
    ];

    public const string PersonalizzaTu = VerbaleViewModel.PersonalizzaTu;

    /// <summary>Opzioni OGGETTO frontespizio (fascicolo sinistri / Descrittivo).</summary>
    public string[] OggettoSinistroOptions { get; } =
    [
        "Rapporto Sinistro stradale con feriti",
        "Rapporto Sinistro stradale senza feriti",
        "Rapporto Sinistro stradale con prognosi riservata"
    ];

    /// <summary>Testo guida «Descrizione contenuto» con blank da compilare (legacy / preview vuota).</summary>
    public const string DescrizioneContenutoPlaceholderDescrittivo =
        "avvenuto in data ______ ore ____ in via ______ nr./km ______ del comune di ______, è stata utilizzata fotocamera del tablet Samsung Galaxy (odino) in uso alla pattuglia";

    public string[] SinistroRifTipoOptions { get; } = ["nr.", "km"];

    public string[] SinistroDispositivoOptions { get; } = WithPersonalizza(
        "tablet Samsung Galaxy (odino)",
        "smartphone Samsung Galaxy",
        "fotocamera digitale",
        "bodycam",
        "dashcam",
        "tablet",
        "smartphone");

    public string[] SinistroPattugliaOptions { get; } = WithPersonalizza(
        "Radiomobile",
        "Appiedata",
        "Normale",
        "Sciolta",
        "CC Sammichele di Bari",
        "CC Acquaviva delle Fonti",
        "CC Gioia del Colle",
        "CC Casamassima",
        "CC Turi");

    public string[] TipoAttoOptions { get; } =
    [
        "Relazione di servizio",
        "Annotazione di P.G."
    ];

    public string[] OreOptions => VerbaleViewModel.OreOptions;
    public string[] TurnoOptions => VerbaleViewModel.TurnoOptions;
    public string[] DataSpecialOptions => VerbaleViewModel.DataSpecialOptions;
    public string[] ModalitaRitrovoOptions => VerbaleViewModel.ModalitaRitrovoOptions;
    public string[] ContestoProprietaSequestroOptions => VerbaleViewModel.ContestoProprietaSequestroOptions;
    public string[] OrigineDenunciaOptions => VerbaleViewModel.OrigineDenunciaOptions;

    public string[] ReatoOptions { get; } = WithPersonalizza(
        "truffa",
        "furto",
        "danneggiamento",
        "ricettazione",
        "estorsione",
        "diffamazione",
        "atti persecutori",
        "accesso abusivo a sistema informatico",
        "detenzione/diffusione di materiale pedopornografico",
        "violazione di domicilio",
        "minaccia",
        "lesioni personali",
        "altro reato");

    public string[] DispositivoOptions { get; } = WithPersonalizza(
        "pennetta USB",
        "hard disk esterno",
        "SSD esterno",
        "scheda SD",
        "scheda microSD",
        "smartphone",
        "tablet",
        "computer portatile",
        "computer fisso",
        "CD/DVD",
        "scheda di memoria",
        "navigatore satellitare",
        "altro supporto");

    public bool ShowCentraleOperativa =>
        IsVerbaleDanneggiamento
        && Verbale.OrigineDenuncia.Contains("Centrale Operativa", StringComparison.OrdinalIgnoreCase);

    /// <summary>True se la persona si è presentata in caserma (dettagli anagrafici compilabili).</summary>
    public bool IsDenunciaInUfficio =>
        !IsVerbaleDanneggiamento || !ShowCentraleOperativa;

    /// <summary>Dettagli persona (nascita, residenza, …) editabili solo con denuncia in Ufficio.</summary>
    public bool IsPersonaDettagliEnabled => !IsVerbaleDanneggiamento || IsDenunciaInUfficio;

    public string[] ComuniZonaSuggerimenti { get; } = WithPersonalizza(
        "Sammichele di Bari (BA)",
        "Turi (BA)",
        "Casamassima (BA)",
        "Acquaviva delle Fonti (BA)",
        "Gioia del Colle (BA)",
        "Adelfia (BA)",
        "Capurso (BA)",
        "Triggiano (BA)",
        "Noicattaro (BA)",
        "Rutigliano (BA)",
        "Conversano (BA)",
        "Putignano (BA)",
        "Bari (BA)",
        "Modugno (BA)",
        "Bitonto (BA)",
        "Mola di Bari (BA)",
        "Polignano a Mare (BA)",
        "Monopoli (BA)",
        "Noci (BA)",
        "Alberobello (BA)");

    public string[] CentraleOperativaOptions { get; } = WithPersonalizza(
        "Bari",
        "Marcianise",
        "Caserta",
        "Foggia",
        "Taranto",
        "Lecce",
        "Brindisi",
        "Barletta",
        "Andria",
        "Trani",
        "Sammichele di Bari");

    public string[] VieSuggerimenti { get; } = WithPersonalizza(
        "Via Roma",
        "Via Garibaldi",
        "Via Mazzini",
        "Via Cavour",
        "Via Dante Alighieri",
        "Via Giuseppe Verdi",
        "Via XX Settembre",
        "Corso Vittorio Emanuele",
        "Piazza della Repubblica",
        "Piazza Umberto I",
        "Viale della Libertà",
        "Strada Provinciale",
        "Contrada",
        "Località");

    public string[] StatoCivileOptions { get; } = WithPersonalizza(
        "celibe",
        "nubile",
        "coniugato/a",
        "vedovo/a",
        "divorziato/a",
        "separato/a",
        "unito civilmente");

    public string[] ProfessioneOptions { get; } = WithPersonalizza(
        "impiegato/a",
        "operaio/a",
        "commerciante",
        "artigiano/a",
        "agricoltore/agricoltrice",
        "libero professionista",
        "studente/studentessa",
        "pensionato/a",
        "disoccupato/a",
        "casalinga",
        "militare",
        "dipendente pubblico",
        "autista",
        "medico",
        "infermiere/a",
        "insegnante");

    public string[] VeicoloMarcaOptions { get; } = WithPersonalizza(
        "FIAT",
        "Alfa Romeo",
        "Lancia",
        "Volkswagen",
        "Audi",
        "BMW",
        "Mercedes-Benz",
        "Ford",
        "Opel",
        "Peugeot",
        "Renault",
        "Citroën",
        "Toyota",
        "Nissan",
        "Hyundai",
        "Kia",
        "Jeep",
        "Dacia",
        "Seat",
        "Skoda",
        "Suzuki",
        "Honda",
        "Yamaha",
        "Piaggio",
        "Aprilia");

    public string[] VeicoloColoreOptions { get; } = WithPersonalizza(
        "bianco",
        "nero",
        "grigio",
        "argento",
        "blu",
        "azzurro",
        "rosso",
        "verde",
        "giallo",
        "arancione",
        "marrone",
        "beige",
        "bordeaux",
        "viola");

    public string[] VeicoloModelloOptions { get; } = WithPersonalizza(
        "Panda",
        "500",
        "Punto",
        "Tipo",
        "Giulia",
        "Stelvio",
        "Golf",
        "Polo",
        "Clio",
        "208",
        "Yaris",
        "Tucson",
        "Sportage",
        "Renegade",
        "Duster",
        "Scooter",
        "Motociclo");

    public string[] LuogoUfficioOptions { get; } = WithPersonalizza(
        "Comando Stazione Carabinieri di Sammichele di Bari",
        "Comando Stazione Carabinieri di Turi",
        "Comando Stazione Carabinieri di Casamassima",
        "Comando Stazione Carabinieri di Acquaviva delle Fonti",
        "Comando Stazione Carabinieri di Gioia del Colle",
        "Comando Compagnia Carabinieri");

    public string[] NoteIspezioneOptions { get; } = WithPersonalizza(
        VerbaleDati.NoteIspezioneNegative,
        VerbaleDati.NoteIspezionePositive);

    public string[] DescrizioneOggettoSequestroSuggerimenti { get; } = WithPersonalizza(
        "con impugnatura nera",
        "lama di cm 8 circa",
        "in metallo",
        "in legno",
        "di colore nero",
        "di colore grigio",
        "di piccole dimensioni",
        "di medie dimensioni",
        "rinvenuto a terra",
        "parzialmente occultato");

    public string[] DocumentoTipoOptions { get; } = WithPersonalizza(
        "carta d'identità elettronica",
        "carta d'identità",
        "patente di guida",
        "passaporto",
        "permesso di soggiorno",
        "tessera sanitaria",
        "altro documento");

    public string[] VerbalizzanteOptions
    {
        get
        {
            var list = new List<string>();
            if (!string.IsNullOrWhiteSpace(Operante1) && Operante1.Trim() != PersonalizzaTu)
                list.Add(Operante1.Trim());
            if (!string.IsNullOrWhiteSpace(Operante2)
                && Operante2.Trim() != PersonalizzaTu
                && !list.Contains(Operante2.Trim(), StringComparer.OrdinalIgnoreCase))
                list.Add(Operante2.Trim());
            return WithPersonalizza(list.ToArray());
        }
    }

    public string[] PersonaSequestroSuggerimenti { get; } = WithPersonalizza(
        "proprietario ignoto",
        "ignoto",
        "proprietario dell'immobile",
        "proprietario del veicolo",
        "proprietario del fondo",
        "conduttore / affittuario",
        "occupante",
        "possessore",
        "legale rappresentante");

    public string[] OggettoSequestroSuggerimenti { get; } = WithPersonalizza(
        "coltello",
        "coltello a serramanico",
        "lama",
        "pietra",
        "sasso",
        "pezzo di ferro",
        "barra di ferro",
        "tubolare metallico",
        "mazza",
        "bastone",
        "spranga",
        "bottiglia",
        "pezzo di vetro",
        "forbici",
        "cacciavite",
        "martello",
        "ascia",
        "catena",
        "accendino",
        "spray urticante",
        "attrezzo da scasso");

    public string[] LuogoRitrovoPerquisizioneSuggerimenti { get; } = WithPersonalizza(
        "in una borsa",
        "in uno zaino",
        "in una tasca",
        "sotto i vestiti",
        "in un'automobile",
        "nel vano portaoggetti",
        "nel bagagliaio",
        "in un cassetto",
        "dietro un mobile",
        "sotto il materasso",
        "in un armadio",
        "in un ripostiglio");

    public string[] LuogoRitrovoSopralluogoSuggerimenti { get; } = WithPersonalizza(
        "a terra",
        "in bagno",
        "in giardino",
        "nel cortile",
        "sulla via pubblica",
        "sul marciapiede",
        "in cantina",
        "sul balcone",
        "in cucina",
        "nella stanza da letto",
        "nel soggiorno",
        "dietro il cancello",
        "nel garage / box",
        "in un'area verde",
        "nel cassonetto");

    public string[] LuogoRitrovoSuggerimenti =>
        IsSopralluogoSequestro
            ? LuogoRitrovoSopralluogoSuggerimenti
            : LuogoRitrovoPerquisizioneSuggerimenti;

    public string LuogoRitrovoLabel =>
        IsSopralluogoSequestro
            ? "Dove è stato trovato"
            : "Dove era occultato";

    public bool IsSopralluogoSequestro =>
        Verbale.ModalitaRitrovo.StartsWith("Sopralluogo", StringComparison.OrdinalIgnoreCase);

    public bool ShowSequestro => IsVerbaleDanneggiamento && Verbale.EmerseTracceUtili;

    public bool ShowCampiVeicolo =>
        IsVerbaleDanneggiamento && IsOggettoVeicolo(Verbale.OggettoDanno);

    private static bool IsOggettoVeicolo(string? oggetto)
    {
        if (string.IsNullOrWhiteSpace(oggetto) || oggetto.Trim() == PersonalizzaTu)
            return false;
        var o = oggetto.Trim().ToLowerInvariant();
        return o is "autovettura" or "motociclo" or "ciclomotore" or "bicicletta"
                   or "furgone" or "autocarro" or "rimorchio" or "veicolo agricolo"
            || o.Contains("auto", StringComparison.Ordinal)
            || o.Contains("moto", StringComparison.Ordinal)
            || o.Contains("veicolo", StringComparison.Ordinal)
            || o.Contains("ciclomotore", StringComparison.Ordinal)
            || o.Contains("furgone", StringComparison.Ordinal)
            || o.Contains("camion", StringComparison.Ordinal)
            || o.Contains("rimorchio", StringComparison.Ordinal);
    }
    public bool ShowContestoProprieta => ShowSequestro && IsSopralluogoSequestro;

    public string IntestazionePersonaSequestroPreview =>
        IsSopralluogoSequestro
            ? $"…rinvenuto {SanitizePreview(Verbale.ContestoProprietaSequestro)}:"
            : "…operato a carico di:";

    public string[] OggettoDannoSuggerimenti { get; } = WithPersonalizza(
        "autovettura",
        "motociclo",
        "ciclomotore",
        "bicicletta",
        "furgone",
        "autocarro",
        "rimorchio",
        "muretto",
        "muro",
        "parete",
        "facciata",
        "porta",
        "portone",
        "portoncino",
        "cancello",
        "cancelletto",
        "finestra",
        "persiana / scuro",
        "vetrina",
        "vetro",
        "recinzione",
        "rete metallica",
        "inferriata",
        "serranda",
        "tapparella",
        "cassonetto",
        "cassetta delle lettere",
        "citofono",
        "videocitofono",
        "lampione",
        "palo della luce",
        "insegna",
        "cartello stradale",
        "semaforo",
        "panchina",
        "cestino / bidone",
        "fontana",
        "gradino / scalinata",
        "marciapiede",
        "asfalto / pavimentazione",
        "tettoia",
        "pensilina",
        "garage / box",
        "capanno",
        "serra",
        "impianto irrigazione",
        "contatore (luce/gas/acqua)",
        "quadro elettrico",
        "aria condizionata / unità esterna",
        "antenna",
        "pannello fotovoltaico",
        "veicolo agricolo",
        "macchinario",
        "arredo urbano");

    public string[] ElencoDanniSuggerimenti { get; } = WithPersonalizza(
        "taglio / lacerazione",
        "piegatura",
        "bruciatura / combustione",
        "introflessione",
        "estropulsione",
        "ammaccatura",
        "graffi e lievi ammaccature",
        "graffio / abrasione",
        "scheggiatura",
        "crepa / fessurazione",
        "rottura",
        "rottura vetro",
        "sfondamento",
        "scasso / forzatura",
        "divelto / sfilato",
        "imbrattamento",
        "distacco / smuratura",
        "deformazione",
        "foro / perforazione",
        "corrosione / ossidazione");

    public string[] FileNumeroOptions { get; } = WithPersonalizza(
        Enumerable.Range(1, 50).Select(n => n.ToString()).ToArray());

    public string[] FileTipoOptions { get; } = WithPersonalizza(
        "foto", "video", "audio", "testo", "documento");

    private static readonly Dictionary<string, string[]> FormatiPerTipo = new(StringComparer.OrdinalIgnoreCase)
    {
        ["foto"] =
        [
            "jpg", "jpeg", "png", "webp", "gif", "heic",
            "foto WhatsApp (.jpg)"
        ],
        ["video"] =
        [
            "mp4", "3gp",
            "video WhatsApp (.mp4)"
        ],
        ["audio"] =
        [
            "opus", "ogg", "aac", "m4a", "mp3",
            "messaggio vocale WhatsApp (.opus)"
        ],
        ["testo"] =
        [
            "txt",
            "chat WhatsApp (.txt)",
            "vcf (contatto WhatsApp)"
        ],
        ["documento"] =
        [
            "pdf", "doc", "docx", "xls", "xlsx", "ppt", "pptx", "zip",
            "documento WhatsApp (.pdf)"
        ]
    };

    public string[] FileFormatoOptions
    {
        get
        {
            var baseList = FormatiPerTipo.TryGetValue(FileTipo ?? "foto", out var list)
                ? list
                : FormatiPerTipo["foto"];
            return WithPersonalizza(baseList);
        }
    }

    /// <summary>Dicitura standard: nr N file di tipo T formato F</summary>
    public string FileVoceAnteprima
    {
        get
        {
            var nr = string.IsNullOrWhiteSpace(FileNumero) ? "___" : FileNumero.Trim();
            var tipo = string.IsNullOrWhiteSpace(FileTipo) ? "_____" : FileTipo.Trim();
            var formato = string.IsNullOrWhiteSpace(FileFormato) ? "___" : FileFormato.Trim();
            return $"nr {nr} file di tipo {tipo} formato {formato}";
        }
    }

    private static string[] WithPersonalizza(params string[] items) =>
        items.Concat([PersonalizzaTu]).ToArray();

    private static string SanitizePreview(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Trim() == PersonalizzaTu
            ? PersonalizzaTu
            : value.Trim();

    [ObservableProperty] private string? _dannoDaAggiungere;
    [ObservableProperty] private string? _oggettoSequestroDaAggiungere;
    [ObservableProperty] private string _fileNumero = "1";
    [ObservableProperty] private string _fileTipo = "foto";
    [ObservableProperty] private string _fileFormato = "jpg";

    partial void OnFileNumeroChanged(string value) =>
        OnPropertyChanged(nameof(FileVoceAnteprima));

    partial void OnFileTipoChanged(string value)
    {
        OnPropertyChanged(nameof(FileFormatoOptions));
        var opts = FileFormatoOptions;
        if (opts.Length > 0
            && !opts.Contains(FileFormato, StringComparer.OrdinalIgnoreCase))
            FileFormato = opts[0];
        OnPropertyChanged(nameof(FileVoceAnteprima));
    }

    partial void OnFileFormatoChanged(string value) =>
        OnPropertyChanged(nameof(FileVoceAnteprima));

    public bool IsDescrittivo => Kind == DocumentKind.Descrittivo;
    public bool IsIdentificativo => Kind == DocumentKind.Identificativo;

    public string KindLabel => Kind == DocumentKind.Identificativo
        ? "Fascicolo fotografico reati vari + verbale acquisizione/annotazione servizio + verbale di sequestro"
        : "Fascicolo fotografico sinistri (descrittivo)";
    public bool HasVerbale => VerbaleTipo != VerbaleTipo.Nessuno;
    public bool IsVerbaleDispositivo => VerbaleTipo == VerbaleTipo.DispositivoConsegnato;
    public bool IsVerbaleDanneggiamento => VerbaleTipo == VerbaleTipo.ServizioDanneggiamento;
    public string WindowTitle =>
        $"{(IsDirty ? "* " : "")}{ProjectName} — PhotoCrash";

    public EditorViewModel(ProjectLibrary library, SettingsStore settingsStore, DocxGenerator docxGenerator)
    {
        _library = library;
        _settingsStore = settingsStore;
        _docxGenerator = docxGenerator;
        Photos.CollectionChanged += PhotosOnCollectionChanged;
        Misurazioni.Changed += MarkDirty;
        Verbale.PropertyChanged += (_, e) =>
        {
            MarkDirty();
            if (e.PropertyName is nameof(VerbaleViewModel.ModalitaRitrovo)
                or nameof(VerbaleViewModel.EmerseTracceUtili)
                or nameof(VerbaleViewModel.ContestoProprietaSequestro)
                or nameof(VerbaleViewModel.OrigineDenuncia)
                or nameof(VerbaleViewModel.OggettoDanno))
            {
                OnPropertyChanged(nameof(LuogoRitrovoSuggerimenti));
                OnPropertyChanged(nameof(LuogoRitrovoLabel));
                OnPropertyChanged(nameof(IsSopralluogoSequestro));
                OnPropertyChanged(nameof(ShowSequestro));
                OnPropertyChanged(nameof(ShowContestoProprieta));
                OnPropertyChanged(nameof(ShowCentraleOperativa));
                OnPropertyChanged(nameof(IsDenunciaInUfficio));
                OnPropertyChanged(nameof(IsPersonaDettagliEnabled));
                OnPropertyChanged(nameof(ShowCampiVeicolo));
                OnPropertyChanged(nameof(IntestazionePersonaSequestroPreview));
            }

            // Validazione live (date/orari) in barra stato.
            if (!_suppressDirty
                && e.PropertyName is not nameof(VerbaleViewModel.ValidationMessage))
                Verbale.RefreshValidationMessage(VerbaleTipo);
        };
    }

    public void NewProject(DocumentKind kind = DocumentKind.Descrittivo)
    {
        CleanupTemp();
        var settings = _settingsStore.Load();
        _suppressDirty = true;
        ProjectPath = null;
        ProjectName = "Nuovo progetto";
        Kind = kind;
        if (kind == DocumentKind.Descrittivo)
        {
            Oggetto = OggettoSinistroOptions[0];
            ClearSinistroContenutoFields();
            SinistroDataEvento = DateTime.Today;
            SinistroDispositivo = "tablet Samsung Galaxy (odino)";
            SyncDescrizioneContenutoFromFields();
        }
        else
        {
            Oggetto = string.Empty;
            Descrizione = string.Empty;
            ClearSinistroContenutoFields();
        }
        Luogo = string.Empty;
        Data = DateTime.Today;
        NrFascicolo = string.Empty;
        Legenda = string.Empty;
        Operante1 = settings.Operante1;
        Operante2 = settings.Operante2;
        UsaComandante = true;
        InserisciVerbale = false;
        VerbaleTipo = VerbaleTipo.Nessuno;
        Verbale.Reset();
        Misurazioni.Reset();
        FotoPerPagina = 1;
        Photos.Clear();
        SelectedPhoto = null;
        _suppressDirty = false;
        IsDirty = false;
        StatusMessage = "Nuovo progetto (non ancora salvato in Projects)";
        OnPropertyChanged(nameof(WindowTitle));
        OnPropertyChanged(nameof(IsDescrittivo));
        OnPropertyChanged(nameof(IsIdentificativo));
        NotifyVerbaleFlags();
    }

    public void OpenProject(string path)
    {
        try
        {
            CleanupTemp();
            var (data, map, temp) = _library.Open(path);
            _tempExtractFolder = temp;

            _suppressDirty = true;
            ProjectPath = path;
            ProjectName = data.Name;
            Kind = data.Kind;
            Oggetto = data.Oggetto;
            Descrizione = data.Descrizione;
            LoadSinistroContenutoFields(data);
            Luogo = data.Luogo;
            Data = data.Data == default ? DateTime.Today : data.Data;
            NrFascicolo = data.NrFascicolo;
            Legenda = data.Legenda;
            Operante1 = data.Operante1;
            Operante2 = data.Operante2;
            UsaComandante = data.UsaComandante;
            InserisciVerbale = data.InserisciVerbale;
            VerbaleTipo = data.VerbaleTipo != VerbaleTipo.Nessuno
                ? data.VerbaleTipo
                : (data.InserisciVerbale ? VerbaleTipo.DispositivoConsegnato : VerbaleTipo.Nessuno);
            Verbale.Load(data.Verbale);
            Misurazioni.Load(data.Misurazioni);
            FotoPerPagina = data.FotoPerPagina is 1 or 2 or 3 or 4 ? data.FotoPerPagina : 1;
            Photos.Clear();
            foreach (var p in data.Photos.OrderBy(x => x.SortIndex))
            {
                if (!map.TryGetValue(p.Id, out var filePath) || !File.Exists(filePath))
                    continue;
                var photoVm = new PhotoItemViewModel(
                    p.Id,
                    filePath,
                    p.Descrizione,
                    p.RotationDegrees,
                    p.SortIndex,
                    p.Tipo,
                    Kind,
                    isSatelliteMap: p.IsSatelliteMap
                                    || string.Equals(p.Tipo, PhotoTipoOpzioni.PanoramicaSatellitare, StringComparison.OrdinalIgnoreCase),
                    mapLayer: p.MapLayer,
                    mapLat: p.MapLat,
                    mapLon: p.MapLon);
                if (photoVm.IsSatelliteMap)
                    photoVm.SatelliteLayerReloadRequested += OnPhotoMapLayerChanged;
                Photos.Add(photoVm);
            }

            SelectedPhoto = Photos.FirstOrDefault();
            _suppressDirty = false;
            IsDirty = false;
            StatusMessage = $"Aperto: {Path.GetFileName(path)}";
            OnPropertyChanged(nameof(WindowTitle));
            OnPropertyChanged(nameof(IsDescrittivo));
            OnPropertyChanged(nameof(IsIdentificativo));
            NotifyVerbaleFlags();
        }
        catch (Exception ex)
        {
            _suppressDirty = false;
            StatusMessage = "Errore apertura progetto";
            MessageBox.Show(
                $"Impossibile aprire il progetto:\n{ex.Message}",
                "PhotoCrash",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    [RelayCommand]
    private void GoHome()
    {
        if (!ConfirmDiscardIfDirty())
            return;
        RequestGoHome?.Invoke();
    }

    [RelayCommand]
    private void OpenSettings() => RequestOpenSettings?.Invoke();

    [RelayCommand]
    private void AddPhotos()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Aggiungi foto",
            Filter = "Immagini|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff;*.webp|Tutti i file|*.*",
            Multiselect = true
        };
        if (dlg.ShowDialog() != true)
            return;

        AppPaths.EnsureDirectories();
        var added = 0;
        var orderedFiles = dlg.FileNames
            .OrderBy(ExifHelper.GetCaptureOrFileTime)
            .ThenBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
        foreach (var file in orderedFiles)
        {
            try
            {
                var normalized = Path.Combine(
                    AppPaths.ImportsDirectory,
                    $"{Guid.NewGuid():N}.jpg");
                ImageHelper.WriteNormalizedJpeg(file, normalized);
                Photos.Add(PhotoItemViewModel.FromFile(normalized, Photos.Count, Kind));
                added++;
            }
            catch (Exception ex)
            {
                ErrorLog.Write($"AddPhotos:{Path.GetFileName(file)}", ex);
                StatusMessage = $"Errore su {Path.GetFileName(file)}: {ex.Message}";
            }
        }

        Reindex();
        SelectedPhoto ??= Photos.LastOrDefault();
        MarkDirty();
        StatusMessage = added == 0
            ? "Nessuna foto importata"
            : $"Aggiunte {added} foto (ordine EXIF · {ImageHelper.StandardWidth}×{ImageHelper.StandardHeight})";
    }

    /// <summary>
    /// Aggiunge una foto «Panoramica satellitare» da via/nr|km e comune
    /// solo da Dettagli contenuto (non dal luogo di protocollazione).
    /// </summary>
    [RelayCommand]
    private async Task AddSatellitePanoramaAsync()
    {
        if (_satelliteBusy)
            return;

        if (!SinistroAddressParser.TryBuildQueryFromFields(
                SinistroVia, SinistroRifTipo, SinistroRifValore, SinistroComune,
                out var query, out var label)
            && !SinistroAddressParser.TryBuildQueryFromDettagli(Descrizione, out query, out label))
        {
            MessageBox.Show(
                "Compila nei Dettagli contenuto: Via, nr./km e Comune (select dedicate).\n" +
                "Il luogo di protocollazione non viene usato per la mappa.",
                "PhotoCrash",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        _satelliteBusy = true;
        StatusMessage = $"Mappa Google: cerco «{query}»…";
        try
        {
            var geo = await _satelliteMap.GeocodeAsync(query).ConfigureAwait(true);
            var layer = GoogleMapLayer.Satellite;
            StatusMessage = $"Mappa Google ({GoogleMapLayer.LabelFor(layer)}): scarico…";

            AppPaths.EnsureDirectories();
            var dest = Path.Combine(AppPaths.ImportsDirectory, $"{Guid.NewGuid():N}.jpg");
            await _satelliteMap.DownloadSatelliteJpegAsync(geo.Lat, geo.Lon, dest, layer)
                .ConfigureAwait(true);

            var item = new PhotoItemViewModel(
                Guid.NewGuid().ToString("N"),
                dest,
                descrizione: string.IsNullOrWhiteSpace(label) ? geo.DisplayName : label,
                sortIndex: Photos.Count,
                tipo: PhotoTipoOpzioni.PanoramicaSatellitare,
                kind: Kind,
                isSatelliteMap: true,
                mapLayer: layer,
                mapLat: geo.Lat,
                mapLon: geo.Lon);
            item.SatelliteLayerReloadRequested += OnPhotoMapLayerChanged;
            Photos.Add(item);
            Reindex();
            SelectedPhoto = item;
            MarkDirty();
            StatusMessage = "Aggiunta panoramica satellitare (livelli Google Maps)";
        }
        catch (Exception ex)
        {
            StatusMessage = "Errore mappa Google";
            MessageBox.Show(
                $"Impossibile caricare la mappa:\n{ex.Message}",
                "PhotoCrash",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            _satelliteBusy = false;
        }
    }

    private async void OnPhotoMapLayerChanged(PhotoItemViewModel photo)
    {
        if (!photo.IsSatelliteMap || photo.MapLat is null || photo.MapLon is null || _satelliteBusy)
            return;

        _satelliteBusy = true;
        var layer = GoogleMapLayer.Normalize(photo.MapLayer);
        StatusMessage = $"Aggiorno mappa: {GoogleMapLayer.LabelFor(layer)}…";
        try
        {
            AppPaths.EnsureDirectories();
            var dest = Path.Combine(AppPaths.ImportsDirectory, $"{Guid.NewGuid():N}.jpg");
            await _satelliteMap.DownloadSatelliteJpegAsync(
                    photo.MapLat.Value, photo.MapLon.Value, dest, layer)
                .ConfigureAwait(true);
            photo.ReplaceImageFile(dest);
            MarkDirty();
            StatusMessage = $"Mappa aggiornata: {GoogleMapLayer.LabelFor(layer)}";
        }
        catch (Exception ex)
        {
            StatusMessage = "Errore aggiornamento livello mappa";
            MessageBox.Show(
                $"Impossibile aggiornare il livello Google Maps:\n{ex.Message}",
                "PhotoCrash",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            _satelliteBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void RemovePhoto()
    {
        if (SelectedPhoto is null)
            return;
        var idx = Photos.IndexOf(SelectedPhoto);
        Photos.Remove(SelectedPhoto);
        Reindex();
        SelectedPhoto = Photos.Count == 0 ? null : Photos[Math.Min(idx, Photos.Count - 1)];
        MarkDirty();
        RemovePhotoCommand.NotifyCanExecuteChanged();
        RotatePhotoCommand.NotifyCanExecuteChanged();
        NotifyPhotoMoveCommands();
    }

    [RelayCommand]
    private void RemoveAllPhotos()
    {
        if (Photos.Count == 0)
            return;
        if (MessageBox.Show("Rimuovere tutte le foto?", "PhotoCrash", MessageBoxButton.YesNo, MessageBoxImage.Question) !=
            MessageBoxResult.Yes)
            return;
        Photos.Clear();
        SelectedPhoto = null;
        MarkDirty();
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void RotatePhoto()
    {
        SelectedPhoto?.RotateClockwise();
        MarkDirty();
    }

    [RelayCommand(CanExecute = nameof(CanMovePhotoUp))]
    private void MovePhotoUp()
    {
        if (SelectedPhoto is null)
            return;
        var idx = Photos.IndexOf(SelectedPhoto);
        if (idx <= 0)
            return;
        Photos.Move(idx, idx - 1);
        Reindex();
        MarkDirty();
        NotifyPhotoMoveCommands();
        StatusMessage = "Foto spostata su";
    }

    [RelayCommand(CanExecute = nameof(CanMovePhotoDown))]
    private void MovePhotoDown()
    {
        if (SelectedPhoto is null)
            return;
        var idx = Photos.IndexOf(SelectedPhoto);
        if (idx < 0 || idx >= Photos.Count - 1)
            return;
        Photos.Move(idx, idx + 1);
        Reindex();
        MarkDirty();
        NotifyPhotoMoveCommands();
        StatusMessage = "Foto spostata giù";
    }

    private bool CanMovePhotoUp() =>
        SelectedPhoto is not null && Photos.IndexOf(SelectedPhoto) > 0;

    private bool CanMovePhotoDown()
    {
        if (SelectedPhoto is null)
            return false;
        var idx = Photos.IndexOf(SelectedPhoto);
        return idx >= 0 && idx < Photos.Count - 1;
    }

    private void NotifyPhotoMoveCommands()
    {
        MovePhotoUpCommand.NotifyCanExecuteChanged();
        MovePhotoDownCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void ShufflePhotos()
    {
        if (Photos.Count < 2)
            return;
        var rnd = new Random();
        var shuffled = Photos.OrderBy(_ => rnd.Next()).ToList();
        Photos.Clear();
        foreach (var p in shuffled)
            Photos.Add(p);
        Reindex();
        MarkDirty();
        NotifyPhotoMoveCommands();
        StatusMessage = "Foto riordinate casualmente";
    }

    [RelayCommand]
    private void Save()
    {
        if (string.IsNullOrWhiteSpace(ProjectName) || ProjectName == "Nuovo progetto")
        {
            SaveAs();
            return;
        }

        Persist(ProjectName);
    }

    [RelayCommand]
    private void SaveAs()
    {
        var suggested = string.IsNullOrWhiteSpace(ProjectName) || ProjectName == "Nuovo progetto"
            ? (string.IsNullOrWhiteSpace(Oggetto) ? "progetto" : Oggetto)
            : ProjectName;

        var name = PromptName("Salva progetto in PhotoCrash\\Projects", suggested);
        if (string.IsNullOrWhiteSpace(name))
            return;

        var safe = ProjectLibrary.Sanitize(name);
        if (_library.Exists(safe) &&
            !string.Equals(ProjectPath, _library.GetProjectPath(safe), StringComparison.OrdinalIgnoreCase))
        {
            if (MessageBox.Show(
                    $"Esiste già \"{safe}\". Sovrascrivere?",
                    "PhotoCrash",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
        }

        ProjectName = safe;
        Persist(safe);
    }

    [RelayCommand]
    private void GenerateDocuments()
    {
        if (Photos.Count == 0)
        {
            var canSoloTesto = Kind == DocumentKind.Identificativo && VerbaleTipo != VerbaleTipo.Nessuno;
            var msg = canSoloTesto
                ? "Nessuna foto nel progetto.\nGenerare comunque frontespizio, legenda e verbale?"
                : "Nessuna foto nel progetto.\nGenerare solo il frontespizio?";
            if (MessageBox.Show(msg, "PhotoCrash", MessageBoxButton.YesNo, MessageBoxImage.Question)
                != MessageBoxResult.Yes)
                return;
        }

        try
        {
            var intervalFixed = Verbale.TryAutoFixDamageInterval();
            Verbale.RefreshValidationMessage(VerbaleTipo);

            var dataPreview = ToData();
            var required = VerbaleRequiredFields.Validate(dataPreview);
            if (required.Count > 0)
            {
                var msg = string.Join(Environment.NewLine, required.Select(e => "• " + e));
                StatusMessage = required[0];
                MessageBox.Show(
                    "Completa i campi obbligatori prima di generare:\n\n" + msg,
                    "PhotoCrash",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var validation = Verbale.GetValidationErrors(VerbaleTipo);
            if (validation.Count > 0)
            {
                var msg = string.Join(Environment.NewLine, validation.Select(e => "• " + e));
                StatusMessage = validation[0];
                MessageBox.Show(
                    "Correggi i dati temporali prima di generare:\n\n" + msg,
                    "PhotoCrash",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            if (intervalFixed
                && MessageBox.Show(
                    "L'intervallo del danno era invertito ed è stato riallineato (fine = inizio).\n\nContinuare con la generazione?",
                    "PhotoCrash",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information) != MessageBoxResult.Yes)
                return;

            AppPaths.EnsureDirectories();
            var settings = _settingsStore.Load();
            _settingsStore.EnsureLogoAvailable(settings);
            var data = ToData();
            var photoTuples = Photos.Select(p => (p.ToData(), p.FullPath)).ToList();
            var projectOut = Path.Combine(AppPaths.OutputDirectory, ProjectLibrary.Sanitize(ProjectName));
            Directory.CreateDirectory(projectOut);
            var path = _docxGenerator.Generate(data, settings, photoTuples, projectOut);
            LastGeneratedDocxPath = path;
            OnPropertyChanged(nameof(HasLastGeneratedDocx));
            OpenLastDocumentCommand.NotifyCanExecuteChanged();
            ExportPdfCommand.NotifyCanExecuteChanged();
            StatusMessage = $"Generato: {path}";

            var choice = MessageBox.Show(
                $"Documento generato:\n{path}\n\nSì = apri il Word\nNo = apri cartella Output\nAnnulla = chiudi",
                "PhotoCrash",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Information);
            if (choice == MessageBoxResult.Yes)
                OpenPath(path);
            else if (choice == MessageBoxResult.No)
                OpenOutputFolder(projectOut);
        }
        catch (Exception ex)
        {
            ErrorLog.Write("GenerateDocuments", ex);
            StatusMessage = "Errore generazione";
            MessageBox.Show($"Errore generazione:\n{ex.Message}", "PhotoCrash", MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    [RelayCommand(CanExecute = nameof(HasLastGeneratedDocx))]
    private void OpenLastDocument()
    {
        if (!HasLastGeneratedDocx)
            return;
        OpenPath(LastGeneratedDocxPath!);
    }

    [RelayCommand(CanExecute = nameof(HasLastGeneratedDocx))]
    private void ExportPdf()
    {
        if (!HasLastGeneratedDocx)
            return;

        StatusMessage = "Esporto PDF (Word)…";
        if (WordPdfExporter.TryExport(LastGeneratedDocxPath!, out var pdf, out var err))
        {
            StatusMessage = $"PDF: {pdf}";
            var open = MessageBox.Show(
                $"PDF creato:\n{pdf}\n\nAprire il file?",
                "PhotoCrash",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);
            if (open == MessageBoxResult.Yes)
                OpenPath(pdf);
        }
        else
        {
            StatusMessage = "Export PDF non riuscito";
            MessageBox.Show(
                "Impossibile esportare in PDF automaticamente.\n" +
                "Apri il DOCX e usa «Salva con nome → PDF» in Word.\n\n" +
                (err ?? string.Empty),
                "PhotoCrash",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private static void OpenPath(string path)
    {
        try
        {
            if (!File.Exists(path) && !Directory.Exists(path))
                return;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ErrorLog.Write("OpenPath:" + path, ex);
            MessageBox.Show(
                $"Impossibile aprire:\n{path}\n\n{ex.Message}",
                "PhotoCrash",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private static void OpenOutputFolder(string folder)
    {
        try
        {
            if (!Directory.Exists(folder))
                return;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = folder,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Impossibile aprire la cartella:\n{ex.Message}", "PhotoCrash",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public bool ConfirmDiscardIfDirty()
    {
        if (!IsDirty)
            return true;

        var result = MessageBox.Show(
            "Ci sono modifiche non salvate. Vuoi salvarle?",
            "PhotoCrash",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Warning);

        if (result == MessageBoxResult.Cancel)
            return false;
        if (result == MessageBoxResult.Yes)
        {
            Save();
            return !IsDirty;
        }

        return true;
    }

    private void Persist(string projectName)
    {
        try
        {
            var data = ToData();
            data.Name = projectName;
            var map = Photos.ToDictionary(p => p.Id, p => p.FullPath);
            _library.Save(projectName, data, map);
            var path = _library.GetProjectPath(projectName);
            ProjectPath = path;
            ProjectName = projectName;
            IsDirty = false;
            StatusMessage = $"Salvato in Projects\\{Path.GetFileName(path)}";
            OnPropertyChanged(nameof(WindowTitle));
            OpenProject(path);
            StatusMessage = $"Salvato in Projects\\{Path.GetFileName(path)}";
        }
        catch (Exception ex)
        {
            ErrorLog.Write("Persist", ex);
            MessageBox.Show($"Errore salvataggio:\n{ex.Message}", "PhotoCrash", MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private FotoCrashProjectData ToData()
    {
        Reindex();
        return new FotoCrashProjectData
        {
            Name = ProjectName,
            Kind = Kind,
            Oggetto = Oggetto,
            Descrizione = Descrizione,
            SinistroDataEvento = SinistroDataEvento,
            SinistroOre = SinistroOre,
            SinistroVia = SinistroVia,
            SinistroRifTipo = SinistroRifTipo,
            SinistroRifValore = SinistroRifValore,
            SinistroComune = SinistroComune,
            SinistroDispositivo = SinistroDispositivo,
            SinistroPattuglia = SinistroPattuglia,
            Luogo = Luogo,
            Data = Data,
            NrFascicolo = NrFascicolo,
            Legenda = Legenda,
            Operante1 = Operante1,
            Operante2 = Operante2,
            UsaComandante = UsaComandante,
            InserisciVerbale = VerbaleTipo != VerbaleTipo.Nessuno,
            VerbaleTipo = VerbaleTipo,
            Verbale = Verbale.ToData(),
            FotoPerPagina = FotoPerPagina is 1 or 2 or 3 or 4 ? FotoPerPagina : 1,
            Misurazioni = Misurazioni.ToData(),
            Photos = Photos.Select(p => p.ToData()).ToList()
        };
    }

    private void Reindex()
    {
        for (var i = 0; i < Photos.Count; i++)
            Photos[i].SortIndex = i;
    }

    private bool HasSelection() => SelectedPhoto is not null;

    private void MarkDirty()
    {
        if (_suppressDirty)
            return;
        IsDirty = true;
        OnPropertyChanged(nameof(WindowTitle));
    }

    private void PhotosOnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
        {
            foreach (PhotoItemViewModel item in e.NewItems)
                item.PropertyChanged += PhotoPropertyChanged;
        }

        if (e.OldItems is not null)
        {
            foreach (PhotoItemViewModel item in e.OldItems)
                item.PropertyChanged -= PhotoPropertyChanged;
        }

        MarkDirty();
        RemovePhotoCommand.NotifyCanExecuteChanged();
        RotatePhotoCommand.NotifyCanExecuteChanged();
        NotifyPhotoMoveCommands();
    }

    private void PhotoPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PhotoItemViewModel.Descrizione)
            or nameof(PhotoItemViewModel.Tipo)
            or nameof(PhotoItemViewModel.RotationDegrees))
            MarkDirty();
    }

    partial void OnKindChanged(DocumentKind value)
    {
        // Tipo fissato in Home: niente cambio in editor. Senza licenza blocca Identificativo.
        if (value == DocumentKind.Identificativo
            && !LicenseService.Current.IsDanneggiamentiUnlocked)
        {
            var prev = _suppressDirty;
            _suppressDirty = true;
            Kind = DocumentKind.Descrittivo;
            _suppressDirty = prev;
            OnPropertyChanged(nameof(IsDescrittivo));
            OnPropertyChanged(nameof(IsIdentificativo));
            OnPropertyChanged(nameof(KindLabel));
            return;
        }

        OnPropertyChanged(nameof(IsDescrittivo));
        OnPropertyChanged(nameof(IsIdentificativo));
        OnPropertyChanged(nameof(KindLabel));
        foreach (var photo in Photos)
            photo.ApplyKindOptions(value);
        if (!_suppressDirty)
            MarkDirty();
    }

    /// <summary>Riordino galleria (drag &amp; drop o Su/Giù).</summary>
    public void ReorderPhoto(int fromIndex, int toIndex)
    {
        if (fromIndex < 0 || fromIndex >= Photos.Count)
            return;
        if (toIndex < 0 || toIndex >= Photos.Count)
            return;
        if (fromIndex == toIndex)
            return;

        Photos.Move(fromIndex, toIndex);
        Reindex();
        MarkDirty();
        NotifyPhotoMoveCommands();
        StatusMessage = "Foto riordinate";
    }

    partial void OnProjectNameChanged(string value) => MarkDirty();
    partial void OnOggettoChanged(string value) => MarkDirty();
    partial void OnDescrizioneChanged(string value) => MarkDirty();
    partial void OnSinistroDataEventoChanged(DateTime? value)
    {
        SyncDescrizioneContenutoFromFields();
        MarkDirty();
    }

    partial void OnSinistroOreChanged(string value)
    {
        SyncDescrizioneContenutoFromFields();
        MarkDirty();
    }

    partial void OnSinistroViaChanged(string value)
    {
        SyncDescrizioneContenutoFromFields();
        MarkDirty();
    }

    partial void OnSinistroRifTipoChanged(string value)
    {
        SyncDescrizioneContenutoFromFields();
        MarkDirty();
    }

    partial void OnSinistroRifValoreChanged(string value)
    {
        SyncDescrizioneContenutoFromFields();
        MarkDirty();
    }

    partial void OnSinistroComuneChanged(string value)
    {
        SyncDescrizioneContenutoFromFields();
        MarkDirty();
    }

    partial void OnSinistroDispositivoChanged(string value)
    {
        SyncDescrizioneContenutoFromFields();
        MarkDirty();
    }

    partial void OnSinistroPattugliaChanged(string value)
    {
        SyncDescrizioneContenutoFromFields();
        MarkDirty();
    }

    partial void OnLuogoChanged(string value) => MarkDirty();
    partial void OnDataChanged(DateTime value) => MarkDirty();
    partial void OnNrFascicoloChanged(string value) => MarkDirty();
    partial void OnLegendaChanged(string value) => MarkDirty();
    partial void OnOperante1Changed(string value)
    {
        OnPropertyChanged(nameof(VerbalizzanteOptions));
        MarkDirty();
    }

    partial void OnOperante2Changed(string value)
    {
        OnPropertyChanged(nameof(VerbalizzanteOptions));
        MarkDirty();
    }
    partial void OnUsaComandanteChanged(bool value) => MarkDirty();
    partial void OnInserisciVerbaleChanged(bool value) => MarkDirty();
    partial void OnVerbaleTipoChanged(VerbaleTipo value)
    {
        InserisciVerbale = value != VerbaleTipo.Nessuno;
        NotifyVerbaleFlags();
        Verbale.RefreshValidationMessage(value);
        MarkDirty();
    }

    [RelayCommand]
    private void AggiungiDanno()
    {
        if (string.IsNullOrWhiteSpace(DannoDaAggiungere) || DannoDaAggiungere.Trim() == PersonalizzaTu)
            return;
        Verbale.AppendElencoDanniItem(DannoDaAggiungere);
        DannoDaAggiungere = string.Empty;
    }

    [RelayCommand]
    private void AggiungiFile()
    {
        if (string.IsNullOrWhiteSpace(FileNumero)
            || string.IsNullOrWhiteSpace(FileTipo)
            || string.IsNullOrWhiteSpace(FileFormato)
            || FileTipo.Trim() == PersonalizzaTu
            || FileFormato.Trim() == PersonalizzaTu)
            return;
        Verbale.AppendElencoFileItem(FileVoceAnteprima);
    }

    [RelayCommand]
    private void AggiungiOggettoSequestro()
    {
        var item = !string.IsNullOrWhiteSpace(OggettoSequestroDaAggiungere)
            ? OggettoSequestroDaAggiungere
            : Verbale.OggettoSequestro;
        if (string.IsNullOrWhiteSpace(item) || item.Trim() == PersonalizzaTu)
            return;
        var desc = Verbale.DescrizioneOggettoSequestro?.Trim();
        if (!string.IsNullOrWhiteSpace(desc) && desc != PersonalizzaTu)
            item = $"{item.Trim()} ({desc})";
        Verbale.AppendElencoOggettiSequestroItem(item!);
        if (string.IsNullOrWhiteSpace(Verbale.OggettoSequestro)
            || Verbale.OggettoSequestro.Trim() == PersonalizzaTu)
            Verbale.OggettoSequestro = OggettoSequestroDaAggiungere?.Trim() ?? string.Empty;
        OggettoSequestroDaAggiungere = string.Empty;
    }

    partial void OnFotoPerPaginaChanged(int value) => MarkDirty();

    private void NotifyVerbaleFlags()
    {
        OnPropertyChanged(nameof(HasVerbale));
        OnPropertyChanged(nameof(IsVerbaleDispositivo));
        OnPropertyChanged(nameof(IsVerbaleDanneggiamento));
        OnPropertyChanged(nameof(ShowSequestro));
        OnPropertyChanged(nameof(ShowContestoProprieta));
        OnPropertyChanged(nameof(ShowCentraleOperativa));
        OnPropertyChanged(nameof(IsDenunciaInUfficio));
        OnPropertyChanged(nameof(IsPersonaDettagliEnabled));
        OnPropertyChanged(nameof(ShowCampiVeicolo));
        OnPropertyChanged(nameof(IntestazionePersonaSequestroPreview));
    }

    public sealed record VerbaleTipoOption(VerbaleTipo Value, string Label)
    {
        public override string ToString() => Label;
    }

    partial void OnSelectedPhotoChanged(PhotoItemViewModel? value)
    {
        RemovePhotoCommand.NotifyCanExecuteChanged();
        RotatePhotoCommand.NotifyCanExecuteChanged();
        NotifyPhotoMoveCommands();
    }

    private static string? PromptName(string title, string current)
    {
        var win = new Window
        {
            Title = title,
            Width = 460,
            Height = 170,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Owner = Application.Current?.MainWindow
        };

        var label = new System.Windows.Controls.TextBlock
        {
            Text = "Nome progetto (salvato in cartella Projects)",
            Margin = new Thickness(16, 12, 16, 0)
        };
        var box = new System.Windows.Controls.TextBox
        {
            Text = current,
            Margin = new Thickness(16, 8, 16, 8)
        };
        var ok = new System.Windows.Controls.Button { Content = "Salva", Width = 90, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        var cancel = new System.Windows.Controls.Button { Content = "Annulla", Width = 90, IsCancel = true };
        string? result = null;
        ok.Click += (_, _) => { result = box.Text?.Trim(); win.DialogResult = true; win.Close(); };
        cancel.Click += (_, _) => { win.DialogResult = false; win.Close(); };
        var buttons = new System.Windows.Controls.StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(16, 8, 16, 16)
        };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        var panel = new System.Windows.Controls.DockPanel();
        System.Windows.Controls.DockPanel.SetDock(buttons, System.Windows.Controls.Dock.Bottom);
        System.Windows.Controls.DockPanel.SetDock(label, System.Windows.Controls.Dock.Top);
        panel.Children.Add(buttons);
        panel.Children.Add(label);
        panel.Children.Add(box);
        win.Content = panel;
        box.SelectAll();
        box.Focus();
        return win.ShowDialog() == true ? result : null;
    }

    private void ClearSinistroContenutoFields()
    {
        _syncingContenuto = true;
        try
        {
            SinistroDataEvento = null;
            SinistroOre = string.Empty;
            SinistroVia = string.Empty;
            SinistroRifTipo = "nr.";
            SinistroRifValore = string.Empty;
            SinistroComune = string.Empty;
            SinistroDispositivo = "tablet Samsung Galaxy (odino)";
            SinistroPattuglia = string.Empty;
        }
        finally
        {
            _syncingContenuto = false;
        }
    }

    private void LoadSinistroContenutoFields(FotoCrashProjectData data)
    {
        _syncingContenuto = true;
        try
        {
            var hasStructured =
                data.SinistroDataEvento is not null
                || !string.IsNullOrWhiteSpace(data.SinistroOre)
                || !string.IsNullOrWhiteSpace(data.SinistroVia)
                || !string.IsNullOrWhiteSpace(data.SinistroComune)
                || !string.IsNullOrWhiteSpace(data.SinistroRifValore)
                || !string.IsNullOrWhiteSpace(data.SinistroDispositivo)
                || !string.IsNullOrWhiteSpace(data.SinistroPattuglia);

            if (hasStructured)
            {
                SinistroDataEvento = data.SinistroDataEvento;
                SinistroOre = data.SinistroOre ?? string.Empty;
                SinistroVia = data.SinistroVia ?? string.Empty;
                var rif = string.IsNullOrWhiteSpace(data.SinistroRifTipo) ? "nr." : data.SinistroRifTipo.Trim();
                SinistroRifTipo = rif.StartsWith("km", StringComparison.OrdinalIgnoreCase) ? "km" : "nr.";
                SinistroRifValore = data.SinistroRifValore ?? string.Empty;
                SinistroComune = data.SinistroComune ?? string.Empty;
                SinistroDispositivo = string.IsNullOrWhiteSpace(data.SinistroDispositivo)
                    ? "tablet Samsung Galaxy (odino)"
                    : data.SinistroDispositivo;
                SinistroPattuglia = data.SinistroPattuglia ?? string.Empty;
            }
            else if (data.Kind == DocumentKind.Descrittivo && !string.IsNullOrWhiteSpace(data.Descrizione))
            {
                SinistroAddressParser.TryParseIntoFields(
                    data.Descrizione,
                    out var d, out var ore, out var via, out var rifTipo, out var rifVal, out var comune);
                SinistroDataEvento = d;
                SinistroOre = ore;
                SinistroVia = via;
                SinistroRifTipo = rifTipo;
                SinistroRifValore = rifVal;
                SinistroComune = comune;
                SinistroDispositivo = "tablet Samsung Galaxy (odino)";
                SinistroPattuglia = string.Empty;
            }
            else
            {
                SinistroDataEvento = null;
                SinistroOre = string.Empty;
                SinistroVia = string.Empty;
                SinistroRifTipo = "nr.";
                SinistroRifValore = string.Empty;
                SinistroComune = string.Empty;
                SinistroDispositivo = "tablet Samsung Galaxy (odino)";
                SinistroPattuglia = string.Empty;
            }
        }
        finally
        {
            _syncingContenuto = false;
        }

        if (data.Kind == DocumentKind.Descrittivo)
            SyncDescrizioneContenutoFromFields();
    }

    /// <summary>Compone il testo Word «Descrizione contenuto» dai campi select.</summary>
    private void SyncDescrizioneContenutoFromFields()
    {
        if (_syncingContenuto || Kind != DocumentKind.Descrittivo)
            return;

        static string BlankOr(string? value, string blank) =>
            string.IsNullOrWhiteSpace(value)
            || value.Contains(PersonalizzaTu, StringComparison.OrdinalIgnoreCase)
                ? blank
                : value.Trim();

        var dataTxt = SinistroDataEvento is { } dt
            ? dt.ToString("dd.MM.yyyy")
            : "______";
        var oreRaw = BlankOr(SinistroOre, "____");
        var oreTxt = oreRaw == "____" ? oreRaw : oreRaw.Replace(':', '.');
        var viaTxt = BlankOr(SinistroVia, "______");
        var rifTipo = string.IsNullOrWhiteSpace(SinistroRifTipo) ? "nr." : SinistroRifTipo.Trim();
        if (rifTipo.Contains("nr./km", StringComparison.OrdinalIgnoreCase))
            rifTipo = "nr.";
        var rifVal = BlankOr(SinistroRifValore, "______");
        var comuneTxt = BlankOr(SinistroComune, "______");
        var dispositivo = BlankOr(SinistroDispositivo, "tablet Samsung Galaxy (odino)");
        var pattuglia = BlankOr(SinistroPattuglia, string.Empty);
        var pattugliaTail = string.IsNullOrEmpty(pattuglia) ? string.Empty : " " + pattuglia;

        Descrizione =
            $"avvenuto in data {dataTxt} ore {oreTxt} circa in via {viaTxt} {rifTipo} {rifVal} del comune di {comuneTxt}, " +
            $"è stata utilizzata fotocamera del {dispositivo} in uso alla pattuglia{pattugliaTail}";
    }
    private void CleanupTemp()
    {
        if (_tempExtractFolder is null)
            return;
        try
        {
            if (Directory.Exists(_tempExtractFolder))
                Directory.Delete(_tempExtractFolder, true);
        }
        catch
        {
            /* ignore */
        }

        _tempExtractFolder = null;
    }
}
