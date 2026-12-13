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
        var root = Path.Combine(Path.GetTempPath(), "PhotoCrashSmoke", Guid.NewGuid().ToString("N"));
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
        settings.TimbroLineareRiga2 = "Stazione Carabinieri";
        settings.TimbroLineareRiga3 = "Via Roma 1";
        settings.TimbroLineareRiga4 = "Tel. 02 123456 — email@test.it";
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

        var templates = Path.Combine(AppContext.BaseDirectory, "Assets", "Templates");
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

        // --- Validazione intervalli temporali ---
        var bad = new VerbaleDati
        {
            DataInizioDanno = "10/01/2026",
            OraInizioDanno = "18:00",
            DataFineDanno = "10/01/2026",
            OraFineDanno = "10:00"
        };
        var intervalErrors = VerbaleTemporalValidator.Validate(bad, VerbaleTipo.ServizioDanneggiamento);
        if (intervalErrors.Count == 0 || !intervalErrors.Any(e => e.Contains("intervallo", StringComparison.OrdinalIgnoreCase)))
            throw new Exception("Temporal validator missed inverted damage interval");
        Log($"Interval validation OK: {intervalErrors[0]}");

        var vm = new ViewModels.VerbaleViewModel();
        vm.Load(bad);
        if (!vm.TryAutoFixDamageInterval())
            throw new Exception("Auto-fix interval failed");
        var fixedErrors = vm.GetValidationErrors(VerbaleTipo.ServizioDanneggiamento)
            .Where(e => e.Contains("intervallo", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (fixedErrors.Count > 0)
            throw new Exception("Auto-fix left interval invalid");
        Log($"Auto-fix OK: fine={vm.DataFineDanno} {vm.OraFineDanno}");

        // --- Verbale danneggiamento + sequestro (logo uniforme) ---
        loaded.Kind = DocumentKind.Identificativo;
        loaded.VerbaleTipo = VerbaleTipo.ServizioDanneggiamento;
        loaded.Verbale = new VerbaleDati
        {
            PersonaNome = "Mario Rossi",
            OrigineDenuncia = "Denuncia in Ufficio",
            TipoAtto = "Relazione di servizio",
            OggettoDanno = "autovettura",
            VeicoloMarca = "Fiat",
            VeicoloModello = "Panda",
            VeicoloColore = "bianca",
            VeicoloTarga = "AB123CD",
            DataInizioDanno = "10/01/2026",
            OraInizioDanno = "08:00",
            DataFineDanno = "10/01/2026",
            OraFineDanno = "12:00",
            DataIspezione = "10.01.2026",
            OraIspezione = "14:00",
            EmerseTracceUtili = true,
            OggettoSequestro = "bastone",
            DescrizioneOggettoSequestro = "lungo 3 cm di colore marrone",
            DataSequestro = "10/01/2026",
            OraSequestro = "14:30"
        };
        var verbaleErrors = VerbaleTemporalValidator.Validate(loaded.Verbale, loaded.VerbaleTipo);
        if (verbaleErrors.Count > 0)
            throw new Exception("Unexpected verbale validation: " + string.Join("; ", verbaleErrors));

        var verbaleOut = Path.Combine(root, "out_verbale");
        var verbaleDocx = generator.Generate(loaded, settingsStore.Load(), photos, verbaleOut);
        if (!File.Exists(verbaleDocx) || new FileInfo(verbaleDocx).Length < 1000)
            throw new Exception("Verbale DOCX generation failed");
        Log($"Generated verbale DOCX: {verbaleDocx} ({new FileInfo(verbaleDocx).Length} bytes)");

        using (var zip = System.IO.Compression.ZipFile.OpenRead(verbaleDocx))
        {
            var media = zip.Entries
                .Where(e => e.FullName.StartsWith("word/media/", StringComparison.OrdinalIgnoreCase))
                .ToList();
            Log($"Verbale package media files={media.Count}");
            if (media.Count < 1)
                throw new Exception("Verbale DOCX missing media (logo/photos)");
        }

        try { Directory.Delete(temp, true); } catch { /* ignore */ }
        Log("SMOKE TEST PASSED");
        File.Copy(logPath, Path.Combine(AppContext.BaseDirectory, "smoke-last.log"), overwrite: true);
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "smoke-last.txt"), $"PASS\n{docx}\n{verbaleDocx}\n{projectPath}\n");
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
