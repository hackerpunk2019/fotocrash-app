using System.IO;

namespace FotoCrash.App.Services;

public static class AppPaths
{
    /// <summary>Cartella applicazione (template, logo bundled, exe).</summary>
    public static string Root => AppContext.BaseDirectory;

    /// <summary>Dati utente scrivibili (Projects, Data, Output) sotto LocalAppData.</summary>
    public static string UserRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PhotoCrash");

    public static string ProjectsDirectory => Path.Combine(UserRoot, "Projects");

    public static string DataDirectory => Path.Combine(UserRoot, "Data");

    public static string SettingsPath => Path.Combine(DataDirectory, "settings.json");

    public static string LicensePath => Path.Combine(DataDirectory, "license.json");

    /// <summary>Registro chiavi già usate (monouso) su questo PC.</summary>
    public static string UsedKeysPath => Path.Combine(DataDirectory, "used-keys.json");

    // Preferisci .jpg (emblema a risoluzione piena) rispetto al .png ridotto.
    public static string DefaultLogoPath => FirstExisting(
        Path.Combine(Root, "Assets", "logo.jpg"),
        Path.Combine(Root, "Assets", "logo.png")) ?? Path.Combine(Root, "Assets", "logo.jpg");

    public static string UserLogoPath => FirstExisting(
        Path.Combine(DataDirectory, "logo.jpg"),
        Path.Combine(DataDirectory, "logo.png")) ?? Path.Combine(DataDirectory, "logo.jpg");

    public static string OutputDirectory => Path.Combine(UserRoot, "Output");

    /// <summary>Staging folder for photos normalized to a common size on import.</summary>
    public static string ImportsDirectory => Path.Combine(DataDirectory, "Imports");

    /// <summary>Backup automatici .fotocrash prima di overwrite.</summary>
    public static string BackupsDirectory => Path.Combine(ProjectsDirectory, "Backup");

    public static string LogsDirectory => Path.Combine(UserRoot, "Logs");

    /// <summary>Vecchie cartelle accanto all'exe (migrazione una tantum).</summary>
    public static string LegacyProjectsDirectory => Path.Combine(Root, "Projects");
    public static string LegacyDataDirectory => Path.Combine(Root, "Data");
    public static string LegacyOutputDirectory => Path.Combine(Root, "Output");

    public static void EnsureDirectories()
    {
        Directory.CreateDirectory(ProjectsDirectory);
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(OutputDirectory);
        Directory.CreateDirectory(ImportsDirectory);
        Directory.CreateDirectory(BackupsDirectory);
        Directory.CreateDirectory(LogsDirectory);
        MigrateLegacyLayoutIfNeeded();
    }

    public static string ResolveLogoPath(string? configuredPath)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath) && File.Exists(configuredPath))
            return configuredPath;
        if (File.Exists(UserLogoPath))
            return UserLogoPath;
        if (File.Exists(DefaultLogoPath))
            return DefaultLogoPath;
        return string.Empty;
    }

    private static void MigrateLegacyLayoutIfNeeded()
    {
        try
        {
            // Settings: se non c'è ancora in LocalAppData, copia da exe\Data
            if (!File.Exists(SettingsPath))
            {
                var legacySettings = Path.Combine(LegacyDataDirectory, "settings.json");
                if (File.Exists(legacySettings))
                    File.Copy(legacySettings, SettingsPath, overwrite: false);
            }

            // Logo utente
            foreach (var name in new[] { "logo.jpg", "logo.png" })
            {
                var dest = Path.Combine(DataDirectory, name);
                var src = Path.Combine(LegacyDataDirectory, name);
                if (!File.Exists(dest) && File.Exists(src))
                    File.Copy(src, dest, overwrite: false);
            }

            // Progetti .fotocrash
            if (Directory.Exists(LegacyProjectsDirectory))
            {
                foreach (var file in Directory.GetFiles(LegacyProjectsDirectory, "*.fotocrash"))
                {
                    var dest = Path.Combine(ProjectsDirectory, Path.GetFileName(file));
                    if (!File.Exists(dest))
                        File.Copy(file, dest, overwrite: false);
                }
            }
        }
        catch
        {
            /* migrazione best-effort */
        }
    }

    private static string? FirstExisting(params string[] paths)
    {
        foreach (var path in paths)
        {
            if (File.Exists(path))
                return path;
        }

        return null;
    }
}
