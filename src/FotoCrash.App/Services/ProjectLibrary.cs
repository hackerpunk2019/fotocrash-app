using System.IO;
using FotoCrash.App.Models;

namespace FotoCrash.App.Services;

public sealed class ProjectLibrary
{
    private readonly ProjectStore _store = new();

    public IReadOnlyList<ProjectListItem> ListProjects()
    {
        AppPaths.EnsureDirectories();
        return Directory.GetFiles(AppPaths.ProjectsDirectory, "*.fotocrash")
            .Select(path =>
            {
                var info = new FileInfo(path);
                return new ProjectListItem(
                    Path.GetFileNameWithoutExtension(path),
                    path,
                    info.LastWriteTime);
            })
            .OrderByDescending(p => p.LastWriteTime)
            .ToList();
    }

    public string GetProjectPath(string projectName)
    {
        var safe = Sanitize(projectName);
        return Path.Combine(AppPaths.ProjectsDirectory, safe + ".fotocrash");
    }

    public bool Exists(string projectName) => File.Exists(GetProjectPath(projectName));

    public void Save(
        string projectName,
        FotoCrashProjectData data,
        IReadOnlyDictionary<string, string> photoSourcePaths)
    {
        AppPaths.EnsureDirectories();
        data.Name = string.IsNullOrWhiteSpace(projectName) ? data.Name : projectName.Trim();
        var path = GetProjectPath(data.Name);
        _store.Save(path, data, photoSourcePaths);
    }

    public (FotoCrashProjectData Data, Dictionary<string, string> Photos, string TempFolder) Open(string projectNameOrPath)
    {
        var path = File.Exists(projectNameOrPath)
            ? projectNameOrPath
            : GetProjectPath(projectNameOrPath);
        return _store.Open(path);
    }

    public DocumentKind? PeekKind(string projectNameOrPath)
    {
        var path = File.Exists(projectNameOrPath)
            ? projectNameOrPath
            : GetProjectPath(projectNameOrPath);
        return _store.PeekKind(path);
    }

    public void Delete(string projectNameOrPath)
    {
        var path = File.Exists(projectNameOrPath)
            ? projectNameOrPath
            : GetProjectPath(projectNameOrPath);
        if (File.Exists(path))
            File.Delete(path);
    }

    public string Rename(string oldNameOrPath, string newName)
    {
        var oldPath = File.Exists(oldNameOrPath)
            ? oldNameOrPath
            : GetProjectPath(oldNameOrPath);
        if (!File.Exists(oldPath))
            throw new FileNotFoundException("Progetto non trovato.", oldPath);

        var safe = Sanitize(newName);
        var newPath = GetProjectPath(safe);
        if (File.Exists(newPath))
            throw new IOException("Esiste già un progetto con questo nome.");

        File.Move(oldPath, newPath);

        // Aggiorna anche project.json Name (evita titolo editor sfasato).
        string? temp = null;
        try
        {
            var (data, photos, tempFolder) = _store.Open(newPath);
            temp = tempFolder;
            data.Name = safe;
            _store.Save(newPath, data, photos);
        }
        finally
        {
            if (temp is not null)
            {
                try { Directory.Delete(temp, true); } catch { /* ignore */ }
            }
        }

        return newPath;
    }

    public static string Sanitize(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        name = name.Trim();
        return string.IsNullOrWhiteSpace(name) ? "progetto" : name;
    }
}

public sealed record ProjectListItem(string Name, string Path, DateTime LastWriteTime);
