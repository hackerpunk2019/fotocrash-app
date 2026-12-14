using System.IO;
using System.IO.Compression;
using System.Text.Json;
using FotoCrash.App.Models;

namespace FotoCrash.App.Services;

public sealed class ProjectStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public void Save(string projectPath, FotoCrashProjectData data, IReadOnlyDictionary<string, string> photoSourcePaths)
    {
        var tempPath = projectPath + ".tmp";
        if (File.Exists(tempPath))
            File.Delete(tempPath);

        using (var zip = ZipFile.Open(tempPath, ZipArchiveMode.Create))
        {
            var ordered = data.Photos.OrderBy(p => p.SortIndex).ToList();
            for (var i = 0; i < ordered.Count; i++)
            {
                var photo = ordered[i];
                photo.SortIndex = i;
                if (!photoSourcePaths.TryGetValue(photo.Id, out var source) || !File.Exists(source))
                    throw new FileNotFoundException($"Foto mancante: {photo.FileName}", source);

                var ext = Path.GetExtension(source);
                if (string.IsNullOrWhiteSpace(ext))
                    ext = ".jpg";
                photo.FileName = $"{i:D3}{ext.ToLowerInvariant()}";
                zip.CreateEntryFromFile(source, $"photos/{photo.FileName}", CompressionLevel.Optimal);
            }

            data.Photos = ordered;
            var json = JsonSerializer.Serialize(data, JsonOptions);
            var entry = zip.CreateEntry("project.json", CompressionLevel.Optimal);
            using var writer = new StreamWriter(entry.Open());
            writer.Write(json);
        }

        // Backup datato + replace atomico (evita perdita progetto).
        if (File.Exists(projectPath))
        {
            try
            {
                AppPaths.EnsureDirectories();
                var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                var backupName = Path.GetFileNameWithoutExtension(projectPath) + "_" + stamp + ".fotocrash";
                var backupPath = Path.Combine(AppPaths.BackupsDirectory, backupName);
                File.Copy(projectPath, backupPath, overwrite: true);
                PruneOldBackups(Path.GetFileNameWithoutExtension(projectPath), keep: 10);
            }
            catch
            {
                /* backup best-effort */
            }

            var bak = projectPath + ".bak";
            try
            {
                File.Replace(tempPath, projectPath, bak, ignoreMetadataErrors: true);
            }
            finally
            {
                try { if (File.Exists(bak)) File.Delete(bak); } catch { /* ignore */ }
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { /* ignore */ }
            }
        }
        else
        {
            File.Move(tempPath, projectPath);
        }
    }

    private static void PruneOldBackups(string projectBaseName, int keep)
    {
        try
        {
            var files = Directory.GetFiles(AppPaths.BackupsDirectory, projectBaseName + "_*.fotocrash")
                .Select(f => new FileInfo(f))
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .Skip(Math.Max(1, keep))
                .ToList();
            foreach (var f in files)
            {
                try { f.Delete(); } catch { /* ignore */ }
            }
        }
        catch
        {
            /* ignore */
        }
    }

    public (FotoCrashProjectData Data, Dictionary<string, string> ExtractedPhotoPaths, string TempFolder) Open(string projectPath)
    {
        if (!File.Exists(projectPath))
            throw new FileNotFoundException("Progetto non trovato.", projectPath);

        var tempFolder = Path.Combine(Path.GetTempPath(), "PhotoCrash", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempFolder);

        ZipFile.ExtractToDirectory(projectPath, tempFolder);
        var jsonPath = Path.Combine(tempFolder, "project.json");
        if (!File.Exists(jsonPath))
            throw new InvalidDataException("Il file non è un progetto PhotoCrash valido.");

        var data = JsonSerializer.Deserialize<FotoCrashProjectData>(File.ReadAllText(jsonPath), JsonOptions)
                   ?? throw new InvalidDataException("project.json non valido.");

        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var photosDir = Path.Combine(tempFolder, "photos");
        foreach (var photo in data.Photos.OrderBy(p => p.SortIndex))
        {
            var path = Path.Combine(photosDir, photo.FileName);
            if (!File.Exists(path))
                throw new FileNotFoundException($"Foto assente nel progetto: {photo.FileName}");
            map[photo.Id] = path;
        }

        return (data, map, tempFolder);
    }

    /// <summary>Legge solo il Kind senza estrarre le foto.</summary>
    public DocumentKind? PeekKind(string projectPath)
    {
        if (!File.Exists(projectPath))
            return null;

        try
        {
            using var zip = ZipFile.OpenRead(projectPath);
            var entry = zip.GetEntry("project.json");
            if (entry is null)
                return null;
            using var reader = new StreamReader(entry.Open());
            var data = JsonSerializer.Deserialize<FotoCrashProjectData>(reader.ReadToEnd(), JsonOptions);
            return data?.Kind;
        }
        catch
        {
            return null;
        }
    }
}
