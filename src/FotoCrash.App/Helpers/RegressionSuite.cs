using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FotoCrash.App.Models;
using FotoCrash.App.Services;
using FotoCrash.App.ViewModels;

namespace FotoCrash.App.Helpers;

/// <summary>Serie ciclica di regressione: fascicoli, verbali, validazioni, logo, roundtrip.</summary>
public static class RegressionSuite
{
    public static int Run(int cycles = 3)
    {
        var root = Path.Combine(Path.GetTempPath(), "PhotoCrashRegression", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var logPath = Path.Combine(root, "regression.log");
        var results = new List<(string Name, bool Ok, string Detail)>();

        void Log(string msg)
        {
            File.AppendAllText(logPath, msg + Environment.NewLine);
            try { Console.WriteLine(msg); } catch { /* WinExe */ }
        }

        void Check(string name, Action action)
        {
            try
            {
                action();
                results.Add((name, true, "OK"));
                Log($"  PASS  {name}");
            }
            catch (Exception ex)
            {
                results.Add((name, false, ex.Message));
                Log($"  FAIL  {name}: {ex.Message}");
            }
        }

        AppPaths.EnsureDirectories();
        var settingsStore = new SettingsStore();
        var settings = settingsStore.Load();
        settings.Operante1 = "M.llo Rossi";
        settings.Operante2 = "App. Bianchi";
        settings.NomeComandante = "Cap. Verdi";
        settings.TimbroLineareRiga1 = "Comando Test";
        settings.TimbroLineareRiga2 = "Stazione Carabinieri";
        settings.HeaderImagePath = settingsStore.EnsureLogoAvailable(settings);
        settingsStore.Save(settings);

        var templates = Path.Combine(AppContext.BaseDirectory, "Assets", "Templates");
        var generator = new DocxGenerator(templates);
        var library = new ProjectLibrary();

        Log($"Regression root: {root}");
        Log($"Cycles: {cycles}");
        Log($"App: {AppInfo.CreditsLine}");
        Log($"Logo: {settings.HeaderImagePath}");

        for (var cycle = 1; cycle <= cycles; cycle++)
        {
            Log($"--- CYCLE {cycle}/{cycles} ---");
            var cycleDir = Path.Combine(root, $"c{cycle}");
            Directory.CreateDirectory(cycleDir);

            var p1 = Path.Combine(cycleDir, "p1.jpg");
            var p2 = Path.Combine(cycleDir, "p2.jpg");
            var p3 = Path.Combine(cycleDir, "p3.jpg");
            var p4 = Path.Combine(cycleDir, "p4.jpg");
            WriteTestJpeg(p1, Colors.SteelBlue);
            WriteTestJpeg(p2, Colors.DarkOrange);
            WriteTestJpeg(p3, Colors.SeaGreen);
            WriteTestJpeg(p4, Colors.IndianRed);

            Check($"C{cycle} templates presenti", () =>
            {
                string[] needed =
                [
                    "FFD_Frontespizio.docx", "FFD_Fascicolo1IMGPag.docx", "FFD_Fascicolo2IMGPag.docx",
                    "FFD_Fascicolo4IMGPag.docx", "FFI_Frontespizio.docx", "FFI_Fascicolo1IMGPag.docx",
                    "FFI_Legenda.docx",
                    Path.Combine("Verbali", "FFI_Verbale_DispositivoConsegnato.docx"),
                    Path.Combine("Verbali", "FFI_Verbale_ServizioDanneggiamento.docx"),
                    Path.Combine("Verbali", "FFI_Verbale_Sequestro.docx")
                ];
                foreach (var t in needed)
                {
                    var path = Path.Combine(templates, t);
                    if (!File.Exists(path))
                        throw new Exception($"Manca template {t}");
                }
            });

            Check($"C{cycle} AppInfo crediti/licenza", () =>
            {
                if (!AppInfo.Developer.Contains("Curzi", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Developer credit missing");
                if (string.IsNullOrWhiteSpace(AppInfo.Version))
                    throw new Exception("Version empty");
                if (!AppInfo.LicenseName.Contains("gratuita", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Free license missing");
                var licenseFile = Path.Combine(AppContext.BaseDirectory, "LICENSE");
                if (!File.Exists(licenseFile))
                    throw new Exception("LICENSE file missing from output");
            });

            Check($"C{cycle} UserRoot LocalAppData", () =>
            {
                if (!AppPaths.UserRoot.Contains("PhotoCrash", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("UserRoot non punta a PhotoCrash");
                if (!Directory.Exists(AppPaths.ProjectsDirectory))
                    throw new Exception("ProjectsDirectory assente");
                if (string.Equals(AppPaths.ProjectsDirectory, AppPaths.LegacyProjectsDirectory,
                        StringComparison.OrdinalIgnoreCase)
                    && AppPaths.Root.Contains("Program Files", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Projects ancora sotto Program Files");
            });

            Check($"C{cycle} licenza monouso / 1 anno / utente", () =>
            {
                var path = Path.Combine(cycleDir, "license-test.json");
                var used = Path.Combine(cycleDir, "used-keys-test.json");
                var svc = new LicenseService(path, used);
                const string user = "mario.rossi@stazione.it";
                if (svc.IsDanneggiamentiUnlocked)
                    throw new Exception("Edizione Base dovrebbe partire bloccata");
                if (svc.TryActivate("PC-DANN-AAAA-AAAA-AAAA-AAAA", user, out _))
                    throw new Exception("Chiave fasulla accettata");

                var otherUserKey = LicenseService.GenerateKey("altro.utente@email.it");
                if (svc.TryActivate(otherUserKey, user, out _))
                    throw new Exception("Chiave di altro utente accettata");

                var expired = LicenseService.GenerateKey(user, expiresUtc: DateTime.UtcNow.Date.AddDays(-1));
                if (svc.TryActivate(expired, user, out _))
                    throw new Exception("Chiave scaduta accettata");

                var key = LicenseService.GenerateKey(user);
                if (!LicenseService.TryParseAndValidate(key, user, out var feature, out var fp, out var exp, out _))
                    throw new Exception("Chiave generata non valida");
                if (!feature.Equals(LicenseService.FeatureDanneggiamenti, StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Feature errata");
                var expectedExp = DateTime.UtcNow.Date.AddYears(LicenseService.ValidityYears);
                if (exp.UtcDateTime.Date != expectedExp)
                    throw new Exception($"Scadenza attesa {expectedExp:yyyy-MM-dd}, got {exp:yyyy-MM-dd}");
                if (!svc.TryActivate(key, user, out var msg) || !svc.IsDanneggiamentiUnlocked)
                    throw new Exception("Attivazione fallita: " + msg);
                if (svc.ExpiresUtc?.UtcDateTime.Date != expectedExp)
                    throw new Exception("ExpiresUtc non salvata");
                if (!string.Equals(svc.LicensedUserId, user, StringComparison.OrdinalIgnoreCase))
                    throw new Exception("UserId non salvato");

                // Chiave già bruciata da altro utente
                var path2 = Path.Combine(cycleDir, "license-test2.json");
                var used2 = Path.Combine(cycleDir, "used-keys-test2.json");
                File.WriteAllText(used2, JsonSerializer.Serialize(new[]
                {
                    new UsedLicenseEntry
                    {
                        Fingerprint = fp,
                        UserId = "altro.utente@email.it",
                        ActivatedUtc = DateTimeOffset.UtcNow,
                        ExpiresUtc = exp
                    }
                }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
                var svc2 = new LicenseService(path2, used2);
                if (svc2.TryActivate(key, user, out _))
                    throw new Exception("Chiave già usata da altro utente accettata");

                // Stesso utente: ripristino ok (anche su altro PC)
                svc.Clear();
                if (!svc.TryActivate(key, user, out _) || !svc.IsDanneggiamentiUnlocked)
                    throw new Exception("Ripristino stesso utente fallito");

                if (!AppInfo.SupportEmail.Contains("fernando.curzi@carabinieri.it", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Support email mancante");
            });

            Check($"C{cycle} rename aggiorna Name", () =>
            {
                var name = $"RenameSrc_c{cycle}_{Guid.NewGuid():N}"[..22];
                var renamed = $"RenameDst_c{cycle}_{Guid.NewGuid():N}"[..22];
                var photos = BuildPhotos(cycleDir, 1);
                var project = new FotoCrashProjectData
                {
                    Name = name,
                    Kind = DocumentKind.Descrittivo,
                    Oggetto = "Rename test",
                    Photos = photos.Select(p => p.Data).ToList()
                };
                library.Save(name, project, photos.ToDictionary(p => p.Data.Id, p => p.Path));
                library.Rename(name, renamed);
                var (loaded, _, temp) = library.Open(renamed);
                try
                {
                    if (!string.Equals(loaded.Name, ProjectLibrary.Sanitize(renamed), StringComparison.OrdinalIgnoreCase))
                        throw new Exception($"Name interno={loaded.Name}, atteso={renamed}");
                }
                finally
                {
                    try { Directory.Delete(temp, true); } catch { /* ignore */ }
                    try { library.Delete(renamed); } catch { /* ignore */ }
                }
            });

            Check($"C{cycle} genera senza foto (solo verbale)", () =>
            {
                var project = new FotoCrashProjectData
                {
                    Name = $"NoPhoto_c{cycle}",
                    Kind = DocumentKind.Identificativo,
                    Oggetto = "Solo verbale",
                    Luogo = "Test",
                    Data = DateTime.Today,
                    VerbaleTipo = VerbaleTipo.DispositivoConsegnato,
                    Verbale = new VerbaleDati
                    {
                        PersonaNome = "Mario Rossi",
                        Dispositivo = "pennetta USB",
                        Reato = "truffa",
                        ElencoFile = "1) file1.jpg"
                    }
                };
                var outPath = generator.Generate(
                    project, settings, Array.Empty<(PhotoItemData, string)>(),
                    Path.Combine(cycleDir, "out_nophoto"));
                AssertDocx(outPath, minBytes: 3000, requireMedia: true);
            });

            Check($"C{cycle} validazione intervallo invertito", () =>
            {
                var bad = new VerbaleDati
                {
                    DataInizioDanno = "10/01/2026",
                    OraInizioDanno = "18:00",
                    DataFineDanno = "10/01/2026",
                    OraFineDanno = "10:00"
                };
                var errs = VerbaleTemporalValidator.Validate(bad, VerbaleTipo.ServizioDanneggiamento);
                if (!errs.Any(e => e.Contains("intervallo", StringComparison.OrdinalIgnoreCase)))
                    throw new Exception("Non rilevato intervallo invertito");
            });

            Check($"C{cycle} autofix intervallo", () =>
            {
                var vm = new VerbaleViewModel();
                vm.Load(new VerbaleDati
                {
                    DataInizioDanno = "11/01/2026",
                    OraInizioDanno = "22:00",
                    DataFineDanno = "11/01/2026",
                    OraFineDanno = "06:00"
                });
                if (!vm.TryAutoFixDamageInterval())
                    throw new Exception("autofix non eseguito");
                if (vm.OraFineDanno != "22:00")
                    throw new Exception($"ora fine attesa 22:00, got {vm.OraFineDanno}");
            });

            Check($"C{cycle} validazione ispezione prima della fine", () =>
            {
                var d = new VerbaleDati
                {
                    DataInizioDanno = "10/01/2026",
                    OraInizioDanno = "08:00",
                    DataFineDanno = "10/01/2026",
                    OraFineDanno = "18:00",
                    DataIspezione = "10.01.2026",
                    OraIspezione = "12:00"
                };
                var errs = VerbaleTemporalValidator.Validate(d, VerbaleTipo.ServizioDanneggiamento);
                if (!errs.Any(e => e.Contains("ispezione", StringComparison.OrdinalIgnoreCase)))
                    throw new Exception("Non rilevata ispezione anticipata");
            });

            Check($"C{cycle} ignoto non genera errore intervallo", () =>
            {
                var d = new VerbaleDati
                {
                    DataInizioDanno = "ignoto",
                    OraInizioDanno = "ignoto",
                    DataFineDanno = "10/01/2026",
                    OraFineDanno = "10:00"
                };
                var errs = VerbaleTemporalValidator.Validate(d, VerbaleTipo.ServizioDanneggiamento);
                if (errs.Any(e => e.Contains("intervallo", StringComparison.OrdinalIgnoreCase)))
                    throw new Exception("ignoto non deve fallire intervallo");

                // Stesso giorno, ora fine ignoto: non trattare come 00:00
                var sameDay = new VerbaleDati
                {
                    DataInizioDanno = "10/01/2026",
                    OraInizioDanno = "18:00",
                    DataFineDanno = "10/01/2026",
                    OraFineDanno = "ignoto",
                    DataIspezione = "10.01.2026",
                    OraIspezione = "ignoto"
                };
                var errs2 = VerbaleTemporalValidator.Validate(sameDay, VerbaleTipo.ServizioDanneggiamento);
                if (errs2.Any(e => e.Contains("intervallo", StringComparison.OrdinalIgnoreCase)
                                   || e.Contains("ispezione", StringComparison.OrdinalIgnoreCase)))
                    throw new Exception("ora ignoto non deve creare falsi errori sullo stesso giorno");
            });

            Check($"C{cycle} checklist campi obbligatori", () =>
            {
                var incomplete = new FotoCrashProjectData
                {
                    VerbaleTipo = VerbaleTipo.ServizioDanneggiamento,
                    Verbale = new VerbaleDati
                    {
                        OrigineDenuncia = "Denuncia in Ufficio",
                        EmerseTracceUtili = true
                    }
                };
                var req = VerbaleRequiredFields.Validate(incomplete);
                if (req.Count < 2)
                    throw new Exception("checklist troppo permissiva: " + string.Join("; ", req));
            });

            Check($"C{cycle} NoteIspezione ↔ EmerseTracceUtili", () =>
            {
                var pos = VerbaleDati.ResolveNoteIspezione(true, VerbaleDati.NoteIspezioneNegative);
                if (!VerbaleDati.LooksLikePositiveTracce(pos))
                    throw new Exception("checkbox true deve forzare nota positiva");
                var neg = VerbaleDati.ResolveNoteIspezione(false, VerbaleDati.NoteIspezionePositive);
                if (!VerbaleDati.LooksLikeNegativeTracce(neg))
                    throw new Exception("checkbox false deve forzare nota negativa");

                // P0: testo personalizzato non deve essere cancellato
                const string custom =
                    "Dall'ispezione effettuata sono emerse tracce utili, in particolare un'impronta latente sul vetro.";
                var kept = VerbaleDati.ResolveNoteIspezione(false, custom);
                if (!string.Equals(kept, custom, StringComparison.Ordinal))
                    throw new Exception("nota personalizzata cancellata da ResolveNoteIspezione");
            });

            Check($"C{cycle} DataSequestro ignoto resta ignoto", () =>
            {
                var photos = BuildPhotos(cycleDir, 1);
                var project = new FotoCrashProjectData
                {
                    Name = $"IgnotoSeq_c{cycle}",
                    Kind = DocumentKind.Identificativo,
                    Oggetto = "Test ignoto",
                    Luogo = "Test",
                    Data = new DateTime(2026, 3, 15),
                    VerbaleTipo = VerbaleTipo.ServizioDanneggiamento,
                    Photos = photos.Select(p => p.Data).ToList(),
                    Verbale = new VerbaleDati
                    {
                        PersonaNome = "Mario Rossi",
                        OrigineDenuncia = "Intervento Centrale Operativa",
                        CentraleOperativa = "Marcianise",
                        EmerseTracceUtili = true,
                        OggettoSequestro = "bastone",
                        DataSequestro = "ignoto",
                        OraSequestro = "ignoto",
                        DataIspezione = "15.03.2026",
                        OraIspezione = "10:00"
                    }
                };
                var outPath = generator.Generate(
                    project, settings, photos, Path.Combine(cycleDir, "out_ignoto_seq"));
                AssertDocx(outPath, minBytes: 5000, requireMedia: true);

                // Controlla nei chunk alt (word/afchunk*) o nel documento che "ignoto" compaia
                // e che non sia stato sostituito solo con 15/03/2026 senza ignoto sequestro.
                using var zip = ZipFile.OpenRead(outPath);
                var texts = new List<string>();
                foreach (var e in zip.Entries.Where(x =>
                             x.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
                             || x.FullName.EndsWith(".docx", StringComparison.OrdinalIgnoreCase)))
                {
                    if (e.FullName.EndsWith(".docx", StringComparison.OrdinalIgnoreCase))
                    {
                        using var nest = e.Open();
                        using var ms = new MemoryStream();
                        nest.CopyTo(ms);
                        ms.Position = 0;
                        using var inner = new ZipArchive(ms, ZipArchiveMode.Read);
                        foreach (var ie in inner.Entries.Where(x =>
                                     x.FullName.Equals("word/document.xml", StringComparison.OrdinalIgnoreCase)))
                        {
                            using var s = ie.Open();
                            using var r = new StreamReader(s);
                            texts.Add(r.ReadToEnd());
                        }
                    }
                }

                var blob = string.Join('\n', texts);
                if (!blob.Contains("ignoto", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("DOCX sequestro senza 'ignoto' (data inventata?)");
            });

            Check($"C{cycle} tipo atto da origine denuncia", () =>
            {
                var vm = new VerbaleViewModel();
                vm.Load(new VerbaleDati { OrigineDenuncia = "Intervento Centrale Operativa" });
                if (!vm.TipoAtto.Contains("Annotazione", StringComparison.OrdinalIgnoreCase))
                    throw new Exception($"Atteso Annotazione PG, got {vm.TipoAtto}");
                vm.OrigineDenuncia = "Denuncia in Ufficio";
                if (!vm.TipoAtto.Contains("Relazione", StringComparison.OrdinalIgnoreCase))
                    throw new Exception($"Attesa Relazione, got {vm.TipoAtto}");
            });

            // Descrittivo 1/2/4
            foreach (var perPage in new[] { 1, 2, 4 })
            {
                var n = perPage;
                Check($"C{cycle} generaz. descrittivo {n}/pag", () =>
                {
                    var photosMeta = new List<PhotoItemData>();
                    var map = new Dictionary<string, string>();
                    for (var i = 0; i < n; i++)
                    {
                        var id = $"d{n}_{i}";
                        photosMeta.Add(new PhotoItemData
                        {
                            Id = id,
                            FileName = $"p{i + 1}.jpg",
                            Descrizione = $"Foto {i + 1}",
                            SortIndex = i
                        });
                        map[id] = Path.Combine(cycleDir, $"p{i + 1}.jpg");
                    }

                    var project = new FotoCrashProjectData
                    {
                        Name = $"Desc_{n}_c{cycle}",
                        Kind = DocumentKind.Descrittivo,
                        Oggetto = "Sinistro test",
                        Descrizione = "Ciclo regressione",
                        Luogo = "Milano",
                        Data = DateTime.Today,
                        FotoPerPagina = n,
                        UsaComandante = true,
                        Operante1 = settings.Operante1,
                        Photos = photosMeta
                    };
                    var outPath = generator.Generate(
                        project,
                        settings,
                        photosMeta.Select(p => (p, map[p.Id])).ToList(),
                        Path.Combine(cycleDir, $"out_desc_{n}"));
                    AssertDocx(outPath, minBytes: 2000, requireMedia: true);
                });
            }

            Check($"C{cycle} generaz. identificativo + dispositivo", () =>
            {
                var photos = BuildPhotos(cycleDir, 2);
                var project = new FotoCrashProjectData
                {
                    Name = $"Id_Disp_c{cycle}",
                    Kind = DocumentKind.Identificativo,
                    Oggetto = "Truffa test",
                    Descrizione = "Effigi",
                    Luogo = "Bari",
                    Data = DateTime.Today,
                    VerbaleTipo = VerbaleTipo.DispositivoConsegnato,
                    Operante1 = settings.Operante1,
                    Photos = photos.Select(p => p.Data).ToList(),
                    Verbale = new VerbaleDati
                    {
                        PersonaNome = "Luigi Verdi",
                        PersonaDataNascita = "01/01/1990",
                        Dispositivo = "pennetta USB",
                        Reato = "truffa",
                        DataVerbale = DateTime.Today.ToString("dd MMMM yyyy",
                            new System.Globalization.CultureInfo("it-IT")),
                        OraVerbale = "10:00"
                    }
                };
                var outPath = generator.Generate(
                    project, settings, photos, Path.Combine(cycleDir, "out_disp"));
                AssertDocx(outPath, minBytes: 5000, requireMedia: true);
            });

            Check($"C{cycle} generaz. danneggiamento + sequestro 1 voce", () =>
            {
                var photos = BuildPhotos(cycleDir, 2);
                var project = new FotoCrashProjectData
                {
                    Name = $"Id_Dann_c{cycle}",
                    Kind = DocumentKind.Identificativo,
                    Oggetto = "Danneggiamento test",
                    Descrizione = "Effigi",
                    Luogo = "Caserta",
                    Data = DateTime.Today,
                    VerbaleTipo = VerbaleTipo.ServizioDanneggiamento,
                    Operante1 = settings.Operante1,
                    Photos = photos.Select(p => p.Data).ToList(),
                    Verbale = new VerbaleDati
                    {
                        PersonaNome = "Mario Rossi",
                        OrigineDenuncia = "Denuncia in Ufficio",
                        TipoAtto = "Relazione di servizio",
                        OggettoDanno = "autovettura",
                        VeicoloMarca = "Fiat",
                        VeicoloModello = "Panda",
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
                        ElencoOggettiSequestro = "1) \n2) \n3) ",
                        DataSequestro = "10/01/2026",
                        OraSequestro = "14:30"
                    }
                };
                var errs = VerbaleTemporalValidator.Validate(project.Verbale, project.VerbaleTipo);
                if (errs.Count > 0)
                    throw new Exception(string.Join("; ", errs));

                var outPath = generator.Generate(
                    project, settings, photos, Path.Combine(cycleDir, "out_seq"));
                AssertDocx(outPath, minBytes: 8000, requireMedia: true);

                // Verifica placeholder sequestro espanso nei chunk/temp non è banale;
                // almeno dimensione e media devono essere ok.
            });

            Check($"C{cycle} roundtrip salva/apri progetto", () =>
            {
                var name = $"Roundtrip_c{cycle}_{Guid.NewGuid():N}"[..24];
                var photos = BuildPhotos(cycleDir, 2);
                var project = new FotoCrashProjectData
                {
                    Name = name,
                    Kind = DocumentKind.Identificativo,
                    Oggetto = "Roundtrip",
                    Luogo = "Roma",
                    Data = DateTime.Today,
                    VerbaleTipo = VerbaleTipo.ServizioDanneggiamento,
                    Photos = photos.Select(p => p.Data).ToList(),
                    Verbale = new VerbaleDati
                    {
                        PersonaNome = "Test Roundtrip",
                        EmerseTracceUtili = true,
                        OggettoSequestro = "coltello"
                    }
                };
                var pathMap = photos.ToDictionary(p => p.Data.Id, p => p.Path);
                library.Save(name, project, pathMap);
                var (loaded, map, temp) = library.Open(name);
                try
                {
                    if (loaded.Photos.Count != 2)
                        throw new Exception($"photo count {loaded.Photos.Count}");
                    if (loaded.Verbale?.PersonaNome != "Test Roundtrip")
                        throw new Exception("verbale persona persa");
                    if (loaded.Verbale?.EmerseTracceUtili != true)
                        throw new Exception("EmerseTracceUtili perso");
                    if (!map.ContainsKey(loaded.Photos[0].Id))
                        throw new Exception("mappa foto assente");
                }
                finally
                {
                    try { Directory.Delete(temp, true); } catch { /* ignore */ }
                    try { File.Delete(library.GetProjectPath(name)); } catch { /* ignore */ }
                }
            });

            Check($"C{cycle} logo verbali template uniformi", () =>
            {
                foreach (var t in new[]
                         {
                             Path.Combine("Verbali", "FFI_Verbale_ServizioDanneggiamento.docx"),
                             Path.Combine("Verbali", "FFI_Verbale_Sequestro.docx"),
                             Path.Combine("Verbali", "FFI_Verbale_DispositivoConsegnato.docx")
                         })
                {
                    using var zip = ZipFile.OpenRead(Path.Combine(templates, t));
                    var media = zip.Entries.FirstOrDefault(e =>
                        e.FullName.StartsWith("word/media/", StringComparison.OrdinalIgnoreCase));
                    if (media is null)
                        throw new Exception($"{t}: nessun media");
                    if (media.Length < 10_000)
                        throw new Exception($"{t}: media troppo piccolo ({media.Length}) — logo non uniforme?");
                }
            });
        }

        var passed = results.Count(r => r.Ok);
        var failed = results.Count(r => !r.Ok);
        Log($"=== SUMMARY: {passed} PASS / {failed} FAIL / {results.Count} total ===");
        foreach (var f in results.Where(r => !r.Ok))
            Log($"  • {f.Name}: {f.Detail}");

        var summaryPath = Path.Combine(AppContext.BaseDirectory, "regression-last.txt");
        File.WriteAllText(summaryPath,
            $"{(failed == 0 ? "PASS" : "FAIL")}\n{passed}/{results.Count}\n{logPath}\n");
        File.Copy(logPath, Path.Combine(AppContext.BaseDirectory, "regression-last.log"), overwrite: true);

        // Also leave machine-readable lines for the agent
        File.WriteAllLines(
            Path.Combine(AppContext.BaseDirectory, "regression-results.tsv"),
            results.Select(r => $"{(r.Ok ? "PASS" : "FAIL")}\t{r.Name}\t{r.Detail}"));

        return failed == 0 ? 0 : 1;
    }

    private static List<(PhotoItemData Data, string Path)> BuildPhotos(string dir, int count)
    {
        var list = new List<(PhotoItemData, string)>();
        for (var i = 0; i < count; i++)
        {
            var id = Guid.NewGuid().ToString("N")[..8];
            var path = Path.Combine(dir, $"p{i + 1}.jpg");
            list.Add((new PhotoItemData
            {
                Id = id,
                FileName = Path.GetFileName(path),
                Descrizione = $"Foto {i + 1}",
                SortIndex = i
            }, path));
        }
        return list;
    }

    private static void AssertDocx(string path, int minBytes, bool requireMedia)
    {
        if (!File.Exists(path))
            throw new Exception("DOCX assente");
        var len = new FileInfo(path).Length;
        if (len < minBytes)
            throw new Exception($"DOCX troppo piccolo ({len})");
        using var zip = ZipFile.OpenRead(path);
        if (requireMedia)
        {
            var media = zip.Entries.Count(e =>
                e.FullName.StartsWith("word/media/", StringComparison.OrdinalIgnoreCase));
            if (media < 1)
                throw new Exception("Nessun media nel DOCX");
        }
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
