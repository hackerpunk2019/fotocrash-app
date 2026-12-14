using System.IO;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using FotoCrash.App.Helpers;
using FotoCrash.App.Models;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace FotoCrash.App.Services;

public sealed class DocxGenerator
{
    private readonly string _templatesDir;

    public DocxGenerator(string? templatesDir = null)
    {
        _templatesDir = templatesDir
            ?? Path.Combine(AppContext.BaseDirectory, "Assets", "Templates");
    }

    public string Generate(
        FotoCrashProjectData project,
        AppSettings settings,
        IReadOnlyList<(PhotoItemData Data, string Path)> photos,
        string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        var safeName = SanitizeFileName(string.IsNullOrWhiteSpace(project.Name) ? "Fascicolo" : project.Name);
        var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var outPath = Path.Combine(outputDirectory, $"{safeName}_{stamp}.docx");

        var pages = BuildPages(project, photos);
        if (pages.Count == 0)
            throw new InvalidOperationException("Nessuna pagina da generare.");

        ComposeDocuments(pages, project, settings, outPath);
        return outPath;
    }

    private void ComposeDocuments(
        List<PageSpec> pages,
        FotoCrashProjectData project,
        AppSettings settings,
        string outPath)
    {
        var temps = new List<string>();
        try
        {
            foreach (var page in pages)
            {
                var temp = Path.Combine(Path.GetTempPath(), $"fc_{Guid.NewGuid():N}.docx");
                var templatePath = ResolveTemplateFile(page.TemplateFile);
                File.Copy(templatePath, temp, overwrite: true);
                using (var doc = WordprocessingDocument.Open(temp, true))
                {
                    ApplySettingsAndProject(doc, project, settings, page);
                    doc.MainDocumentPart!.Document.Save();
                }

                temps.Add(temp);
            }

            File.Copy(temps[0], outPath, overwrite: true);
            if (temps.Count == 1)
                return;

            using var master = WordprocessingDocument.Open(outPath, true);
            var masterPart = master.MainDocumentPart!;
            var masterBody = masterPart.Document.Body!;
            var altChunkId = 1;

            for (var i = 1; i < temps.Count; i++)
            {
                // Un solo salto pagina, DENTRO il chunk (niente break/section orfani nel master → niente pp. 3/5/7 bianche).
                PrepareTempDocumentForAltChunk(temps[i], prependPageBreak: true);

                var chunkId = $"AltChunkId{altChunkId++}";
                var chunkPart = masterPart.AddAlternativeFormatImportPart(
                    AlternativeFormatImportPartType.WordprocessingML, chunkId);
                using (var fs = File.OpenRead(temps[i]))
                    chunkPart.FeedData(fs);

                // Sempre prima del sectPr finale.
                InsertBeforeFinalSectPr(masterBody, new AltChunk { Id = chunkId });
            }

            // Header unico del master = logo + caserma + n. pagina (si ripete su tutte le pagine).
            EnsureFascicoloSectionsHaveHeader(masterPart, settings, verbaleEmptyHeaderIds: new HashSet<string>(StringComparer.Ordinal));
            masterPart.Document.Save();
        }
        finally
        {
            foreach (var t in temps)
            {
                try
                {
                    if (File.Exists(t)) File.Delete(t);
                }
                catch
                {
                    /* ignore */
                }
            }
        }
    }

    private List<PageSpec> BuildPages(
        FotoCrashProjectData project,
        IReadOnlyList<(PhotoItemData Data, string Path)> photos)
    {
        var pages = new List<PageSpec>();
        var ordered = photos.OrderBy(p => p.Data.SortIndex).ToList();
        var perPage = project.FotoPerPagina is 1 or 2 or 3 or 4 ? project.FotoPerPagina : 1;

        if (project.Kind == DocumentKind.Descrittivo)
        {
            pages.Add(new PageSpec
            {
                TemplateFile = "FFD_Frontespizio.docx",
                SlotPhotos = Array.Empty<(PhotoItemData, string)>(),
                IncludeOperanti = true
            });

            AppendFotoPages(pages, ordered, perPage, singlePageTemplate: "FFD_Fascicolo1IMGPag.docx");

            if (project.Misurazioni?.Includi == true)
            {
                pages.Add(new PageSpec
                {
                    TemplateFile = "FFD_Frontespizio.docx",
                    SlotPhotos = Array.Empty<(PhotoItemData, string)>(),
                    IsMisurazioni = true
                });
            }
        }
        else
        {
            pages.Add(new PageSpec
            {
                TemplateFile = "FFI_Frontespizio.docx",
                SlotPhotos = Array.Empty<(PhotoItemData, string)>(),
                IncludeOperanti = true
            });

            // Stesso layout 1/2/3/4 del fascicolo sinistri (template multi-foto FFD riutilizzati).
            AppendFotoPages(pages, ordered, perPage, singlePageTemplate: "FFI_Fascicolo1IMGPag.docx");

            pages.Add(new PageSpec
            {
                TemplateFile = "FFI_Legenda.docx",
                SlotPhotos = Array.Empty<(PhotoItemData, string)>(),
                LegendaOverride = BuildLegenda(project, ordered)
            });

            var verbaleTipo = ResolveVerbaleTipo(project);
            if (verbaleTipo != VerbaleTipo.Nessuno)
            {
                pages.Add(new PageSpec
                {
                    TemplateFile = VerbaleCatalog.GetTemplateRelativePath(verbaleTipo),
                    SlotPhotos = Array.Empty<(PhotoItemData, string)>(),
                    // Verbale: solo la propria intestazione nel corpo, senza header/logo del fascicolo.
                    StandaloneNoFascicoloHeader = true
                });
            }

            // Se sono emerse tracce utili → verbale di sequestro aggiuntivo.
            var v = project.Verbale;
            if (v is { EmerseTracceUtili: true }
                && verbaleTipo == VerbaleTipo.ServizioDanneggiamento)
            {
                pages.Add(new PageSpec
                {
                    TemplateFile = VerbaleCatalog.SequestroFile,
                    SlotPhotos = Array.Empty<(PhotoItemData, string)>(),
                    StandaloneNoFascicoloHeader = true
                });
            }
        }

        return pages;
    }

    /// <summary>
    /// Pagine foto 1/2/3/4 per foglio. Layout 3 usa il modulo a 4 slot (4° vuoto rimosso).
    /// Layout 4 con resto 3 → spezza in 2+1.
    /// </summary>
    private static void AppendFotoPages(
        List<PageSpec> pages,
        IReadOnlyList<(PhotoItemData Data, string Path)> ordered,
        int perPage,
        string singlePageTemplate)
    {
        var index = 0;
        while (index < ordered.Count)
        {
            var left = ordered.Count - index;
            var take = Math.Min(perPage, left);
            if (perPage == 4 && take == 3)
                take = 2;

            var slice = ordered.Skip(index).Take(take).ToList();
            var template = slice.Count switch
            {
                4 => "FFD_Fascicolo4IMGPag.docx",
                3 => "FFD_Fascicolo4IMGPag.docx",
                2 => "FFD_Fascicolo2IMGPag.docx",
                _ => singlePageTemplate
            };

            // Misure uniformi: 3-per-pagina usa la griglia da 4.
            var layoutSlots = perPage switch
            {
                3 => 4,
                4 => 4,
                2 => 2,
                _ => 1
            };
            if (slice.Count == 1)
                layoutSlots = 1;
            else if (slice.Count == 2 && perPage != 3)
                layoutSlots = 2;

            pages.Add(new PageSpec
            {
                TemplateFile = template,
                SlotPhotos = slice,
                StartIndex = index + 1,
                PhotoLayoutSlots = layoutSlots
            });
            index += take;
        }
    }

    private static VerbaleTipo ResolveVerbaleTipo(FotoCrashProjectData project)
    {
        if (project.VerbaleTipo != VerbaleTipo.Nessuno)
            return project.VerbaleTipo;
        // Compatibilità progetti vecchi: solo checkbox "Inserisci verbale"
        return project.InserisciVerbale ? VerbaleTipo.DispositivoConsegnato : VerbaleTipo.Nessuno;
    }

    private static string BuildLegenda(
        FotoCrashProjectData project,
        IReadOnlyList<(PhotoItemData Data, string Path)> ordered)
    {
        if (!string.IsNullOrWhiteSpace(project.Legenda))
            return project.Legenda;

        return string.Join(Environment.NewLine,
            ordered.Select((p, i) =>
            {
                var tipo = string.IsNullOrWhiteSpace(p.Data.Tipo) ? null : p.Data.Tipo.Trim();
                var desc = string.IsNullOrWhiteSpace(p.Data.Descrizione)
                    ? null
                    : p.Data.Descrizione.Trim();
                if (tipo is not null && desc is not null)
                    return $"{i + 1}. {tipo}: {desc}";
                if (tipo is not null)
                    return $"{i + 1}. {tipo}";
                return $"{i + 1}. {desc ?? Path.GetFileNameWithoutExtension(p.Data.FileName)}";
            }));
    }

    private static void AddVerbalePlaceholders(
        Dictionary<string, string> textMap,
        FotoCrashProjectData project,
        AppSettings settings)
    {
        var v = project.Verbale ?? new VerbaleDati();
        var verbalizzante = string.IsNullOrWhiteSpace(v.Verbalizzante)
            ? (string.IsNullOrWhiteSpace(project.Operante1) ? settings.Operante1 : project.Operante1)
            : v.Verbalizzante;
        var luogoUfficio = string.IsNullOrWhiteSpace(v.LuogoUfficio)
            ? (string.IsNullOrWhiteSpace(project.Luogo) ? "Comando Stazione Carabinieri" : project.Luogo)
            : v.LuogoUfficio;
        var dataVerbale = string.IsNullOrWhiteSpace(v.DataVerbale)
            ? project.Data.ToString("dd MMMM yyyy", new System.Globalization.CultureInfo("it-IT"))
            : v.DataVerbale;
        var dataIspezione = string.IsNullOrWhiteSpace(v.DataIspezione)
            ? project.Data.ToString("dd.MM.yyyy")
            : v.DataIspezione;
        var luogoRel = string.IsNullOrWhiteSpace(v.LuogoRelazione) ? project.Luogo : v.LuogoRelazione;
        var anno = string.IsNullOrWhiteSpace(v.Anno) ? project.Data.Year.ToString() : v.Anno;
        var giorno = string.IsNullOrWhiteSpace(v.Giorno) ? project.Data.Day.ToString() : v.Giorno;
        var mese = string.IsNullOrWhiteSpace(v.Mese)
            ? project.Data.ToString("MMMM", new System.Globalization.CultureInfo("it-IT"))
            : v.Mese;

        textMap["{<tPersonaNome>}"] = FormatPersonName(v.PersonaNome);
        textMap["{<tPersonaNatoA>}"] = v.PersonaNatoA ?? string.Empty;
        textMap["{<tPersonaDataNascita>}"] = v.PersonaDataNascita ?? string.Empty;
        var indirizzoCivico = (v.PersonaIndirizzoCivico ?? string.Empty).Trim();
        var comuneResidenza = (v.PersonaResidenza ?? string.Empty).Trim();
        // Template: residente in {indirizzo}{residenza} → "Via X n. 1, Turi (BA)"
        textMap["{<tPersonaIndirizzoCivico>}"] = string.IsNullOrEmpty(indirizzoCivico)
            ? string.Empty
            : indirizzoCivico + (string.IsNullOrEmpty(comuneResidenza) ? string.Empty : ", ");
        textMap["{<tPersonaResidenza>}"] = comuneResidenza;
        textMap["{<tPersonaTel>}"] = v.PersonaTel ?? string.Empty;
        textMap["{<tPersonaStatoCivile>}"] = v.PersonaStatoCivile ?? string.Empty;
        textMap["{<tPersonaProfessione>}"] = v.PersonaProfessione ?? string.Empty;
        textMap["{<tDocumentoTipo>}"] = v.DocumentoTipo ?? string.Empty;
        textMap["{<tDocumentoNr>}"] = v.DocumentoNr ?? string.Empty;
        textMap["{<tDocumentoRilascio>}"] = v.DocumentoRilascio ?? string.Empty;
        // Solo il reato scelto in select (niente testo fisso "truffa/" nel template).
        textMap["{<tReato>}"] = (v.Reato ?? string.Empty).Trim();
        textMap["{<tDispositivo>}"] = (v.Dispositivo ?? string.Empty).Trim();
        textMap["{<tDataVerbale>}"] = dataVerbale;
        textMap["{<tOraVerbale>}"] = v.OraVerbale ?? string.Empty;
        textMap["{<tLuogoUfficio>}"] = luogoUfficio;
        textMap["{<tVerbalizzante>}"] = FormatPersonName(verbalizzante);
        // Elenco file/danni: espansi su più paragrafi numerati (non in textMap).
        var oggetto = SanitizeField(v.OggettoDanno);
        if (string.IsNullOrWhiteSpace(oggetto)
            && (!string.IsNullOrWhiteSpace(v.VeicoloMarca) || !string.IsNullOrWhiteSpace(v.VeicoloModello)))
            oggetto = "autovettura";
        // Veicolo: solo campi compilati + eventuali dettagli aggiuntivi (vuoti = niente in documento).
        var descrizioneOggetto = ComposeDescrizioneOggetto(v);
        var luogoOggetto = string.IsNullOrWhiteSpace(v.LuogoOggetto) ? v.LuoghiParcheggio : v.LuogoOggetto;
        if (string.IsNullOrWhiteSpace(luogoOggetto))
            luogoOggetto = ComposeLuogoIntervento(v);
        // Origine denuncia = fonte di verità per il tipo atto (salvo personalizzazione libera).
        var tipoAtto = ResolveTipoAtto(v);

        textMap["{<tTipoAtto>}"] = tipoAtto;
        textMap["{<tOrigineDenuncia>}"] = SanitizeField(v.OrigineDenuncia);
        textMap["{<tCentraleOperativa>}"] = SanitizeField(v.CentraleOperativa);
        textMap["{<tInterventoVia>}"] = SanitizeField(v.InterventoVia);
        textMap["{<tInterventoComune>}"] = SanitizeField(v.InterventoComune);
        textMap["{<tLuogoIntervento>}"] = ComposeLuogoIntervento(v);
        textMap["{<tAperturaDenuncia>}"] = BuildAperturaDenuncia(v);
        textMap["{<tOggettoDanno>}"] = oggetto;
        textMap["{<tDescrizioneOggetto>}"] = descrizioneOggetto;
        textMap["{<tOraIspezione>}"] = v.OraIspezione ?? string.Empty;
        textMap["{<tDataIspezione>}"] = dataIspezione;
        textMap["{<tVeicoloMarca>}"] = SanitizeField(v.VeicoloMarca);
        textMap["{<tVeicoloModello>}"] = SanitizeField(v.VeicoloModello);
        textMap["{<tVeicoloColore>}"] = SanitizeField(v.VeicoloColore);
        textMap["{<tVeicoloTarga>}"] = SanitizeField(v.VeicoloTarga);
        textMap["{<tAnno>}"] = anno;
        textMap["{<tGiorno>}"] = giorno;
        textMap["{<tMese>}"] = mese;
        textMap["{<tLuogoRelazione>}"] = string.IsNullOrWhiteSpace(luogoRel) ? (project.Luogo ?? string.Empty) : luogoRel;
        textMap["{<tOraRelazione>}"] = v.OraRelazione ?? string.Empty;
        textMap["{<tTurno>}"] = v.Turno ?? string.Empty;
        textMap["{<tOraInizioDanno>}"] = v.OraInizioDanno ?? string.Empty;
        textMap["{<tDataInizioDanno>}"] = v.DataInizioDanno ?? string.Empty;
        textMap["{<tOraFineDanno>}"] = v.OraFineDanno ?? string.Empty;
        textMap["{<tDataFineDanno>}"] = v.DataFineDanno ?? string.Empty;
        textMap["{<tLuogoOggetto>}"] = luogoOggetto ?? string.Empty;
        textMap["{<tLuoghiParcheggio>}"] = luogoOggetto ?? string.Empty;
        // Checkbox EmerseTracceUtili = fonte di verità (evita contraddizioni col verbale di sequestro).
        textMap["{<tNoteIspezione>}"] = VerbaleDati.ResolveNoteIspezione(v.EmerseTracceUtili, v.NoteIspezione);

        // OGGETTO in Word: «del/i seguente/i oggetti/armi:» + elenco (niente oggetto singolo ridondante).
        var descrizioneSeq = SanitizeField(v.DescrizioneOggettoSequestro);

        var oraSequestro = string.IsNullOrWhiteSpace(v.OraSequestro) || IsPersonalizza(v.OraSequestro)
            ? (string.IsNullOrWhiteSpace(v.OraRelazione) ? v.OraIspezione : v.OraRelazione)
            : v.OraSequestro;
        var dataSeq = TryResolveSequestroDateParts(v, project);
        var isSopralluogo = IsSopralluogo(v.ModalitaRitrovo);
        var contesto = SanitizeField(v.ContestoProprietaSequestro);
        if (string.IsNullOrWhiteSpace(contesto))
            contesto = "nell'abitazione di proprietà di";

        var op1 = FormatPersonName(string.IsNullOrWhiteSpace(project.Operante1) ? settings.Operante1 : project.Operante1);
        var op2 = FormatPersonName(string.IsNullOrWhiteSpace(project.Operante2) ? settings.Operante2 : project.Operante2);
        textMap["{<tOperante1>}"] = op1;
        textMap["{<tOperante2>}"] = op2;

        // Template nuovi: OGGETTO già «del/i seguente/i oggetti/armi:».
        // Template vecchi con {<tOggettoSequestro>}: riempi con la stessa formula (niente oggetto singolo).
        textMap["{<tOggettoSequestro>}"] = "del/i seguente/i oggetti/armi";
        textMap["{<tDescrizioneOggettoSequestro>}"] = descrizioneSeq;
        textMap["{<tModalitaRitrovo>}"] = SanitizeField(v.ModalitaRitrovo);
        textMap["{<tContestoProprietaSequestro>}"] = contesto;
        textMap["{<tLuogoRitrovo>}"] = SanitizeField(v.LuogoRitrovo);
        var luogoFattoSeq = SanitizeField(v.LuogoFattoSequestro);
        if (string.IsNullOrWhiteSpace(luogoFattoSeq))
            luogoFattoSeq = ComposeLuogoIntervento(v);
        if (string.IsNullOrWhiteSpace(luogoFattoSeq))
            luogoFattoSeq = project.Luogo ?? string.Empty;
        textMap["{<tLuogoFattoSequestro>}"] = luogoFattoSeq;
        textMap["{<tOraSequestro>}"] = oraSequestro ?? string.Empty;
        textMap["{<tOraFattoSequestro>}"] = string.IsNullOrWhiteSpace(SanitizeField(v.OraFattoSequestro))
            ? (oraSequestro ?? string.Empty)
            : SanitizeField(v.OraFattoSequestro)!;
        textMap["{<tDataSequestro>}"] = dataSeq.Formatted;
        textMap["{<tIntestazionePersonaSequestro>}"] = isSopralluogo
            ? $"…rinvenuto {contesto}:"
            : "…operato a carico di:";
        // Se c'è data sequestro dedicata (anche «ignoto»), allinea anno/giorno/mese del template sequestro.
        if (!string.IsNullOrWhiteSpace(v.DataSequestro))
        {
            textMap["{<tAnno>}"] = dataSeq.Anno;
            textMap["{<tGiorno>}"] = dataSeq.Giorno;
            textMap["{<tMese>}"] = dataSeq.Mese;
        }

        // Evita di stampare "(PERSONALIZZA TU)" anche sugli oggetti generici del verbale.
        textMap["{<tOggettoDanno>}"] = SanitizeField(textMap.GetValueOrDefault("{<tOggettoDanno>}"));
        textMap["{<tDescrizioneOggetto>}"] = SanitizeField(textMap.GetValueOrDefault("{<tDescrizioneOggetto>}"));
        textMap["{<tTipoAtto>}"] = ResolveTipoAtto(v);

        textMap["{<tNarrativaSequestro>}"] = BuildNarrativaSequestro(v, project, settings, oraSequestro ?? string.Empty);
    }

    private static string ResolveTipoAtto(VerbaleDati v)
    {
        var origine = SanitizeField(v.OrigineDenuncia);
        if (origine.Contains("Centrale Operativa", StringComparison.OrdinalIgnoreCase))
            return "Annotazione di P.G.";
        return "Relazione di servizio";
    }

    private static string ComposeLuogoIntervento(VerbaleDati v)
    {
        var via = SanitizeField(v.InterventoVia);
        var comune = SanitizeField(v.InterventoComune);
        if (string.IsNullOrEmpty(via) && string.IsNullOrEmpty(comune))
            return string.Empty;
        if (string.IsNullOrEmpty(via))
            return comune;
        if (string.IsNullOrEmpty(comune))
            return via;
        return $"{via}, {comune}";
    }

    private static string BuildAperturaDenuncia(VerbaleDati v)
    {
        var nome = string.IsNullOrWhiteSpace(v.PersonaNome) ? "________" : FormatPersonName(v.PersonaNome);
        var origine = SanitizeField(v.OrigineDenuncia);
        var centrale = SanitizeField(v.CentraleOperativa);

        if (origine.Contains("Centrale Operativa", StringComparison.OrdinalIgnoreCase))
        {
            var co = string.IsNullOrWhiteSpace(centrale) ? "________" : centrale;
            var luogo = ComposeLuogoIntervento(v);
            if (string.IsNullOrWhiteSpace(luogo))
                return
                    $"a seguito di intervento inviato dalla locale Centrale Operativa di {co}, si accertava";
            return
                $"a seguito di intervento inviato dalla locale Centrale Operativa di {co}, " +
                $"relativo a fatti siti in {luogo}, si accertava";
        }

        // Denuncia in Ufficio (default) oppure testo personalizzato già usato come apertura.
        if (string.IsNullOrWhiteSpace(origine)
            || origine.Contains("Denuncia in Ufficio", StringComparison.OrdinalIgnoreCase))
        {
            return
                $"si presentava presso questi Uffici il/la Sig./Sig.ra {nome}, sopra meglio generalizzato/a, " +
                "il/la quale denunciava";
        }

        // PERSONALIZZA / testo libero: usato come formula di apertura (senza ripetere "che").
        return origine.Trim().TrimEnd(',') + ",";
    }

    private static bool IsSopralluogo(string? modalita) =>
        (modalita ?? string.Empty).StartsWith("Sopralluogo", StringComparison.OrdinalIgnoreCase);

    private static bool IsPersonalizza(string? value) =>
        string.Equals(value?.Trim(), "(PERSONALIZZA TU)", StringComparison.OrdinalIgnoreCase);

    private static string SanitizeField(string? value) =>
        string.IsNullOrWhiteSpace(value) || IsPersonalizza(value) ? string.Empty : value.Trim();

    private static (string Anno, string Giorno, string Mese, string Formatted) TryResolveSequestroDateParts(
        VerbaleDati v,
        FotoCrashProjectData project)
    {
        var it = new System.Globalization.CultureInfo("it-IT");

        // «ignoto» deve restare tale: non inventare data da ispezione/progetto.
        if (string.Equals(v.DataSequestro?.Trim(), "ignoto", StringComparison.OrdinalIgnoreCase))
        {
            return (
                string.IsNullOrWhiteSpace(v.Anno) ? "ignoto" : v.Anno,
                string.IsNullOrWhiteSpace(v.Giorno) ? "ignoto" : v.Giorno,
                string.IsNullOrWhiteSpace(v.Mese) ? "ignoto" : v.Mese,
                "ignoto");
        }

        DateTime? dt = null;
        if (!string.IsNullOrWhiteSpace(v.DataSequestro)
            && DateTime.TryParse(v.DataSequestro, it, System.Globalization.DateTimeStyles.None, out var parsed))
            dt = parsed.Date;
        else if (!string.IsNullOrWhiteSpace(v.DataIspezione)
                 && !string.Equals(v.DataIspezione.Trim(), "ignoto", StringComparison.OrdinalIgnoreCase)
                 && DateTime.TryParse(v.DataIspezione, it, System.Globalization.DateTimeStyles.None, out parsed))
            dt = parsed.Date;
        else
            dt = project.Data.Date;

        var d = dt ?? project.Data.Date;
        return (
            string.IsNullOrWhiteSpace(v.Anno) ? d.Year.ToString() : v.Anno,
            string.IsNullOrWhiteSpace(v.Giorno) ? d.Day.ToString() : v.Giorno,
            string.IsNullOrWhiteSpace(v.Mese) ? d.ToString("MMMM", it) : v.Mese,
            d.ToString("dd/MM/yyyy"));
    }

    private static string BuildNarrativaSequestro(
        VerbaleDati v,
        FotoCrashProjectData project,
        AppSettings settings,
        string oraSequestro)
    {
        var op1 = FormatPersonName(string.IsNullOrWhiteSpace(project.Operante1) ? settings.Operante1 : project.Operante1);
        var op2 = FormatPersonName(string.IsNullOrWhiteSpace(project.Operante2) ? settings.Operante2 : project.Operante2);
        var operanti = string.IsNullOrWhiteSpace(op2)
            ? op1
            : $"{op1} e {op2}";

        var oraFatto = string.IsNullOrWhiteSpace(v.OraFattoSequestro)
            ? (string.IsNullOrWhiteSpace(oraSequestro) ? "ignoto" : oraSequestro)
            : v.OraFattoSequestro;
        var luogo = string.IsNullOrWhiteSpace(v.LuogoFattoSequestro)
            ? (string.IsNullOrWhiteSpace(ComposeLuogoIntervento(v))
                ? (string.IsNullOrWhiteSpace(project.Luogo) ? "luogo in atti" : project.Luogo)
                : ComposeLuogoIntervento(v))
            : v.LuogoFattoSequestro;
        // Priorità: nominativo sequestro → denunciante → formula generica (mai il centralinista CO).
        var personaRaw = !string.IsNullOrWhiteSpace(v.PersonaSequestro)
            ? v.PersonaSequestro
            : !string.IsNullOrWhiteSpace(v.PersonaNome)
                ? v.PersonaNome
                : null;
        var persona = string.IsNullOrWhiteSpace(personaRaw)
            ? "la persona in atti"
            : FormatPersonName(personaRaw);
        var dettaglio = SanitizeField(v.LuogoRitrovo);
        var isSopralluogo = IsSopralluogo(v.ModalitaRitrovo);
        var contesto = SanitizeField(v.ContestoProprietaSequestro);
        if (string.IsNullOrWhiteSpace(contesto))
            contesto = "nell'abitazione di proprietà di";

        if (isSopralluogo)
        {
            var dove = string.IsNullOrWhiteSpace(dettaglio)
                ? string.Empty
                : $", precisamente {dettaglio}";
            return
                $"Noi sottoscritti Ufficiali ed Agenti di Polizia Giudiziaria {operanti}, effettivi al suddetto reparto, " +
                $"diamo atto a chi di competenza che in data odierna, alle precedenti ore {oraFatto} circa, in {luogo}, " +
                $"a seguito di sopralluogo/ispezione {contesto} {persona}{dove}, " +
                $"procedevamo al sequestro penale del/i seguente/i oggetti/armi indicati in oggetto.";
        }

        var occultato = string.IsNullOrWhiteSpace(dettaglio)
            ? "di cose in possesso alla persona"
            : $"di {dettaglio} in possesso a {persona}";
        return
            $"Noi sottoscritti Ufficiali ed Agenti di Polizia Giudiziaria {operanti}, effettivi al suddetto reparto, " +
            $"diamo atto a chi di competenza che in data odierna, alle precedenti ore {oraFatto} circa, in {luogo}, " +
            $"a seguito di perquisizione {occultato}, in oggetto meglio indicata, perquisizione effettuata in quanto " +
            $"sussistevano fondati motivi di ritenere che all'interno di essa si trovassero occultate cose o tracce " +
            $"pertinenti al reato per cui si procede che potevano essere cancellate o disperse, " +
            $"procedevamo al sequestro penale del/i seguente/i oggetti/armi indicati in oggetto.";
    }

    private static IReadOnlyList<string> ParseElencoLines(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return Array.Empty<string>();

        return raw
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n', StringSplitOptions.None)
            .Select(StripElencoNumberPrefix)
            .Where(s => !string.IsNullOrWhiteSpace(s) && !IsPersonalizza(s))
            .Select(s => s.Trim())
            .ToList();
    }

    /// <summary>Voci elenco con numerazione esplicita «1) …» (Word lista disattivata per evitare doppio marker).</summary>
    private static IReadOnlyList<string> FormatElencoNumbered(IReadOnlyList<string> items)
    {
        if (items.Count == 0)
            return Array.Empty<string>();

        return items
            .Select((item, i) => $"{i + 1}) {StripElencoNumberPrefix(item.Trim())}")
            .ToList();
    }

    /// <summary>
    /// Elenco oggetti sequestrati: anche un solo oggetto va come voce 1).
    /// Se l'elenco è vuoto ma c'è OggettoSequestro/descrizione, crea automaticamente la voce.
    /// </summary>
    private static IReadOnlyList<string> BuildElencoOggettiSequestro(VerbaleDati v)
    {
        var items = ParseElencoLines(v.ElencoOggettiSequestro).ToList();
        if (items.Count == 0)
        {
            var oggetto = SanitizeField(v.OggettoSequestro);
            var desc = SanitizeField(v.DescrizioneOggettoSequestro);
            if (!string.IsNullOrWhiteSpace(oggetto) || !string.IsNullOrWhiteSpace(desc))
            {
                items.Add(!string.IsNullOrWhiteSpace(oggetto) && !string.IsNullOrWhiteSpace(desc)
                    ? $"{oggetto} ({desc})"
                    : (string.IsNullOrWhiteSpace(oggetto) ? desc : oggetto));
            }
        }

        return FormatElencoSequestro(items);
    }

    private static IReadOnlyList<string> FormatElencoSequestro(IReadOnlyList<string> items)
    {
        if (items.Count == 0)
            return Array.Empty<string>();

        return items
            .Select((item, i) =>
            {
                var t = StripElencoNumberPrefix(item.Trim().TrimEnd(';'));
                if (t.StartsWith("Nr ", StringComparison.OrdinalIgnoreCase)
                    || t.StartsWith("N. ", StringComparison.OrdinalIgnoreCase))
                {
                    var sp = t.IndexOf(' ');
                    if (sp > 0) t = t[(sp + 1)..].Trim();
                }

                return $"{i + 1}) {t};";
            })
            .ToList();
    }

    private static string StripElencoNumberPrefix(string line)
    {
        var m = System.Text.RegularExpressions.Regex.Match(line.Trim(), @"^\d+[\)\.\-]\s*(.*)$");
        return m.Success ? m.Groups[1].Value.Trim() : line.Trim();
    }

    /// <summary>
    /// Sostituisce un placeholder in un paragrafo (anche lista Word) con N paragrafi, uno per voce.
    /// </summary>
    private static void ExpandListPlaceholder(OpenXmlElement root, string placeholder, IReadOnlyList<string> items)
    {
        foreach (var paragraph in root.Descendants<Paragraph>().ToList())
        {
            var texts = paragraph.Descendants<Text>().ToList();
            if (texts.Count == 0)
                continue;

            var full = string.Concat(texts.Select(t => t.Text));
            if (!full.Contains(placeholder, StringComparison.Ordinal))
                continue;

            // Togli voci vuote residue della lista Word (2., 3., …) dopo il placeholder.
            RemoveFollowingEmptyListItems(paragraph);

            if (items.Count == 0)
            {
                // Evita il "1)" vuoto lasciato dalla numerazione Word.
                ClearParagraphNumbering(paragraph);
                SetParagraphPlainText(paragraph, string.Empty);
                return;
            }

            // Numerazione nel testo ("1) …"): togli marker lista Word per non duplicare.
            ClearParagraphNumbering(paragraph);
            ApplyElencoParagraphStyle(paragraph, isFirst: true);
            SetParagraphPlainText(paragraph, items[0]);
            OpenXmlElement insertAfter = paragraph;
            for (var i = 1; i < items.Count; i++)
            {
                var clone = (Paragraph)paragraph.CloneNode(true);
                ClearParagraphNumbering(clone);
                ApplyElencoParagraphStyle(clone, isFirst: false);
                SetParagraphPlainText(clone, items[i]);
                insertAfter.InsertAfterSelf(clone);
                insertAfter = clone;
            }

            return;
        }
    }

    /// <summary>
    /// Blocco firme sequestro allineato: tabella 2 colonne (linea + nominativo).
    /// Sostituisce eventuali firme disallineate già presenti nel template.
    /// </summary>
    private static void EnsureFirmeOperantiSequestro(
        Body body,
        FotoCrashProjectData project,
        AppSettings settings)
    {
        // Tutti i verbali: firme a 2 colonne (toglie anche «IL VERBALIZZANTE» storto dei template).
        var op1 = FormatPersonName(string.IsNullOrWhiteSpace(project.Operante1) ? settings.Operante1 : project.Operante1);
        var op2 = FormatPersonName(string.IsNullOrWhiteSpace(project.Operante2) ? settings.Operante2 : project.Operante2);

        // Rimuove firme vecchie / placeholder disallineati / «IL VERBALIZZANTE» residuo.
        foreach (var p in body.Elements<Paragraph>().ToList())
        {
            var t = string.Concat(p.Descendants<Text>().Select(x => x.Text));
            var compact = CompactLetters(t);
            if (compact.Contains("ILVERBALIZZANTE", StringComparison.OrdinalIgnoreCase)
                || t.Contains("I verbalizzanti", StringComparison.OrdinalIgnoreCase)
                || t.Contains("{<tOperante1>}", StringComparison.Ordinal)
                || t.Contains("{<tOperante2>}", StringComparison.Ordinal)
                || (t.Contains('_') && t.Count(c => c == '_') >= 20
                    && (t.Contains(op1) || t.Contains(op2) || string.IsNullOrWhiteSpace(t.Replace("_", "").Trim()))))
            {
                // Solo blocchi firma: linee underscore o titolo/nominativi operanti in coda.
                if (compact.Contains("ILVERBALIZZANTE", StringComparison.OrdinalIgnoreCase)
                    || t.Contains("I verbalizzanti", StringComparison.OrdinalIgnoreCase)
                    || t.Contains("{<tOperante", StringComparison.Ordinal)
                    || (t.Count(c => c == '_') >= 20 && !t.Contains("Fatto", StringComparison.OrdinalIgnoreCase)))
                    p.Remove();
            }
        }

        // Se restano paragrafi con solo i nominativi subito dopo Fatto…, ripulisci quelli corti.
        foreach (var p in body.Elements<Paragraph>().ToList())
        {
            var t = string.Concat(p.Descendants<Text>().Select(x => x.Text)).Trim();
            if (string.IsNullOrEmpty(t))
                continue;
            if ((!string.IsNullOrEmpty(op1) && t == op1)
                || (!string.IsNullOrEmpty(op2) && t == op2)
                || (t.Contains(op1) && t.Contains(op2) && t.Length < 120))
                p.Remove();
        }

        static Paragraph CenterPara(string text, bool bold = false, string before = "0", string after = "60")
        {
            var rPr = new RunProperties(
                new RunFonts { Ascii = "Times New Roman", HighAnsi = "Times New Roman" },
                new FontSize { Val = "22" });
            if (bold)
                rPr.AppendChild(new Bold());
            return new Paragraph(
                new ParagraphProperties(
                    new Justification { Val = JustificationValues.Center },
                    new SpacingBetweenLines { Before = before, After = after }),
                new Run(rPr, new Text(text) { Space = SpaceProcessingModeValues.Preserve }));
        }

        static TableCell SigCell(string line, string name)
        {
            return new TableCell(
                new TableCellProperties(
                    new TableCellWidth { Type = TableWidthUnitValues.Pct, Width = "2500" },
                    new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center }),
                CenterPara(line, after: "80"),
                CenterPara(name, after: "40"));
        }

        var table = new Table(
            new TableProperties(
                new TableWidth { Type = TableWidthUnitValues.Pct, Width = "5000" },
                new TableBorders(
                    new TopBorder { Val = BorderValues.Nil },
                    new LeftBorder { Val = BorderValues.Nil },
                    new BottomBorder { Val = BorderValues.Nil },
                    new RightBorder { Val = BorderValues.Nil },
                    new InsideHorizontalBorder { Val = BorderValues.Nil },
                    new InsideVerticalBorder { Val = BorderValues.Nil }),
                new TableJustification { Val = TableRowAlignmentValues.Center }),
            new TableGrid(new GridColumn { Width = "4500" }, new GridColumn { Width = "4500" }),
            new TableRow(
                SigCell("________________________", string.IsNullOrWhiteSpace(op1) ? " " : op1),
                SigCell("________________________", string.IsNullOrWhiteSpace(op2) ? " " : op2)));

        // Inserisci dopo «Fatto, letto…» se presente, altrimenti in coda (prima di sectPr).
        Paragraph? fatto = null;
        foreach (var p in body.Elements<Paragraph>())
        {
            var t = string.Concat(p.Descendants<Text>().Select(x => x.Text));
            if (t.Contains("Fatto, letto", StringComparison.OrdinalIgnoreCase))
                fatto = p;
        }

        var title = CenterPara("I verbalizzanti", bold: true, before: "360", after: "200");
        var sect = body.Elements<SectionProperties>().LastOrDefault();
        if (fatto is not null)
        {
            fatto.InsertAfterSelf(title);
            title.InsertAfterSelf(table);
        }
        else if (sect is not null)
        {
            body.InsertBefore(title, sect);
            body.InsertBefore(table, sect);
        }
        else
        {
            body.AppendChild(title);
            body.AppendChild(table);
        }
    }

    /// <summary>Indentazione e spaziatura leggibile per elenchi 1) 2) 3) nei verbali.</summary>
    private static void ApplyElencoParagraphStyle(Paragraph paragraph, bool isFirst)
    {
        var pPr = paragraph.ParagraphProperties ??= new ParagraphProperties();
        pPr.GetFirstChild<Indentation>()?.Remove();
        pPr.AppendChild(new Indentation
        {
            Left = "709",
            Hanging = "360"
        });
        var spacing = pPr.GetFirstChild<SpacingBetweenLines>();
        if (spacing is null)
        {
            spacing = new SpacingBetweenLines();
            pPr.AppendChild(spacing);
        }

        spacing.Before = isFirst ? "200" : "40";
        spacing.After = "40";
        spacing.Line = "276";
        spacing.LineRule = LineSpacingRuleValues.Auto;
        if (pPr.Justification is null)
            pPr.Justification = new Justification { Val = JustificationValues.Both };
    }

    private static void ClearParagraphNumbering(Paragraph paragraph)
    {
        var num = paragraph.ParagraphProperties?.NumberingProperties;
        num?.Remove();
    }

    private static void RemoveFollowingEmptyListItems(Paragraph start)
    {
        var numId = start.ParagraphProperties?.NumberingProperties?.NumberingId?.Val?.Value;
        if (numId is null)
            return;

        var next = start.NextSibling<Paragraph>();
        while (next is not null)
        {
            var nextNum = next.ParagraphProperties?.NumberingProperties?.NumberingId?.Val?.Value;
            if (nextNum != numId)
                break;

            var text = string.Concat(next.Descendants<Text>().Select(t => t.Text)).Trim();
            var remove = next;
            next = next.NextSibling<Paragraph>();
            if (string.IsNullOrWhiteSpace(text))
                remove.Remove();
            else
                break;
        }
    }

    private static void SetParagraphPlainText(Paragraph paragraph, string text)
    {
        var runs = paragraph.Elements<Run>().ToList();
        Run? keep = null;
        foreach (var run in runs)
        {
            if (keep is null && run.Descendants<Text>().Any())
            {
                keep = run;
                continue;
            }
            run.Remove();
        }

        if (keep is null)
        {
            keep = new Run(new Text(text));
            paragraph.AppendChild(keep);
            return;
        }

        var existingTexts = keep.Descendants<Text>().ToList();
        if (existingTexts.Count == 0)
        {
            keep.AppendChild(new Text(text));
        }
        else
        {
            existingTexts[0].Text = text;
            if (text.Length > 0 && (text[0] == ' ' || text[^1] == ' '))
                existingTexts[0].Space = SpaceProcessingModeValues.Preserve;
            for (var i = 1; i < existingTexts.Count; i++)
                existingTexts[i].Remove();
        }

        // Rimuovi altri Text rimasti fuori dal run tenuto
        foreach (var t in paragraph.Descendants<Text>().Skip(1).ToList())
            t.Text = string.Empty;
    }

    /// <summary>Nome/cognome in MAIUSCOLO per i verbali.</summary>
    private static string FormatPersonName(string? name)
    {
        var n = SanitizeField(name);
        return string.IsNullOrWhiteSpace(n)
            ? string.Empty
            : n.ToUpper(System.Globalization.CultureInfo.GetCultureInfo("it-IT"));
    }

    /// <summary>
    /// Verbali: testo giustificato; nomi/cognomi già in maiuscolo evidenziati in grassetto.
    /// </summary>
    private static void ApplyVerbaleBodyFormatting(
        Body body,
        FotoCrashProjectData project,
        AppSettings settings,
        VerbaleDati v)
    {
        foreach (var paragraph in body.Descendants<Paragraph>())
        {
            var pPr = paragraph.ParagraphProperties ??= new ParagraphProperties();
            var jc = pPr.Justification?.Val?.Value;
            if (jc == JustificationValues.Center || jc == JustificationValues.Right)
                continue;
            if (pPr.Justification is null)
                pPr.Justification = new Justification { Val = JustificationValues.Both };
            else
                pPr.Justification.Val = JustificationValues.Both;
        }

        var names = new[]
            {
                FormatPersonName(v.PersonaNome),
                FormatPersonName(v.PersonaSequestro),
                FormatPersonName(v.Verbalizzante),
                FormatPersonName(project.Operante1),
                FormatPersonName(project.Operante2),
                FormatPersonName(settings.Operante1),
                FormatPersonName(settings.Operante2),
                FormatPersonName(settings.NomeComandante),
                FormatPersonName(settings.NomeViceComandante)
            }
            .Where(n => n.Length >= 2)
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(n => n.Length)
            .ToList();

        foreach (var name in names)
            BoldifyPlainTextOccurrences(body, name);
    }

    private static void BoldifyPlainTextOccurrences(OpenXmlElement root, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return;

        foreach (var paragraph in root.Descendants<Paragraph>().ToList())
        {
            var texts = paragraph.Descendants<Text>().ToList();
            if (texts.Count == 0)
                continue;

            var full = string.Concat(texts.Select(t => t.Text));
            if (full.IndexOf(name, StringComparison.Ordinal) < 0)
                continue;

            // Ricostruisci il paragrafo: pezzi normali + nome in grassetto.
            var pPr = paragraph.ParagraphProperties?.CloneNode(true);
            paragraph.RemoveAllChildren();
            if (pPr is not null)
                paragraph.AppendChild(pPr);

            var idx = 0;
            while (idx < full.Length)
            {
                var hit = full.IndexOf(name, idx, StringComparison.Ordinal);
                if (hit < 0)
                {
                    paragraph.AppendChild(new Run(
                        VerbaleBodyRunProperties(bold: false),
                        new Text(full[idx..]) { Space = SpaceProcessingModeValues.Preserve }));
                    break;
                }

                if (hit > idx)
                {
                    paragraph.AppendChild(new Run(
                        VerbaleBodyRunProperties(bold: false),
                        new Text(full[idx..hit]) { Space = SpaceProcessingModeValues.Preserve }));
                }

                paragraph.AppendChild(new Run(
                    VerbaleBodyRunProperties(bold: true),
                    new Text(name) { Space = SpaceProcessingModeValues.Preserve }));
                idx = hit + name.Length;
            }
        }
    }

    /// <summary>
    /// Refusi tipici dei template verbali: simboli Wingdings (quadratini), «IL VERBALIZZANTE»,
    /// intestazione caserma non centrata (Caption + rientro).
    /// </summary>
    private static void CleanupVerbaleArtifacts(Body body)
    {
        foreach (var run in body.Descendants<Run>().ToList())
        {
            var fonts = run.RunProperties?.GetFirstChild<RunFonts>();
            var ascii = fonts?.Ascii?.Value ?? string.Empty;
            var isSymbolFont =
                ascii.Contains("Wingdings", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ascii, "Symbol", StringComparison.OrdinalIgnoreCase);

            foreach (var text in run.Descendants<Text>().ToList())
            {
                var cleaned = StripPrivateUseChars(text.Text ?? string.Empty);
                if (!string.Equals(cleaned, text.Text, StringComparison.Ordinal))
                    text.Text = cleaned;
            }

            var runText = string.Concat(run.Descendants<Text>().Select(t => t.Text)).Trim();
            if (isSymbolFont && (string.IsNullOrEmpty(runText) || runText.All(ch => ch is ' ' or '–' or '-' or '—')))
            {
                run.Remove();
                continue;
            }

            if (isSymbolFont && runText.Length > 0 && runText.All(ch => ch > 0x1F && IsPrivateUse(ch)))
                run.Remove();
        }

        foreach (var p in body.Elements<Paragraph>().ToList())
        {
            var t = string.Concat(p.Descendants<Text>().Select(x => x.Text));
            var compact = CompactLetters(t);
            if (compact.Contains("ILVERBALIZZANTE", StringComparison.OrdinalIgnoreCase)
                && !compact.Contains("IVERBALIZZANTI", StringComparison.OrdinalIgnoreCase))
            {
                p.Remove();
                continue;
            }

            // Solo underscore di firma residui a destra.
            if (t.Count(c => c == '_') >= 20
                && string.IsNullOrWhiteSpace(t.Replace("_", string.Empty).Replace("\t", string.Empty)))
            {
                p.Remove();
                continue;
            }
        }

        // Prime righe intestazione (logo + caserma): centra e togli rientri Caption.
        foreach (var paragraph in body.Elements<Paragraph>().Take(8))
        {
            var hasDrawing = paragraph.Descendants<Drawing>().Any()
                             || paragraph.Descendants().Any(e => e.LocalName is "pict" or "object");
            var text = string.Concat(paragraph.Descendants<Text>().Select(t => t.Text)).Trim();
            if (!hasDrawing && string.IsNullOrEmpty(text))
                continue;
            if (!hasDrawing
                && text.Contains("OGGETTO", StringComparison.OrdinalIgnoreCase)
                && text.Length > 40)
                break;
            if (!hasDrawing
                && (text.Contains("relativa", StringComparison.OrdinalIgnoreCase)
                    || text.Contains("VERBALE", StringComparison.OrdinalIgnoreCase)
                    || text.Contains("sequestro", StringComparison.OrdinalIgnoreCase))
                && text.Length > 50)
                break;

            var pPr = paragraph.ParagraphProperties ??= new ParagraphProperties();
            pPr.GetFirstChild<Indentation>()?.Remove();
            pPr.GetFirstChild<Tabs>()?.Remove();
            if (pPr.Justification is null)
                pPr.Justification = new Justification { Val = JustificationValues.Center };
            else
                pPr.Justification.Val = JustificationValues.Center;

            // Togli trattini/spazi residui dei vecchi simboli telefono/fax.
            if (!hasDrawing && text.Length > 0 && text.Length <= 80)
            {
                foreach (var tx in paragraph.Descendants<Text>())
                {
                    var v = (tx.Text ?? string.Empty)
                        .Replace('\u00A0', ' ')
                        .Trim();
                    while (v.EndsWith('–') || v.EndsWith('—') || v.EndsWith('-'))
                        v = v[..^1].TrimEnd();
                    while (v.StartsWith('–') || v.StartsWith('—') || v.StartsWith('-'))
                        v = v[1..].TrimStart();
                    if (!string.Equals(v, tx.Text, StringComparison.Ordinal))
                        tx.Text = v;
                }
            }
        }
    }

    private static string CompactLetters(string text) =>
        new string((text ?? string.Empty).Where(char.IsLetterOrDigit).ToArray());

    private static bool IsPrivateUse(char ch) => ch is >= '\uE000' and <= '\uF8FF';

    private static string StripPrivateUseChars(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;
        var buffer = new char[text.Length];
        var n = 0;
        foreach (var ch in text)
        {
            if (IsPrivateUse(ch))
                continue;
            buffer[n++] = ch;
        }

        return n == text.Length ? text : new string(buffer, 0, n);
    }

    private static RunProperties VerbaleBodyRunProperties(bool bold, string fontName = "Times New Roman", int sizeHalfPoints = 22)
    {
        var rPr = new RunProperties(
            new RunFonts
            {
                Ascii = fontName,
                HighAnsi = fontName,
                ComplexScript = fontName,
                EastAsia = fontName
            },
            new FontSize { Val = sizeHalfPoints.ToString() },
            new FontSizeComplexScript { Val = sizeHalfPoints.ToString() });
        if (bold)
        {
            rPr.AppendChild(new Bold());
            rPr.AppendChild(new BoldComplexScript());
        }

        return rPr;
    }

    /// <summary>
    /// Forza Times New Roman 11 pt su tutto il corpo verbale (niente mix di font/taglie dal template).
    /// </summary>
    private static void NormalizeBodyFonts(OpenXmlElement root, string fontName = "Times New Roman", int sizeHalfPoints = 22)
    {
        var size = sizeHalfPoints.ToString();

        foreach (var run in root.Descendants<Run>())
        {
            // Solo disegno/break senza testo: non toccare (logo).
            if (!run.Descendants<Text>().Any() && run.Descendants<Drawing>().Any())
                continue;

            var rPr = run.RunProperties ??= new RunProperties();
            var fonts = rPr.GetFirstChild<RunFonts>();
            var ascii = fonts?.Ascii?.Value;
            if (string.Equals(ascii, "Wingdings", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ascii, "Symbol", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // Stili carattere del template (es. Titolo/Enfasi) → font/size diversi: togli.
            rPr.GetFirstChild<RunStyle>()?.Remove();

            if (fonts is null)
            {
                fonts = new RunFonts();
                rPr.PrependChild(fonts);
            }

            fonts.Ascii = fontName;
            fonts.HighAnsi = fontName;
            fonts.ComplexScript = fontName;
            fonts.EastAsia = fontName;

            var sz = rPr.GetFirstChild<FontSize>();
            if (sz is null)
                rPr.AppendChild(new FontSize { Val = size });
            else
                sz.Val = size;

            var szCs = rPr.GetFirstChild<FontSizeComplexScript>();
            if (szCs is null)
                rPr.AppendChild(new FontSizeComplexScript { Val = size });
            else
                szCs.Val = size;
        }

        foreach (var pPr in root.Descendants<ParagraphProperties>())
        {
            // Evita che lo stile paragrafo (Heading, ecc.) imponga altro font/size.
            var rPr = pPr.GetFirstChild<ParagraphMarkRunProperties>();
            if (rPr is null)
            {
                rPr = new ParagraphMarkRunProperties();
                pPr.AppendChild(rPr);
            }

            var fonts = rPr.GetFirstChild<RunFonts>();
            var ascii = fonts?.Ascii?.Value;
            if (string.Equals(ascii, "Wingdings", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ascii, "Symbol", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (fonts is null)
            {
                fonts = new RunFonts();
                rPr.PrependChild(fonts);
            }

            fonts.Ascii = fontName;
            fonts.HighAnsi = fontName;
            fonts.ComplexScript = fontName;
            fonts.EastAsia = fontName;

            var sz = rPr.GetFirstChild<FontSize>();
            if (sz is null)
                rPr.AppendChild(new FontSize { Val = size });
            else
                sz.Val = size;

            var szCs = rPr.GetFirstChild<FontSizeComplexScript>();
            if (szCs is null)
                rPr.AppendChild(new FontSizeComplexScript { Val = size });
            else
                szCs.Val = size;
        }
    }

    private static string ComposeDescrizioneOggetto(VerbaleDati v)
    {
        var parts = new List<string>();
        var marca = SanitizeField(v.VeicoloMarca);
        var modello = SanitizeField(v.VeicoloModello);
        var colore = SanitizeField(v.VeicoloColore);
        var targa = SanitizeField(v.VeicoloTarga);
        var dettagli = SanitizeField(v.DescrizioneOggetto);

        if (!string.IsNullOrWhiteSpace(marca) || !string.IsNullOrWhiteSpace(modello))
            parts.Add($"{marca} {modello}".Trim());
        if (!string.IsNullOrWhiteSpace(colore))
            parts.Add($"colore {colore}");
        if (!string.IsNullOrWhiteSpace(targa))
            parts.Add($"targata {targa}");
        if (!string.IsNullOrWhiteSpace(dettagli))
            parts.Add(dettagli);

        return string.Join(" ", parts);
    }

    private void ApplySettingsAndProject(
        WordprocessingDocument doc,
        FotoCrashProjectData project,
        AppSettings settings,
        PageSpec page)
    {
        var cte = project.UsaComandante
            ? (string.IsNullOrWhiteSpace(settings.EtichettaComandante) ? "Il Comandante" : settings.EtichettaComandante)
            : (string.IsNullOrWhiteSpace(settings.EtichettaViceComandante) ? "Il Vice Comandante" : settings.EtichettaViceComandante);

        var operanti = FormatOperanti(
            string.IsNullOrWhiteSpace(project.Operante1) ? settings.Operante1 : project.Operante1,
            string.IsNullOrWhiteSpace(project.Operante2) ? settings.Operante2 : project.Operante2);

        var nominativoFirma = project.UsaComandante
            ? (settings.NomeComandante ?? string.Empty)
            : (settings.NomeViceComandante ?? string.Empty);

        var textMap = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["{<tOggetto>}"] = project.Oggetto ?? string.Empty,
            ["{<tDescrizione>}"] = project.Descrizione ?? string.Empty,
            ["{<tLuogo>}"] = project.Luogo ?? string.Empty,
            ["{<tData>}"] = project.Data.ToString("dd/MM/yyyy"),
            // Operanti solo sul frontespizio (prima pagina). Pagine foto: firma CTE/NOMINATIVO.
            ["{<tMilitare>}"] = page.IncludeOperanti ? operanti : string.Empty,
            ["{<NOMINATIVO>}"] = nominativoFirma,
            ["{<CTE>}"] = cte,
            ["{<tNrFasciclo>}"] = project.NrFascicolo ?? string.Empty,
            ["{<tNrFascicolo>}"] = project.NrFascicolo ?? string.Empty,
            ["{<tLegenda>}"] = page.LegendaOverride ?? project.Legenda ?? string.Empty,
            ["{<tIntestazione1>}"] = settings.TimbroLineareRiga1 ?? string.Empty,
            ["{<tIntestazione2>}"] = settings.TimbroLineareRiga2 ?? string.Empty,
            ["{<tIntestazione3>}"] = settings.TimbroLineareRiga3 ?? string.Empty,
            ["{<tIntestazione4>}"] = settings.TimbroLineareRiga4 ?? string.Empty
        };

        AddVerbalePlaceholders(textMap, project, settings);

        // Nel solo verbale di sequestro: nominativo a carico di / proprietario (non centralinista CO).
        if (page.TemplateFile.Contains("Sequestro", StringComparison.OrdinalIgnoreCase))
        {
            var v = project.Verbale ?? new VerbaleDati();
            var nomeSeq = !string.IsNullOrWhiteSpace(v.PersonaSequestro)
                ? v.PersonaSequestro
                : v.PersonaNome;
            textMap["{<tPersonaNome>}"] = FormatPersonName(nomeSeq);
        }

        for (var slot = 0; slot < 4; slot++)
        {
            var n = slot + 1;
            if (slot < page.SlotPhotos.Count)
            {
                var nr = page.StartIndex + slot;
                textMap[$"{{<tNrFoto{n}>}}"] = nr.ToString();
                // Didascalia: formattata dopo (titolo grassetto + testo).
            }
            else
            {
                textMap[$"{{<tNrFoto{n}>}}"] = string.Empty;
                textMap[$"{{<tDidascalia{n}>}}"] = string.Empty;
                textMap[$"{{<Foto{n}>}}"] = string.Empty;
            }
        }

        var main = doc.MainDocumentPart ?? throw new InvalidOperationException("MainDocumentPart assente.");
        ReplaceTextInPart(main.Document, textMap);
        foreach (var header in main.HeaderParts)
            ReplaceTextInPart(header.Header, textMap);
        foreach (var footer in main.FooterParts)
            ReplaceTextInPart(footer.Footer, textMap);

        for (var slot = 0; slot < page.SlotPhotos.Count; slot++)
        {
            var photo = page.SlotPhotos[slot];
            if (!ReplaceDidascaliaFormatted(
                    main,
                    slot + 1,
                    photo.Data.Tipo,
                    photo.Data.Descrizione))
            {
                // Template senza {<tDidascaliaN>} (es. FFI legacy): inserisci dopo lo slot foto.
                InsertDidascaliaNearFotoSlot(
                    main,
                    slot + 1,
                    photo.Data.Tipo,
                    photo.Data.Descrizione);
            }
        }

        var logoPath = AppPaths.ResolveLogoPath(settings.HeaderImagePath);

        if (page.IsMisurazioni)
        {
            if (main.Document.Body is not null)
            {
                ClearBodyContentKeepSectPr(main.Document.Body);
                ApplyFascicoloHeader(main, settings, logoPath);
                EnsureFascicoloBodyLetterhead(main, settings, logoPath);
                AppendMisurazioniBody(main.Document.Body, project.Misurazioni ?? new MisurazioniDati());
                NormalizeBodyFonts(main.Document.Body);
            }

            main.Document.Save();
            return;
        }

        if (page.StandaloneNoFascicoloHeader)
        {
            var v = project.Verbale ?? new VerbaleDati();
            // Evita «di: del/i seguente…» su template misti vecchi/nuovi.
            ReplaceTextEverywhere(main, "di: del/i seguente/i oggetti/armi", "del/i seguente/i oggetti/armi");
            ReplaceTextEverywhere(main, "di:del/i seguente/i oggetti/armi", "del/i seguente/i oggetti/armi");
            if (main.Document.Body is not null)
            {
                ExpandListPlaceholder(
                    main.Document.Body,
                    "{<tElencoDanni>}",
                    FormatElencoNumbered(ParseElencoLines(v.ElencoDanni)));
                ExpandListPlaceholder(
                    main.Document.Body,
                    "{<tElencoFile>}",
                    FormatElencoNumbered(ParseElencoLines(v.ElencoFile)));
                ExpandListPlaceholder(
                    main.Document.Body,
                    "{<tElencoOggettiSequestro>}",
                    BuildElencoOggettiSequestro(v));
                EnsureFirmeOperantiSequestro(main.Document.Body, project, settings);
                CleanupVerbaleArtifacts(main.Document.Body);
                ApplyVerbaleBodyFormatting(main.Document.Body, project, settings, v);
                // Dopo bold/elenchi/firme: unifica font e corpo a Times New Roman 11 pt.
                NormalizeBodyFonts(main.Document.Body);
            }

            // Verbali: niente header fascicolo (evita logo doppio). Solo emblema nel corpo.
            ReplaceTextEverywhere(main, "{<HeaderLogo>}", string.Empty);
            ClearHeaderParts(main);
            UniformVerbaleBodyLogo(main, logoPath);
        }
        else
        {
            // Fascicolo: logo+caserma nell'header (ogni pagina). Corpo = solo strip del template.
            ApplyFascicoloHeader(main, settings, logoPath);
            EnsureFascicoloBodyLetterhead(main, settings, logoPath);
            CenterFascicoloLeadingTitles(main.Document?.Body);
        }

        // Dimensioni uniformi in base al layout scelto (1/2/3→4/4), non al n. foto sulla singola pagina.
        var layout = page.PhotoLayoutSlots is 1 or 2 or 4
            ? page.PhotoLayoutSlots
            : page.SlotPhotos.Count switch { >= 3 => 4, 2 => 2, _ => 1 };
        // Riquadri uniformi (stessa misura per tutte le foto del fascicolo).
        var widthCm = layout switch
        {
            4 => 8.0,
            2 => 9.0,
            _ => 15.0
        };
        var heightCm = layout switch
        {
            4 => 6.0,
            2 => 11.5,
            _ => 17.0
        };
        var widths = CxFromCm(widthCm);
        var heights = CyFromCm(heightCm);

        for (var slot = 0; slot < page.SlotPhotos.Count; slot++)
        {
            var n = slot + 1;
            var photo = page.SlotPhotos[slot];
            var bytes = ImageHelper.LoadForDocumentSlot(
                photo.Path, photo.Data.RotationDegrees, widthCm, heightCm, dpi: 200, coverFill: true);
            var tempImg = Path.Combine(Path.GetTempPath(), $"pc_img_{Guid.NewGuid():N}.jpg");
            File.WriteAllBytes(tempImg, bytes);
            try
            {
                ReplaceImagePlaceholder(main, $"{{<Foto{n}>}}", tempImg, n, widths, heights, inHeader: false);
            }
            finally
            {
                try
                {
                    File.Delete(tempImg);
                }
                catch
                {
                    /* ignore */
                }
            }
        }

        // Rimuove eventuali slot template oltre le foto (testo + riga tabella "Effige").
        for (var n = page.SlotPhotos.Count + 1; n <= 4; n++)
        {
            ReplaceTextEverywhere(main, $"{{<Foto{n}>}}", string.Empty);
            ReplaceTextEverywhere(main, $"{{<tNrFoto{n}>}}", string.Empty);
            ReplaceTextEverywhere(main, $"{{<tDidascalia{n}>}}", string.Empty);
            RemoveEmptyPhotoSlot(main, n);
        }

        main.Document.Save();
    }

    /// <summary>
    /// Elimina righe/paragrafi che contengono ancora placeholder dello slot N (moduli vuoti).
    /// </summary>
    private static void RemoveEmptyPhotoSlot(MainDocumentPart main, int slotNumber)
    {
        if (main.Document.Body is null)
            return;

        var markers = new[]
        {
            "{<Foto" + slotNumber + ">}",
            "{<tNrFoto" + slotNumber + ">}",
            "{<tDidascalia" + slotNumber + ">}"
        };

        bool HasMarker(string text) =>
            markers.Any(m => text.Contains(m, StringComparison.Ordinal));

        foreach (var table in main.Document.Body.Descendants<Table>().ToList())
        {
            foreach (var row in table.Elements<TableRow>().ToList())
            {
                var text = string.Concat(row.Descendants<Text>().Select(t => t.Text));
                if (HasMarker(text) && !row.Descendants<Drawing>().Any())
                    row.Remove();
            }

            if (!table.Elements<TableRow>().Any())
                table.Remove();
        }

        foreach (var paragraph in main.Document.Body.Elements<Paragraph>().ToList())
        {
            var text = string.Concat(paragraph.Descendants<Text>().Select(t => t.Text));
            if (HasMarker(text) && !paragraph.Descendants<Drawing>().Any())
                paragraph.Remove();
        }
    }

    /// <summary>
    /// Sostituisce {&lt;tDidascaliaN&gt;} con titolo in grassetto + eventuale testo didascalia.
    /// </summary>
    /// <returns>true se il placeholder era presente (anche se titolo/testo vuoti).</returns>
    private static bool ReplaceDidascaliaFormatted(
        MainDocumentPart main,
        int slotNumber,
        string? tipo,
        string? descrizione)
    {
        if (main.Document.Body is null)
            return false;

        var placeholder = "{<tDidascalia" + slotNumber + ">}";
        var title = string.IsNullOrWhiteSpace(tipo) ? string.Empty : tipo.Trim();
        var body = string.IsNullOrWhiteSpace(descrizione) ? string.Empty : descrizione.Trim();

        foreach (var paragraph in main.Document.Body.Descendants<Paragraph>().ToList())
        {
            var texts = paragraph.Descendants<Text>().ToList();
            if (texts.Count == 0)
                continue;

            var full = string.Concat(texts.Select(t => t.Text));
            var idx = full.IndexOf(placeholder, StringComparison.Ordinal);
            if (idx < 0)
                continue;

            var before = full[..idx];
            var after = full[(idx + placeholder.Length)..];

            var pPr = paragraph.ParagraphProperties?.CloneNode(true);
            paragraph.RemoveAllChildren();
            if (pPr is not null)
                paragraph.AppendChild(pPr);

            if (!string.IsNullOrEmpty(before))
                paragraph.AppendChild(new Run(new Text(before)));

            AppendDidascaliaRuns(paragraph, title, body);

            if (string.IsNullOrEmpty(title) && string.IsNullOrEmpty(body))
                paragraph.AppendChild(new Run(new Text(string.Empty)));

            if (!string.IsNullOrEmpty(after))
                paragraph.AppendChild(new Run(new Text(after)));

            return true;
        }

        // Placeholder assente (template senza didascalia).
        return false;
    }

    /// <summary>
    /// Se manca {&lt;tDidascaliaN&gt;}, inserisce un paragrafo didascalia subito dopo {&lt;FotoN&gt;}.
    /// </summary>
    private static void InsertDidascaliaNearFotoSlot(
        MainDocumentPart main,
        int slotNumber,
        string? tipo,
        string? descrizione)
    {
        if (main.Document.Body is null)
            return;

        var title = string.IsNullOrWhiteSpace(tipo) ? string.Empty : tipo.Trim();
        var body = string.IsNullOrWhiteSpace(descrizione) ? string.Empty : descrizione.Trim();
        if (string.IsNullOrEmpty(title) && string.IsNullOrEmpty(body))
            return;

        var fotoMarker = "{<Foto" + slotNumber + ">}";
        foreach (var paragraph in main.Document.Body.Descendants<Paragraph>().ToList())
        {
            var full = string.Concat(paragraph.Descendants<Text>().Select(t => t.Text));
            if (!full.Contains(fotoMarker, StringComparison.Ordinal))
                continue;

            var caption = new Paragraph(
                new ParagraphProperties(
                    new SpacingBetweenLines { Before = "400", After = "100", Line = "276", LineRule = LineSpacingRuleValues.Auto },
                    new Justification { Val = JustificationValues.Center }));
            AppendDidascaliaRuns(caption, title, body);
            paragraph.InsertAfterSelf(caption);
            return;
        }
    }

    private static void AppendDidascaliaRuns(Paragraph paragraph, string title, string body)
    {
        if (!string.IsNullOrEmpty(title))
        {
            paragraph.AppendChild(new Run(
                new RunProperties(new Bold(), new BoldComplexScript()),
                new Text(title) { Space = SpaceProcessingModeValues.Preserve }));
        }

        if (!string.IsNullOrEmpty(body))
        {
            if (!string.IsNullOrEmpty(title))
                paragraph.AppendChild(new Run(new Break()));
            paragraph.AppendChild(new Run(
                new Text(body) { Space = SpaceProcessingModeValues.Preserve }));
        }
    }

    private static void ReplaceTextEverywhere(MainDocumentPart main, string placeholder, string value)
    {
        var map = new Dictionary<string, string> { [placeholder] = value };
        ReplaceTextInPart(main.Document, map);
        foreach (var header in main.HeaderParts)
            ReplaceTextInPart(header.Header, map);
        foreach (var footer in main.FooterParts)
            ReplaceTextInPart(footer.Footer, map);
    }

    private static void ReplaceTextInPart(OpenXmlElement root, IReadOnlyDictionary<string, string> map)
    {
        foreach (var paragraph in root.Descendants<Paragraph>().ToList())
            ReplaceInParagraph(paragraph, map);
    }

    private static void ReplaceInParagraph(Paragraph paragraph, IReadOnlyDictionary<string, string> map)
    {
        var texts = paragraph.Descendants<Text>().ToList();
        if (texts.Count == 0)
            return;

        var full = string.Concat(texts.Select(t => t.Text));
        if (string.IsNullOrEmpty(full))
            return;

        var replaced = full;
        foreach (var (key, value) in map)
        {
            if (replaced.Contains(key, StringComparison.Ordinal))
                replaced = replaced.Replace(key, value ?? string.Empty, StringComparison.Ordinal);
        }

        if (replaced == full)
            return;

        texts[0].Text = replaced;
        if (replaced.Length > 0 && (replaced[0] == ' ' || replaced[^1] == ' '))
            texts[0].Space = SpaceProcessingModeValues.Preserve;

        for (var i = 1; i < texts.Count; i++)
            texts[i].Text = string.Empty;
    }

    private static void ReplaceImagePlaceholder(
        MainDocumentPart main,
        string placeholder,
        string imagePath,
        int hintId,
        long cx,
        long cy,
        bool inHeader)
    {
        var imageType = GetImagePartType(imagePath);

        if (inHeader)
        {
            foreach (var header in main.HeaderParts)
            {
                if (TryReplaceImageInRoot(header.Header, placeholder, () =>
                    {
                        // Store under MainDocumentPart (word/media/...) then relate from header.
                        // HeaderPart.AddImagePart can place the file at package-root /media/.
                        var part = main.AddImagePart(imageType);
                        using (var stream = File.OpenRead(imagePath))
                            part.FeedData(stream);
                        return header.CreateRelationshipToPart(part);
                    }, hintId, cx, cy))
                {
                    return;
                }
            }

            return;
        }

        TryReplaceImageInRoot(main.Document.Body!, placeholder, () =>
        {
            var part = main.AddImagePart(imageType);
            using var stream = File.OpenRead(imagePath);
            part.FeedData(stream);
            return main.GetIdOfPart(part);
        }, hintId, cx, cy);
    }

    private static bool TryReplaceImageInRoot(
        OpenXmlElement searchRoot,
        string placeholder,
        Func<string> addImageAndGetRelId,
        int hintId,
        long cx,
        long cy)
    {
        foreach (var paragraph in searchRoot.Descendants<Paragraph>().ToList())
        {
            var texts = paragraph.Descendants<Text>().ToList();
            if (texts.Count == 0)
                continue;

            var full = string.Concat(texts.Select(t => t.Text));
            var idx = full.IndexOf(placeholder, StringComparison.Ordinal);
            if (idx < 0)
                continue;

            var before = full[..idx];
            var after = full[(idx + placeholder.Length)..];
            texts[0].Text = before;
            for (var i = 1; i < texts.Count; i++)
                texts[i].Text = string.Empty;

            var relId = addImageAndGetRelId();
            var run = new Run(CreateImageElement(relId, $"img{hintId}", cx, cy));
            var lastRun = paragraph.Elements<Run>().LastOrDefault();
            if (lastRun is null)
                paragraph.AppendChild(run);
            else
                lastRun.InsertAfterSelf(run);

            if (!string.IsNullOrEmpty(after))
                run.InsertAfterSelf(new Run(new Text(after)));

            return true;
        }

        return false;
    }

    private static PartTypeInfo GetImagePartType(string imagePath)
    {
        var ext = Path.GetExtension(imagePath).ToLowerInvariant();
        return ext switch
        {
            ".png" => ImagePartType.Png,
            ".gif" => ImagePartType.Gif,
            ".bmp" => ImagePartType.Bmp,
            ".tif" or ".tiff" => ImagePartType.Tiff,
            _ => ImagePartType.Jpeg
        };
    }

    private static (long Cx, long Cy) LogoExtents(string logoPath, double maxCm)
    {
        var max = CxFromCm(maxCm);
        try
        {
            using var stream = File.OpenRead(logoPath);
            var decoder = System.Windows.Media.Imaging.BitmapDecoder.Create(
                stream,
                System.Windows.Media.Imaging.BitmapCreateOptions.DelayCreation,
                System.Windows.Media.Imaging.BitmapCacheOption.None);
            var frame = decoder.Frames[0];
            var pxW = Math.Max(1, frame.PixelWidth);
            var pxH = Math.Max(1, frame.PixelHeight);
            if (pxW >= pxH)
            {
                var cx = max;
                var cy = (long)(max * ((double)pxH / pxW));
                return (cx, Math.Max(cy, 1));
            }

            var cyTall = max;
            var cxTall = (long)(max * ((double)pxW / pxH));
            return (Math.Max(cxTall, 1), cyTall);
        }
        catch
        {
            return (max, max);
        }
    }

    private static Drawing CreateImageElement(string relationshipId, string name, long cx, long cy)
    {
        return new Drawing(
            new DW.Inline(
                new DW.Extent { Cx = cx, Cy = cy },
                new DW.EffectExtent { LeftEdge = 0L, TopEdge = 0L, RightEdge = 0L, BottomEdge = 0L },
                new DW.DocProperties { Id = (UInt32Value)(uint)Math.Max(1, Math.Abs(name.GetHashCode()) % 100000), Name = name },
                new DW.NonVisualGraphicFrameDrawingProperties(
                    new A.GraphicFrameLocks { NoChangeAspect = false }),
                new A.Graphic(
                    new A.GraphicData(
                        new PIC.Picture(
                            new PIC.NonVisualPictureProperties(
                                new PIC.NonVisualDrawingProperties { Id = 0U, Name = name + ".jpg" },
                                new PIC.NonVisualPictureDrawingProperties()),
                            new PIC.BlipFill(
                                new A.Blip
                                {
                                    Embed = relationshipId,
                                    CompressionState = A.BlipCompressionValues.Print
                                },
                                new A.Stretch(new A.FillRectangle())),
                            new PIC.ShapeProperties(
                                new A.Transform2D(
                                    new A.Offset { X = 0L, Y = 0L },
                                    new A.Extents { Cx = cx, Cy = cy }),
                                new A.PresetGeometry(new A.AdjustValueList())
                                {
                                    Preset = A.ShapeTypeValues.Rectangle
                                }))
                    )
                    {
                        Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture"
                    })
            )
            {
                DistanceFromTop = 0U,
                DistanceFromBottom = 0U,
                DistanceFromLeft = 0U,
                DistanceFromRight = 0U
            });
    }

    private static string FormatOperanti(string? a, string? b)
    {
        var parts = new[] { a, b }
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s!.Trim())
            .ToArray();
        return parts.Length == 0 ? string.Empty : string.Join(" - ", parts);
    }

    private static long CxFromCm(double cm) => (long)(cm / 2.54 * 914400);
    private static long CyFromCm(double cm) => (long)(cm / 2.54 * 914400);

    private static string SanitizeFileName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return string.IsNullOrWhiteSpace(name) ? "Fascicolo" : name.Trim();
    }

    private static void ClearBodyContentKeepSectPr(Body body)
    {
        foreach (var child in body.Elements().ToList())
        {
            if (child is SectionProperties)
                continue;
            child.Remove();
        }
    }

    /// <summary>
    /// Corpo pagina rilievo misure: punti A/B/C/D × indice, TE, A–B, A–TE, B–TE, PPU, carreggiata.
    /// Metri vuoti → riga sottolineata da compilare a mano.
    /// </summary>
    private static void AppendMisurazioniBody(Body body, MisurazioniDati m)
    {
        var sect = body.Elements<SectionProperties>().LastOrDefault();

        void Add(OpenXmlElement el)
        {
            if (sect is null)
                body.AppendChild(el);
            else
                body.InsertBefore(el, sect);
        }

        static string MetriOBlank(string? raw) =>
            FotoCrash.App.ViewModels.MisurazioniViewModel.FormatMetriMt(raw);

        static Paragraph Line(string text, bool bold = false, JustificationValues? jc = null, string after = "120")
        {
            var rPr = new RunProperties(
                new RunFonts { Ascii = "Times New Roman", HighAnsi = "Times New Roman" },
                new FontSize { Val = "22" },
                new FontSizeComplexScript { Val = "22" });
            if (bold)
            {
                rPr.AppendChild(new Bold());
                rPr.AppendChild(new BoldComplexScript());
            }

            var pPr = new ParagraphProperties(
                new SpacingBetweenLines { After = after, Line = "276", LineRule = LineSpacingRuleValues.Auto });
            if (jc is not null)
                pPr.Justification = new Justification { Val = jc.Value };

            return new Paragraph(
                pPr,
                new Run(rPr, new Text(text) { Space = SpaceProcessingModeValues.Preserve }));
        }

        Add(Line("RILIEVO MISURE", bold: true, jc: JustificationValues.Center, after: "160"));
        Add(Line("LEGENDA", bold: true, after: "80"));
        Add(Line("A, B, C, D = punti di riferimento (con indice, es. A1, B2)", after: "40"));
        if (m.TracceEmatiche)
        {
            Add(Line($"{MisurazioniDati.TeLabel} = {MisurazioniDati.TeDescrizione}", after: "40"));
            Add(Line("A – TE / B – TE = distanza dal punto A/B alle tracce ematiche", after: "40"));
        }

        Add(Line("A – B = distanza tra i punti A e B", after: "40"));
        Add(Line("PPU = presunto punto d'urto", after: "40"));
        Add(Line("PS(A) / PS(B) = posizione statica veicolo A / veicolo B", after: "40"));
        Add(Line("PPU – PS(A) / PPU – PS(B) = distanza dal PPU alla posizione statica del veicolo", after: "200"));

        // A1…An, B1…Bn, C1…Cn, D1…Dn con valori mt dal modulo (decimali).
        void AddSerie(char lettera, int finoA, IReadOnlyList<string>? metri)
        {
            var n = Math.Clamp(finoA, 1, 20);
            for (var i = 1; i <= n; i++)
            {
                var val = metri is not null && i - 1 < metri.Count ? metri[i - 1] : null;
                Add(Line($"{lettera}{i}  =  {MetriOBlank(val)}", after: "120"));
            }
        }

        AddSerie('A', m.A, m.MetriA);
        AddSerie('B', m.B, m.MetriB);
        AddSerie('C', m.C, m.MetriC);
        AddSerie('D', m.D, m.MetriD);
        Add(Line(string.Empty, after: "80"));

        Add(Line($"A – B  =  {MetriOBlank(m.AbMetri)}", after: "160"));
        if (m.TracceEmatiche)
        {
            Add(Line($"A – TE  =  {MetriOBlank(m.ATeMetri)}", after: "160"));
            Add(Line($"B – TE  =  {MetriOBlank(m.BTeMetri)}", after: "160"));
        }
        else
        {
            Add(Line("Tracce ematiche (TE): no", after: "160"));
        }

        Add(Line($"PPU – PS(A)  =  {MetriOBlank(m.PpuAMetri)}", after: "160"));
        Add(Line($"PPU – PS(B)  =  {MetriOBlank(m.PpuBMetri)}", after: "240"));

        var tipo = string.IsNullOrWhiteSpace(m.CarreggiataTipo)
            ? MisurazioniDati.CarreggiataBanchina
            : m.CarreggiataTipo.Trim();
        Add(Line($"{tipo} su {m.EtichettaCarreggiataSu}  =  {MetriOBlank(m.CarreggiataMetri)}", after: "200"));

        if (m.SegniFrenataScarrocciamento)
        {
            Add(Line(
                $"Segni di frenata/scarrocciamento  =  {MetriOBlank(m.FrenataScarrocciamentoMetri)}",
                after: "200"));
        }
        else
        {
            Add(Line("Segni di frenata/scarrocciamento: no", after: "200"));
        }

        Add(Line(
            "Nota: le misure vuote («________ mt») vanno integrate a mano; i decimali sono in formato 0,00 mt.",
            after: "80"));
    }

    /// <summary>Inserisce un nodo subito prima del sectPr finale del body (se presente).</summary>
    private static void InsertBeforeFinalSectPr(Body body, OpenXmlElement element)
    {
        var finalSect = body.Elements<SectionProperties>().LastOrDefault();
        if (finalSect is null)
            body.AppendChild(element);
        else
            body.InsertBefore(element, finalSect);
    }

    /// <summary>
    /// Rimuove sectPr e paragrafi vuoti finali dal doc temporaneo: evitano pagine bianche con AltChunk.
    /// Opzionale: prepende un unico page-break nel chunk (niente break orfano nel master).
    /// </summary>
    private static void PrepareTempDocumentForAltChunk(string docxPath, bool prependPageBreak = false)
    {
        using var doc = WordprocessingDocument.Open(docxPath, true);
        var body = doc.MainDocumentPart?.Document?.Body;
        if (body is null)
            return;

        foreach (var sect in body.Elements<SectionProperties>().ToList())
            sect.Remove();

        foreach (var paragraph in body.Elements<Paragraph>().ToList())
            paragraph.ParagraphProperties?.GetFirstChild<SectionProperties>()?.Remove();

        // Togli coda di paragrafi vuoti (spesso lasciano un foglio bianco).
        while (true)
        {
            var last = body.Elements().LastOrDefault();
            if (last is not Paragraph p)
                break;

            var hasDrawing = p.Descendants<Drawing>().Any()
                             || p.Descendants().Any(e => e.LocalName is "pict" or "object");
            var text = string.Concat(p.Descendants<Text>().Select(t => t.Text)).Trim();
            if (hasDrawing || !string.IsNullOrEmpty(text))
                break;

            p.Remove();
        }

        // Togli anche vuoti in testa (oltre al logo).
        while (true)
        {
            var first = body.Elements().FirstOrDefault();
            if (first is not Paragraph p)
                break;
            var hasDrawing = p.Descendants<Drawing>().Any()
                             || p.Descendants().Any(e => e.LocalName is "pict" or "object");
            var text = string.Concat(p.Descendants<Text>().Select(t => t.Text)).Trim();
            var hasBreak = p.Descendants<Break>().Any();
            if (hasDrawing || hasBreak || !string.IsNullOrEmpty(text))
                break;
            p.Remove();
        }

        if (prependPageBreak)
        {
            var first = body.Elements().FirstOrDefault();
            var br = new Paragraph(new Run(new Break { Type = BreakValues.Page }));
            if (first is null)
                body.AppendChild(br);
            else
                first.InsertBeforeSelf(br);
        }

        doc.MainDocumentPart!.Document.Save();
    }

    /// <summary>
    /// Chiude la sezione fascicolo e apre una sezione verbale senza header logo/caserma.
    /// Il salto sezione è agganciato all'ultimo paragrafo di contenuto (niente para vuoto → niente pagina bianca).
    /// </summary>
    /// <returns>Id relationship dell'header vuoto (sezione verbale).</returns>
    private static string AppendSectionBreakWithoutHeaders(MainDocumentPart main, Body body)
    {
        var emptyHeader = main.AddNewPart<HeaderPart>();
        emptyHeader.Header = new Header(new Paragraph(new Run()));
        emptyHeader.Header.Save();
        var emptyHeaderId = main.GetIdOfPart(emptyHeader);

        var emptyFooter = main.AddNewPart<FooterPart>();
        emptyFooter.Footer = new Footer(new Paragraph(new Run()));
        emptyFooter.Footer.Save();
        var emptyFooterId = main.GetIdOfPart(emptyFooter);

        var finalSect = body.Elements<SectionProperties>().LastOrDefault();
        if (finalSect is null)
        {
            body.AppendChild(new Paragraph(new ParagraphProperties(
                new SectionProperties(
                    new SectionType { Val = SectionMarkValues.NextPage },
                    new HeaderReference { Type = HeaderFooterValues.Default, Id = emptyHeaderId },
                    new FooterReference { Type = HeaderFooterValues.Default, Id = emptyFooterId }))));
            return emptyHeaderId;
        }

        // Chiude la sezione fascicolo sull'ultimo blocco reale (non un paragrafo vuoto).
        var closing = (SectionProperties)finalSect.CloneNode(true);
        var sectType = closing.GetFirstChild<SectionType>();
        if (sectType is null)
            closing.PrependChild(new SectionType { Val = SectionMarkValues.NextPage });
        else
            sectType.Val = SectionMarkValues.NextPage;

        var anchor = body.Elements()
            .LastOrDefault(e => e != finalSect && e is Paragraph or Table or AltChunk);
        if (anchor is Paragraph pAnchor)
        {
            var pPr = pAnchor.ParagraphProperties ??= new ParagraphProperties();
            pPr.GetFirstChild<SectionProperties>()?.Remove();
            pPr.AppendChild(closing);
        }
        else if (anchor is not null)
        {
            anchor.InsertAfterSelf(new Paragraph(new ParagraphProperties(closing)));
        }
        else
        {
            body.InsertBefore(new Paragraph(new ParagraphProperties(closing)), finalSect);
        }

        // sectPr finale = sezione verbali, senza logo/caserma fascicolo.
        foreach (var href in finalSect.Elements<HeaderReference>().ToList())
            href.Remove();
        foreach (var fref in finalSect.Elements<FooterReference>().ToList())
            fref.Remove();
        finalSect.PrependChild(new HeaderReference { Type = HeaderFooterValues.Default, Id = emptyHeaderId });
        finalSect.PrependChild(new FooterReference { Type = HeaderFooterValues.Default, Id = emptyFooterId });
        finalSect.GetFirstChild<TitlePage>()?.Remove();
        finalSect.GetFirstChild<SectionType>()?.Remove();
        return emptyHeaderId;
    }

    private static void ClearHeaderParts(MainDocumentPart main)
    {
        foreach (var header in main.HeaderParts)
        {
            header.Header = new Header(new Paragraph(new Run()));
            header.Header.Save();
        }
    }

    /// <summary>
    /// Header fascicolo ripetuto su ogni pagina: logo + caserma + numero pagina.
    /// </summary>
    private static void ApplyFascicoloHeader(MainDocumentPart main, AppSettings settings, string? logoPath)
    {
        if (main.Document?.Body is null)
            return;

        var headerPart = main.HeaderParts.FirstOrDefault();
        if (headerPart is null)
        {
            headerPart = main.AddNewPart<HeaderPart>();
            var sect = main.Document.Body.Elements<SectionProperties>().LastOrDefault();
            if (sect is null)
            {
                sect = new SectionProperties();
                main.Document.Body.AppendChild(sect);
            }

            foreach (var old in sect.Elements<HeaderReference>().ToList())
                old.Remove();
            sect.PrependChild(new HeaderReference
            {
                Type = HeaderFooterValues.Default,
                Id = main.GetIdOfPart(headerPart)
            });
            sect.GetFirstChild<TitlePage>()?.Remove();
        }

        // Stessa header su tutte le pagine (niente First Page diversa).
        foreach (var sect in main.Document.Body.Descendants<SectionProperties>())
            sect.GetFirstChild<TitlePage>()?.Remove();

        var children = new List<OpenXmlElement>();

        if (!string.IsNullOrWhiteSpace(logoPath) && File.Exists(logoPath))
        {
            try
            {
                var (cx, cy) = LogoExtents(logoPath, maxCm: 2.2);
                // Media sotto MainDocumentPart; relationship dall'header (evita /media/ a root).
                var part = main.AddImagePart(GetImagePartType(logoPath));
                using (var stream = File.OpenRead(logoPath))
                    part.FeedData(stream);
                var relId = headerPart.CreateRelationshipToPart(part);
                children.Add(new Paragraph(
                    new ParagraphProperties(
                        new Justification { Val = JustificationValues.Center },
                        new SpacingBetweenLines { After = "60", Before = "0" }),
                    new Run(CreateImageElement(relId, "headerLogo", cx, cy))));
            }
            catch
            {
                /* logo header non critico */
            }
        }

        var firstSede = true;
        foreach (var raw in new[]
                 {
                     settings.TimbroLineareRiga1,
                     settings.TimbroLineareRiga2,
                     settings.TimbroLineareRiga3,
                     settings.TimbroLineareRiga4
                 })
        {
            var line = (raw ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(line))
                continue;

            var rPr = new RunProperties(
                new RunFonts { Ascii = "Times New Roman", HighAnsi = "Times New Roman" },
                new FontSize { Val = firstSede ? "20" : "16" },
                new FontSizeComplexScript { Val = firstSede ? "20" : "16" });
            if (firstSede)
                rPr.AppendChild(new Bold());

            children.Add(new Paragraph(
                new ParagraphProperties(
                    new Justification { Val = JustificationValues.Center },
                    new SpacingBetweenLines
                    {
                        After = firstSede ? "20" : "0",
                        Line = "220",
                        LineRule = LineSpacingRuleValues.Auto
                    }),
                new Run(rPr, new Text(line) { Space = SpaceProcessingModeValues.Preserve })));
            firstSede = false;
        }

        children.Add(new Paragraph(
            new ParagraphProperties(
                new Justification { Val = JustificationValues.Right },
                new SpacingBetweenLines { Before = "40", After = "0" }),
            new Run(new Text("Pagina ") { Space = SpaceProcessingModeValues.Preserve }),
            new Run(new FieldChar { FieldCharType = FieldCharValues.Begin }),
            new Run(new FieldCode(" PAGE ") { Space = SpaceProcessingModeValues.Preserve }),
            new Run(new FieldChar { FieldCharType = FieldCharValues.End })));

        headerPart.Header = new Header(children.ToArray());
        headerPart.Header.Save();

        ReplaceTextEverywhere(main, "{<HeaderLogo>}", string.Empty);
    }

    /// <summary>
    /// Ricollega le sezioni fascicolo all'header logo+caserma, lasciando vuoti gli header verbali.
    /// </summary>
    private static void EnsureFascicoloSectionsHaveHeader(
        MainDocumentPart main,
        AppSettings settings,
        ISet<string> verbaleEmptyHeaderIds)
    {
        if (main.Document?.Body is null)
            return;

        var logoPath = AppPaths.ResolveLogoPath(settings.HeaderImagePath);
        ApplyFascicoloHeader(main, settings, logoPath);
        var headerPart = main.HeaderParts.FirstOrDefault();
        if (headerPart is null)
            return;

        var fascicoloHeaderId = main.GetIdOfPart(headerPart);
        foreach (var sect in main.Document.Body.Descendants<SectionProperties>().ToList())
        {
            var current = sect.Elements<HeaderReference>()
                .FirstOrDefault(h => h.Type?.Value == HeaderFooterValues.Default);
            var currentId = current?.Id?.Value;
            if (!string.IsNullOrEmpty(currentId) && verbaleEmptyHeaderIds.Contains(currentId))
                continue;

            foreach (var href in sect.Elements<HeaderReference>().ToList())
                href.Remove();
            sect.PrependChild(new HeaderReference
            {
                Type = HeaderFooterValues.Default,
                Id = fascicoloHeaderId
            });
            sect.GetFirstChild<TitlePage>()?.Remove();
        }
    }

    /// <summary>
    /// Rimuove logo/caserma del template dal corpo: restano solo nell'header (niente doppioni).
    /// </summary>
    private static void EnsureFascicoloBodyLetterhead(
        MainDocumentPart main,
        AppSettings settings,
        string? logoPath)
    {
        if (main.Document?.Body is null)
            return;

        var body = main.Document.Body;

        // Togli logo/caserma/vuoti in testa dal template (logo+caserma sono nell'header).
        while (true)
        {
            var first = body.Elements().FirstOrDefault();
            if (first is not Paragraph p)
                break;

            var text = string.Concat(p.Descendants<Text>().Select(t => t.Text)).Trim();
            var hasDrawing = p.Descendants<Drawing>().Any()
                             || p.Descendants().Any(e => e.LocalName is "pict" or "object");
            var jc = p.ParagraphProperties?.Justification?.Val?.Value;

            if (hasDrawing && string.IsNullOrEmpty(text))
            {
                p.Remove();
                continue;
            }

            var looksLikeCaserma =
                !string.IsNullOrEmpty(text)
                && text.Length <= 80
                && !text.Contains("FASCICOLO", StringComparison.OrdinalIgnoreCase)
                && !text.StartsWith("LEGENDA", StringComparison.OrdinalIgnoreCase)
                && !text.StartsWith("Effige", StringComparison.OrdinalIgnoreCase)
                && !text.StartsWith("OGGETTO", StringComparison.OrdinalIgnoreCase)
                && !text.Contains('{');

            if (looksLikeCaserma
                && (jc == JustificationValues.Center
                    || jc == JustificationValues.Right
                    || jc is null))
            {
                p.Remove();
                continue;
            }

            if (string.IsNullOrEmpty(text) || jc == JustificationValues.Right)
            {
                p.Remove();
                continue;
            }

            break;
        }

        // Pagina misurazioni (corpo vuoto): serve almeno un paragrafo ancora.
        var sect = body.Elements<SectionProperties>().LastOrDefault();
        var hasContent = body.Elements().Any(e => e is Paragraph or Table);
        if (!hasContent)
        {
            var anchor = new Paragraph();
            if (sect is null)
                body.AppendChild(anchor);
            else
                body.InsertBefore(anchor, sect);
        }

        _ = settings;
        _ = logoPath;
    }

    /// <summary>
    /// Centra i titoli alti del fascicolo (FASCICOLO / LEGENDA / Effige) sotto logo e caserma.
    /// </summary>
    private static void CenterFascicoloLeadingTitles(Body? body)
    {
        if (body is null)
            return;

        foreach (var paragraph in body.Elements<Paragraph>().Take(16))
        {
            var text = string.Concat(paragraph.Descendants<Text>().Select(t => t.Text)).Trim();
            if (string.IsNullOrEmpty(text))
                continue;

            var isTitle =
                text.Contains("FASCICOLO FOTOGRAFICO", StringComparison.OrdinalIgnoreCase)
                || text.StartsWith("LEGENDA", StringComparison.OrdinalIgnoreCase)
                || text.StartsWith("Effige", StringComparison.OrdinalIgnoreCase);

            if (!isTitle)
                continue;

            var pPr = paragraph.ParagraphProperties ??= new ParagraphProperties();
            if (pPr.Justification is null)
                pPr.Justification = new Justification { Val = JustificationValues.Center };
            else
                pPr.Justification.Val = JustificationValues.Center;
        }
    }

    /// <summary>
    /// Sostituisce le immagini VML/embedded nel corpo del verbale con il logo impostazioni,
    /// uniformando dimensione (≈39×42.5 pt) e rimuovendo eventuali OLE legacy.
    /// </summary>
    private static void UniformVerbaleBodyLogo(MainDocumentPart main, string? logoPath)
    {
        try
        {
            if (main.Document?.Body is null)
                return;
            if (string.IsNullOrWhiteSpace(logoPath) || !File.Exists(logoPath))
                return;

            // Rimuove OLE Paintbrush (sequestro vecchio) che duplica/rompe l'emblema.
            foreach (var ole in main.Document.Body.Descendants()
                         .Where(e => e.LocalName == "OLEObject")
                         .ToList())
            {
                ole.Remove();
            }

            var imageType = GetImagePartType(logoPath);
            var newPart = main.AddImagePart(imageType);
            using (var stream = File.OpenRead(logoPath))
                newPart.FeedData(stream);
            var newId = main.GetIdOfPart(newPart);

            var oldIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var el in main.Document.Body.Descendants()
                         .Where(e => e.LocalName is "imagedata" or "blip"))
            {
                foreach (var attr in el.GetAttributes()
                             .Where(a => a.LocalName is "id" or "embed"))
                {
                    if (!string.IsNullOrWhiteSpace(attr.Value))
                        oldIds.Add(attr.Value!);
                    el.SetAttribute(new OpenXmlAttribute(attr.Prefix, attr.LocalName, attr.NamespaceUri, newId));
                }
            }

            // Uniforma dimensione emblema.
            foreach (var shape in main.Document.Body.Descendants()
                         .Where(e => e.LocalName == "shape"))
            {
                var styleAttr = shape.GetAttributes().FirstOrDefault(a => a.LocalName == "style");
                if (string.IsNullOrEmpty(styleAttr.Value))
                    continue;
                var style = System.Text.RegularExpressions.Regex.Replace(
                    styleAttr.Value!,
                    @"width\s*:\s*[\d.]+pt",
                    "width:39pt",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                style = System.Text.RegularExpressions.Regex.Replace(
                    style,
                    @"height\s*:\s*[\d.]+pt",
                    "height:42.5pt",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                shape.SetAttribute(new OpenXmlAttribute(styleAttr.Prefix, "style", styleAttr.NamespaceUri, style));
            }

            // Elimina vecchie ImagePart non più referenziate (tranne quella nuova).
            foreach (var id in oldIds)
            {
                if (string.Equals(id, newId, StringComparison.Ordinal))
                    continue;
                try
                {
                    var part = main.GetPartById(id);
                    if (part is ImagePart)
                        main.DeletePart(part);
                }
                catch
                {
                    /* rel già assente */
                }
            }
        }
        catch
        {
            /* logo verbale non critico: lascia template */
        }
    }

    /// <summary>
    /// Risolve un template relativo a Assets/Templates, con fallback Verbali/ e path piatto (legacy).
    /// </summary>
    private string ResolveTemplateFile(string relativeOrName)
    {
        var normalized = relativeOrName.Replace('/', Path.DirectorySeparatorChar);
        var direct = Path.Combine(_templatesDir, normalized);
        if (File.Exists(direct))
            return direct;

        var fileName = Path.GetFileName(normalized);
        var inVerbali = Path.Combine(_templatesDir, VerbaleCatalog.FolderName, fileName);
        if (File.Exists(inVerbali))
            return inVerbali;

        var flat = Path.Combine(_templatesDir, fileName);
        if (File.Exists(flat))
            return flat;

        throw new FileNotFoundException(
            $"Template non trovato: {relativeOrName} (cercato in Templates e Templates/{VerbaleCatalog.FolderName})",
            direct);
    }

    private sealed class PageSpec
    {
        public required string TemplateFile { get; init; }
        public required IReadOnlyList<(PhotoItemData Data, string Path)> SlotPhotos { get; init; }
        public int StartIndex { get; init; } = 1;
        public string? LegendaOverride { get; init; }
        public bool IncludeOperanti { get; init; }
        public bool StandaloneNoFascicoloHeader { get; init; }
        /// <summary>Pagina rilievo misure (fascicolo sinistri).</summary>
        public bool IsMisurazioni { get; init; }
        /// <summary>1/2/4: misura foto uniforme per il fascicolo (impostazione utente).</summary>
        public int PhotoLayoutSlots { get; init; }
    }
}
