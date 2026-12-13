using System.IO;
using System.Text.Json;
using FotoCrash.App.Models;

namespace FotoCrash.App.Services;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public SettingsStore()
    {
        AppPaths.EnsureDirectories();
        MigrateFromAppDataIfNeeded();
    }

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(AppPaths.SettingsPath))
                return CreateDefaults();

            var json = File.ReadAllText(AppPaths.SettingsPath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? CreateDefaults();
            NormalizeLogo(settings);
            return settings;
        }
        catch
        {
            return CreateDefaults();
        }
    }

    public void Save(AppSettings settings)
    {
        AppPaths.EnsureDirectories();
        NormalizeLogo(settings);
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(AppPaths.SettingsPath, json);
    }

    public string EnsureLogoAvailable(AppSettings? settings = null)
    {
        settings ??= Load();
        var path = AppPaths.ResolveLogoPath(settings.HeaderImagePath);
        if (string.IsNullOrEmpty(path))
        {
            EnsureBundledOrLegacyLogo();
            path = AppPaths.ResolveLogoPath(null);
            if (!string.IsNullOrEmpty(path))
            {
                settings.HeaderImagePath = path;
                Save(settings);
            }
        }

        return path;
    }

    public string ImportLogo(string sourcePath)
    {
        AppPaths.EnsureDirectories();
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("Logo non trovato.", sourcePath);

        var ext = Path.GetExtension(sourcePath);
        if (string.IsNullOrWhiteSpace(ext))
            ext = ".jpg";

        var dest = Path.Combine(AppPaths.DataDirectory, "logo" + ext.ToLowerInvariant());
        File.Copy(sourcePath, dest, overwrite: true);
        // Keep also logo.jpg for stable default resolution when possible
        if (!string.Equals(dest, AppPaths.UserLogoPath, StringComparison.OrdinalIgnoreCase))
        {
            try { File.Copy(sourcePath, AppPaths.UserLogoPath, overwrite: true); } catch { /* ignore */ }
        }

        return dest;
    }

    private AppSettings CreateDefaults()
    {
        var s = new AppSettings();
        EnsureBundledOrLegacyLogo();
        var logo = AppPaths.ResolveLogoPath(null);
        if (!string.IsNullOrEmpty(logo))
            s.HeaderImagePath = logo;
        return s;
    }

    private static void EnsureBundledOrLegacyLogo()
    {
        AppPaths.EnsureDirectories();
        if (File.Exists(AppPaths.UserLogoPath))
            return;

        if (File.Exists(AppPaths.DefaultLogoPath))
        {
            File.Copy(AppPaths.DefaultLogoPath, AppPaths.UserLogoPath, overwrite: true);
            return;
        }

        PgFotoDocLogoImporter.TryImportBundledLogoFromLegacySettings(AppPaths.UserLogoPath);
    }

    private static void NormalizeLogo(AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.HeaderImagePath) || !File.Exists(settings.HeaderImagePath))
        {
            settings.HeaderImagePath = AppPaths.ResolveLogoPath(null);
        }
    }

    private void MigrateFromAppDataIfNeeded()
    {
        if (File.Exists(AppPaths.SettingsPath))
            return;

        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var legacy = Path.Combine(appData, "PhotoCrash", "settings.json");
        if (!File.Exists(legacy))
            legacy = Path.Combine(appData, "FotoCrash", "settings.json");
        if (!File.Exists(legacy))
            return;

        try
        {
            AppPaths.EnsureDirectories();
            var json = File.ReadAllText(legacy);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();

            if (!string.IsNullOrWhiteSpace(settings.HeaderImagePath) && File.Exists(settings.HeaderImagePath))
            {
                settings.HeaderImagePath = ImportLogo(settings.HeaderImagePath);
            }
            else if (File.Exists(AppPaths.DefaultLogoPath))
            {
                File.Copy(AppPaths.DefaultLogoPath, AppPaths.UserLogoPath, overwrite: true);
                settings.HeaderImagePath = AppPaths.UserLogoPath;
            }

            // Drop external recent paths; projects are managed internally now
            Save(settings);
        }
        catch
        {
            /* ignore migration errors */
        }
    }
}
