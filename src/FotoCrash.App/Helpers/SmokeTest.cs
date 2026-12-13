using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FotoCrash.App.Models;
using FotoCrash.App.Services;

namespace FotoCrash.App.Helpers;

public static class SmokeTest
{
    public static int Run()
    {
        var root = Path.Combine(Path.GetTempPath(), "FotoCrashSmoke", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var logPath = Path.Combine(root, "smoke.log");
        void Log(string msg)
        {
            File.AppendAllText(logPath, msg + Environment.NewLine);
            try { Console.WriteLine(msg); } catch { /* WinExe may have no console */ }
        }

        Log($"Smoke root: {root}");
        AppPaths.EnsureDirectories();

        var photo1 = Path.Combine(root, "p1.jpg");
        var photo2 = Path.Combine(root, "p2.jpg");
        WriteTestJpeg(photo1, Colors.SteelBlue);
        WriteTestJpeg(photo2, Colors.DarkOrange);

        var settingsStore = new SettingsStore();
        var settings = settingsStore.Load();
        settings.Operante1 = "M.llo Rossi";
        settings.Operante2 = "App. Bianchi";
        settings.NomeComandante = "Cap. Verdi";
        settings.TimbroLineareRiga1 = "Comando Test";
        settings.TimbroLineareRiga2 = "Via Roma 1";
        settings.HeaderImagePath = settingsStore.EnsureLogoAvailable(settings);
        settingsStore.Save(settings);
        Log($"Logo: {settings.HeaderImagePath} exists={File.Exists(settings.HeaderImagePath)}");

        var project = new FotoCrashProjectData
        {
            Name = "Incidente_Test",
            Kind = DocumentKind.Descrittivo,
            Oggetto = "Sinistro stradale",
            Descrizione = "Documentazione fotografica di prova",
            Luogo = "Milano",
            Data = DateTime.Today,
            FotoPerPagina = 2,
            UsaComandante = true,
            Operante1 = settings.Operante1,
            Operante2 = settings.Operante2,
            Photos =
            [
                new PhotoItemData { Id = "a", FileName = "p1.jpg", Descrizione = "Veduta generale", SortIndex = 0 },
                new PhotoItemData { Id = "b", FileName = "p2.jpg", Descrizione = "Dettaglio", SortIndex = 1, RotationDegrees = 90 }
            ]
        };

        var library = new ProjectLibrary();
        library.Save(project.Name, project, new Dictionary<string, string>
        {
            ["a"] = photo1,
            ["b"] = photo2
        });
        var projectPath = library.GetProjectPath(project.Name);
        Log($"Saved project: {projectPath} ({new FileInfo(projectPath).Length} bytes)");

        var (loaded, map, temp) = library.Open(project.Name);
        if (loaded.Photos.Count != 2)
            throw new Exception("Open failed: photo count");
        if (loaded.Operante1 != settings.Operante1)
            throw new Exception("Open failed: operante");
        Log($"Reopened OK: {loaded.Name}, photos={loaded.Photos.Count}");

        var templates = AppPaths.TemplatesDirectory;
        var verbaliDir = AppPaths.VerbaliDirectory;
        if (!Directory.Exists(verbaliDir))
            throw new Exception($"Verbali folder missing: {verbaliDir}");
        foreach (var opt in VerbaleCatalog.Options)
        {
            var tpl = AppPaths.ResolveTemplatePath(opt.TemplateRelativePath);
            if (!File.Exists(tpl))
                throw new Exception($"Verbale template missing: {tpl}");
        }
        Log($"Verbali OK: {VerbaleCatalog.Options.Count} templates in {verbaliDir}");
        var generator = new DocxGenerator(templates);
        var outDir = Path.Combine(root, "out");
        var photos = loaded.Photos
            .OrderBy(p => p.SortIndex)
            .Select(p => (p, map[p.Id]))
            .ToList();
        var docx = generator.Generate(loaded, settingsStore.Load(), photos, outDir);
        if (!File.Exists(docx) || new FileInfo(docx).Length < 1000)
            throw new Exception("DOCX generation failed");
        Log($"Generated DOCX: {docx} ({new FileInfo(docx).Length} bytes)");

        // Verify logo relationship exists in first page / header of composed doc or altchunk
        using (var zip = System.IO.Compression.ZipFile.OpenRead(docx))
        {
            var hasHeaderRel = zip.Entries.Any(e =>
                e.FullName.Contains("header", StringComparison.OrdinalIgnoreCase) &&
                e.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase));
            var mediaCount = zip.Entries.Count(e => e.FullName.StartsWith("word/media/", StringComparison.OrdinalIgnoreCase));
            Log($"DOCX header rels={hasHeaderRel}, media files={mediaCount}");
            if (mediaCount < 1)
                throw new Exception("Logo/media missing from generated DOCX");
        }

        try { Directory.Delete(temp, true); } catch { /* ignore */ }
        Log("SMOKE TEST PASSED");
        File.Copy(logPath, Path.Combine(AppContext.BaseDirectory, "smoke-last.log"), overwrite: true);
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "smoke-last.txt"), $"PASS\n{docx}\n{projectPath}\n");
        return 0;
    }

    private static void WriteTestJpeg(string path, Color color)
    {
        var wb = new WriteableBitmap(640, 480, 96, 96, PixelFormats.Bgra32, null);
        var stride = wb.PixelWidth * 4;
        var pixels = new byte[stride * wb.PixelHeight];
        for (var i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = color.B;
            pixels[i + 1] = color.G;
            pixels[i + 2] = color.R;
            pixels[i + 3] = 255;
        }

        wb.WritePixels(new System.Windows.Int32Rect(0, 0, wb.PixelWidth, wb.PixelHeight), pixels, stride, 0);
        var encoder = new JpegBitmapEncoder { QualityLevel = 85 };
        encoder.Frames.Add(BitmapFrame.Create(wb));
        using var fs = File.Create(path);
        encoder.Save(fs);
    }
}
