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
                var chunkId = $"AltChunkId{altChunkId++}";
                var chunkPart = masterPart.AddAlternativeFormatImportPart(
                    AlternativeFormatImportPartType.WordprocessingML, chunkId);
                using (var fs = File.OpenRead(temps[i]))
                    chunkPart.FeedData(fs);

                if (pages[i].StandaloneNoFascicoloHeader)
                    AppendSectionBreakWithoutHeaders(masterPart, masterBody);
                else
                    masterBody.AppendChild(new Paragraph(new Run(new Break { Type = BreakValues.Page })));

                masterBody.AppendChild(new AltChunk { Id = chunkId });
            }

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
        var perPage = project.Kind == DocumentKind.Identificativo
            ? 1
            : project.FotoPerPagina is 1 or 2 or 4 ? project.FotoPerPagina : 1;

        if (project.Kind == DocumentKind.Descrittivo)
        {
            pages.Add(new PageSpec
            {
                TemplateFile = "FFD_Frontespizio.docx",
                SlotPhotos = Array.Empty<(PhotoItemData, string)>(),
                IncludeOperanti = true
            });

            // Pagine solo con foto reali: niente moduli Effige vuoti.
            // Se avanzano 3 foto con layout a 4, spezza in 2+1.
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
                    2 => "FFD_Fascicolo2IMGPag.docx",
                    _ => "FFD_Fascicolo1IMGPag.docx"
                };

                pages.Add(new PageSpec
                {
                    TemplateFile = template,
                    SlotPhotos = slice,
                    StartIndex = index + 1,
                    // Misura uniforme per tutto il fascicolo (impostazione "foto per pagina").
                    PhotoLayoutSlots = perPage
                });
                index += take;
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

            for (var i = 0; i < ordered.Count; i++)
            {
                pages.Add(new PageSpec
                {
                    TemplateFile = "FFI_Fascicolo1IMGPag.docx",
                    SlotPhotos = new[] { ordered[i] },
                    StartIndex = i + 1,
                    PhotoLayoutSlots = 1
                });
            }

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

        textMap["{<tPersonaNome>}"] = v.PersonaNome ?? string.Empty;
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
        textMap["{<tVerbalizzante>}"] = verbalizzante ?? string.Empty;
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

        // OGGETTO: solo il tipo/nome breve. Dettagli e descrizione vanno nell'elenco 1) 2) …
        var oggettoSequestro = SanitizeField(v.OggettoSequestro);
        var descrizioneSeq = SanitizeField(v.DescrizioneOggettoSequestro);

        var oraSequestro = string.IsNullOrWhiteSpace(v.OraSequestro) || IsPersonalizza(v.OraSequestro)
            ? (string.IsNullOrWhiteSpace(v.OraRelazione) ? v.OraIspezione : v.OraRelazione)
            : v.OraSequestro;
        var dataSeq = TryResolveSequestroDateParts(v, project);
        var isSopralluogo = IsSopralluogo(v.ModalitaRitrovo);
        var contesto = SanitizeField(v.ContestoProprietaSequestro);
        if (string.IsNullOrWhiteSpace(contesto))
            contesto = "nell'abitazione di proprietà di";

        textMap["{<tOggettoSequestro>}"] = oggettoSequestro;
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
        var nome = string.IsNullOrWhiteSpace(v.PersonaNome) ? "________" : v.PersonaNome.Trim();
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
        var op1 = string.IsNullOrWhiteSpace(project.Operante1) ? settings.Operante1 : project.Operante1;
        var op2 = string.IsNullOrWhiteSpace(project.Operante2) ? settings.Operante2 : project.Operante2;
        var operanti = string.IsNullOrWhiteSpace(op2)
            ? (op1 ?? string.Empty)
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
        var persona = !string.IsNullOrWhiteSpace(v.PersonaSequestro)
            ? v.PersonaSequestro.Trim()
            : !string.IsNullOrWhiteSpace(v.PersonaNome)
                ? v.PersonaNome.Trim()
                : "la persona in atti";
        var dettaglio = SanitizeField(v.LuogoRitrovo);
        var oggetto = SanitizeField(v.OggettoSequestro);
        if (string.IsNullOrWhiteSpace(oggetto))
            oggetto = "gli oggetti sopra descritti";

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
                $"a seguito di sopralluogo/ispezione, ove veniva rinvenuto {oggetto} {contesto} {persona}{dove}, " +
                $"procedevamo al sequestro penale degli oggetti sopra descritti.";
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
            $"procedevamo al sequestro penale degli oggetti sopra descritti.";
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
            SetParagraphPlainText(paragraph, items[0]);
            OpenXmlElement insertAfter = paragraph;
            for (var i = 1; i < items.Count; i++)
            {
                var clone = (Paragraph)paragraph.CloneNode(true);
                ClearParagraphNumbering(clone);
                SetParagraphPlainText(clone, items[i]);
                insertAfter.InsertAfterSelf(clone);
                insertAfter = clone;
            }

            return;
        }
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

    private static void NormalizeBodyFonts(OpenXmlElement root, string fontName = "Times New Roman", int sizeHalfPoints = 22)
    {
        foreach (var run in root.Descendants<Run>())
        {
            var rPr = run.RunProperties ??= new RunProperties();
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
                rPr.AppendChild(new FontSize { Val = sizeHalfPoints.ToString() });
            else
                sz.Val = sizeHalfPoints.ToString();

            var szCs = rPr.GetFirstChild<FontSizeComplexScript>();
            if (szCs is null)
                rPr.AppendChild(new FontSizeComplexScript { Val = sizeHalfPoints.ToString() });
            else
                szCs.Val = sizeHalfPoints.ToString();
        }

        // Titoli intestazione (prime righe spesso più grandi): lascia 12pt minimo coerente già impostato.
        foreach (var pPr in root.Descendants<ParagraphProperties>())
        {
            var rPr = pPr.GetFirstChild<ParagraphMarkRunProperties>();
            if (rPr is null) continue;
            var fonts = rPr.GetFirstChild<RunFonts>();
            if (fonts is not null
                && !string.Equals(fonts.Ascii?.Value, "Wingdings", StringComparison.OrdinalIgnoreCase))
            {
                fonts.Ascii = fontName;
                fonts.HighAnsi = fontName;
            }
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
                ? v.PersonaSequestro.Trim()
                : !string.IsNullOrWhiteSpace(v.PersonaNome)
                    ? v.PersonaNome.Trim()
                    : string.Empty;
            textMap["{<tPersonaNome>}"] = nomeSeq;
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
            ReplaceDidascaliaFormatted(
                main,
                slot + 1,
                photo.Data.Tipo,
                photo.Data.Descrizione);
        }

        if (page.StandaloneNoFascicoloHeader)
        {
            var v = project.Verbale ?? new VerbaleDati();
            if (main.Document.Body is not null)
            {
                ExpandListPlaceholder(main.Document.Body, "{<tElencoDanni>}", ParseElencoLines(v.ElencoDanni));
                ExpandListPlaceholder(main.Document.Body, "{<tElencoFile>}", ParseElencoLines(v.ElencoFile));
                ExpandListPlaceholder(
                    main.Document.Body,
                    "{<tElencoOggettiSequestro>}",
                    BuildElencoOggettiSequestro(v));
                NormalizeBodyFonts(main.Document.Body);
            }

            // Nessun logo/header fascicolo sul verbale: resta solo l'intestazione propria nel corpo.
            ReplaceTextEverywhere(main, "{<HeaderLogo>}", string.Empty);
            ClearHeaderParts(main);

            // Stesso emblema (settings/bundled) su tutti i verbali, al posto dei logo diversi nei template.
            var verbaleLogo = AppPaths.ResolveLogoPath(settings.HeaderImagePath);
            UniformVerbaleBodyLogo(main, verbaleLogo);
        }
        else
        {
            var logoPath = AppPaths.ResolveLogoPath(settings.HeaderImagePath);
            if (!string.IsNullOrWhiteSpace(logoPath) && File.Exists(logoPath))
            {
                // Templates place {<HeaderLogo>} ABOVE the title lines. The only existing
                // header media is a decorative rule (width≈160pt, height≈1.5pt) — never
                // reuse that frame for the logo or it appears squashed under the text.
                var (logoCx, logoCy) = LogoExtents(logoPath, maxCm: 2.8);
                ReplaceImagePlaceholder(main, "{<HeaderLogo>}", logoPath, 0, logoCx, logoCy, inHeader: true);
            }
            else
            {
                ReplaceTextEverywhere(main, "{<HeaderLogo>}", string.Empty);
            }
        }

        // Dimensioni uniformi in base al layout scelto (1/2/4), non al n. foto sulla singola pagina.
        var layout = page.PhotoLayoutSlots is 1 or 2 or 4
            ? page.PhotoLayoutSlots
            : page.SlotPhotos.Count switch { 4 => 4, 2 => 2, _ => 1 };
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
    private static void ReplaceDidascaliaFormatted(
        MainDocumentPart main,
        int slotNumber,
        string? tipo,
        string? descrizione)
    {
        if (main.Document.Body is null)
            return;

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

            if (string.IsNullOrEmpty(title) && string.IsNullOrEmpty(body))
                paragraph.AppendChild(new Run(new Text(string.Empty)));

            if (!string.IsNullOrEmpty(after))
                paragraph.AppendChild(new Run(new Text(after)));

            return;
        }

        // Fallback: se lo split run impedisce il match, lascia testo semplice via replace.
        var plain = string.IsNullOrEmpty(title)
            ? body
            : string.IsNullOrEmpty(body) ? title : title + Environment.NewLine + body;
        ReplaceTextEverywhere(main, placeholder, plain);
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

    /// <summary>
    /// Chiude la sezione corrente (con header fascicolo) e apre una nuova sezione
    /// a pagina successiva senza intestazione/logo, così il verbale mostra solo la propria.
    /// </summary>
    private static void AppendSectionBreakWithoutHeaders(MainDocumentPart main, Body body)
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
            return;
        }

        // sectPr nel paragrafo: chiude la sezione fascicolo (mantiene i suoi header).
        var closing = (SectionProperties)finalSect.CloneNode(true);
        var sectType = closing.GetFirstChild<SectionType>();
        if (sectType is null)
            closing.PrependChild(new SectionType { Val = SectionMarkValues.NextPage });
        else
            sectType.Val = SectionMarkValues.NextPage;
        body.AppendChild(new Paragraph(new ParagraphProperties(closing)));

        // sectPr finale del body: sezione del verbale, senza logo/titoli fascicolo.
        foreach (var href in finalSect.Elements<HeaderReference>().ToList())
            href.Remove();
        foreach (var fref in finalSect.Elements<FooterReference>().ToList())
            fref.Remove();
        finalSect.PrependChild(new HeaderReference { Type = HeaderFooterValues.Default, Id = emptyHeaderId });
        finalSect.PrependChild(new FooterReference { Type = HeaderFooterValues.Default, Id = emptyFooterId });
        finalSect.GetFirstChild<TitlePage>()?.Remove();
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
        /// <summary>1/2/4: misura foto uniforme per il fascicolo (impostazione utente).</summary>
        public int PhotoLayoutSlots { get; init; }
    }
}
