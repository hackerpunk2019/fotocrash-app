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
        _templatesDir = templatesDir ?? AppPaths.TemplatesDirectory;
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
            var logoPath = AppPaths.ResolveLogoPath(settings.HeaderImagePath);
            foreach (var page in pages)
            {
                var temp = Path.Combine(Path.GetTempPath(), $"fc_{Guid.NewGuid():N}.docx");
                File.Copy(ResolveTemplateFile(page.TemplateFile), temp, overwrite: true);
                using (var doc = WordprocessingDocument.Open(temp, true))
                {
                    ApplySettingsAndProject(doc, project, settings, page);
                    doc.MainDocumentPart!.Document.Save();
                }

                if (!string.IsNullOrWhiteSpace(logoPath) && File.Exists(logoPath))
                    ReplacePackageMediaFiles(temp, logoPath);

                temps.Add(temp);
            }

            File.Copy(temps[0], outPath, overwrite: true);
            if (temps.Count == 1)
                return;

            using var master = WordprocessingDocument.Open(outPath, true);
            var masterBody = master.MainDocumentPart!.Document.Body!;
            var altChunkId = 1;

            for (var i = 1; i < temps.Count; i++)
            {
                var chunkId = $"AltChunkId{altChunkId++}";
                var chunkPart = master.MainDocumentPart.AddAlternativeFormatImportPart(
                    AlternativeFormatImportPartType.WordprocessingML, chunkId);
                using (var fs = File.OpenRead(temps[i]))
                    chunkPart.FeedData(fs);

                masterBody.AppendChild(new Paragraph(new Run(new Break { Type = BreakValues.Page })));
                masterBody.AppendChild(new AltChunk { Id = chunkId });
            }

            master.MainDocumentPart.Document.Save();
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
                SlotPhotos = Array.Empty<(PhotoItemData, string)>()
            });

            var template = perPage switch
            {
                2 => "FFD_Fascicolo2IMGPag.docx",
                4 => "FFD_Fascicolo4IMGPag.docx",
                _ => "FFD_Fascicolo1IMGPag.docx"
            };

            for (var i = 0; i < ordered.Count; i += perPage)
            {
                var slice = ordered.Skip(i).Take(perPage).ToList();
                pages.Add(new PageSpec
                {
                    TemplateFile = template,
                    SlotPhotos = slice,
                    StartIndex = i + 1
                });
            }
        }
        else
        {
            pages.Add(new PageSpec
            {
                TemplateFile = "FFI_Frontespizio.docx",
                SlotPhotos = Array.Empty<(PhotoItemData, string)>()
            });

            for (var i = 0; i < ordered.Count; i++)
            {
                pages.Add(new PageSpec
                {
                    TemplateFile = "FFI_Fascicolo1IMGPag.docx",
                    SlotPhotos = new[] { ordered[i] },
                    StartIndex = i + 1
                });
            }

            pages.Add(new PageSpec
            {
                TemplateFile = "FFI_Legenda.docx",
                SlotPhotos = Array.Empty<(PhotoItemData, string)>(),
                LegendaOverride = BuildLegenda(project, ordered)
            });

            if (project.InserisciVerbale)
            {
                pages.Add(new PageSpec
                {
                    TemplateFile = VerbaleCatalog.GetTemplateRelativePath(project.VerbaleTipo),
                    SlotPhotos = Array.Empty<(PhotoItemData, string)>()
                });
            }
        }

        return pages;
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
                var desc = string.IsNullOrWhiteSpace(p.Data.Descrizione)
                    ? Path.GetFileNameWithoutExtension(p.Data.FileName)
                    : p.Data.Descrizione;
                return $"{i + 1}. {desc}";
            }));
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
            ["{<tMilitare>}"] = operanti,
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

        for (var slot = 0; slot < 4; slot++)
        {
            var n = slot + 1;
            if (slot < page.SlotPhotos.Count)
            {
                var photo = page.SlotPhotos[slot];
                var nr = page.StartIndex + slot;
                textMap[$"{{<tNrFoto{n}>}}"] = nr.ToString();
                textMap[$"{{<tDidascalia{n}>}}"] = string.IsNullOrWhiteSpace(photo.Data.Descrizione)
                    ? string.Empty
                    : photo.Data.Descrizione;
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

        var logoPath = AppPaths.ResolveLogoPath(settings.HeaderImagePath);
        if (!string.IsNullOrWhiteSpace(logoPath) && File.Exists(logoPath))
        {
            // Prefer replacing the template header image part (reliable in Word).
            var replacedMedia = ReplaceExistingHeaderImages(main, logoPath);
            if (!replacedMedia)
            {
                ReplaceImagePlaceholder(main, "{<HeaderLogo>}", logoPath, 0, CxFromCm(2.8), CyFromCm(2.8),
                    inHeader: true);
            }
            else
            {
                ReplaceTextEverywhere(main, "{<HeaderLogo>}", string.Empty);
            }
        }
        else
        {
            ReplaceTextEverywhere(main, "{<HeaderLogo>}", string.Empty);
        }

        var widths = page.SlotPhotos.Count switch
        {
            4 => CxFromCm(7.5),
            2 => CxFromCm(8.5),
            _ => CxFromCm(14.0)
        };
        var heights = page.SlotPhotos.Count switch
        {
            4 => CyFromCm(5.5),
            2 => CyFromCm(10.0),
            _ => CyFromCm(16.0)
        };

        for (var slot = 0; slot < page.SlotPhotos.Count; slot++)
        {
            var n = slot + 1;
            var photo = page.SlotPhotos[slot];
            var bytes = ImageHelper.LoadRotatedJpegBytes(photo.Path, photo.Data.RotationDegrees, 1800);
            var tempImg = Path.Combine(Path.GetTempPath(), $"fc_img_{Guid.NewGuid():N}.jpg");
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

        for (var n = page.SlotPhotos.Count + 1; n <= 4; n++)
            ReplaceTextEverywhere(main, $"{{<Foto{n}>}}", string.Empty);

        main.Document.Save();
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
                        // Add under MainDocumentPart (word/media/...) then relate from header.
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

    private static bool ReplaceExistingHeaderImages(MainDocumentPart main, string logoPath)
    {
        var bytes = File.ReadAllBytes(logoPath);
        var replaced = false;

        foreach (var header in main.HeaderParts)
        {
            foreach (var pair in header.Parts)
            {
                if (pair.OpenXmlPart is not ImagePart imagePart)
                    continue;
                using var stream = new MemoryStream(bytes);
                imagePart.FeedData(stream);
                replaced = true;
            }
        }

        if (!replaced)
        {
            foreach (var imagePart in main.ImageParts)
            {
                using var stream = new MemoryStream(bytes);
                imagePart.FeedData(stream);
                replaced = true;
            }
        }

        return replaced;
    }

    private static void ReplacePackageMediaFiles(string docxPath, string logoPath)
    {
        var bytes = File.ReadAllBytes(logoPath);
        using var zip = System.IO.Compression.ZipFile.Open(docxPath, System.IO.Compression.ZipArchiveMode.Update);
        var names = zip.Entries
            .Where(e => e.FullName.StartsWith("word/media/", StringComparison.OrdinalIgnoreCase))
            .Select(e => e.FullName)
            .ToList();
        foreach (var name in names)
        {
            zip.GetEntry(name)?.Delete();
            var created = zip.CreateEntry(name, System.IO.Compression.CompressionLevel.Optimal);
            using var s = created.Open();
            s.Write(bytes, 0, bytes.Length);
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
                    new A.GraphicFrameLocks { NoChangeAspect = true }),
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
            $"Template non trovato: {relativeOrName}",
            direct);
    }

    private sealed class PageSpec
    {
        public required string TemplateFile { get; init; }
        public required IReadOnlyList<(PhotoItemData Data, string Path)> SlotPhotos { get; init; }
        public int StartIndex { get; init; } = 1;
        public string? LegendaOverride { get; init; }
    }
}
