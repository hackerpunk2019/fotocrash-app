using System.IO;
using System.Reflection;

namespace FotoCrash.App.Services;

/// <summary>
/// Imports header image from legacy PGFotoDoc Settings.bin next to the original program folder.
/// </summary>
public static class PgFotoDocLogoImporter
{
    public static string? TryImportBundledLogoFromLegacySettings(string destinationPath)
    {
        var settingsBin = FindLegacySettingsBin();
        if (settingsBin is null)
            return null;

        var exe = Path.Combine(Path.GetDirectoryName(settingsBin)!, "PGFotoDoc.exe");
        if (!File.Exists(exe))
            return null;

        try
        {
            var asm = Assembly.LoadFrom(exe);
            var aasType = asm.GetType("PGFotoDoc.AASUtility");
            var settingsType = asm.GetType("PGFotoDoc.ApplicationSettings");
            if (aasType is null || settingsType is null)
                return null;

            var method = aasType.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == "LoadFromFileCompressed" && m.IsGenericMethodDefinition);
            if (method is null)
                return null;

            var generic = method.MakeGenericMethod(settingsType);
            var settings = generic.Invoke(null, new object?[] { settingsBin, null, null });
            if (settings is null)
                return null;

            var imgProp = settingsType.GetProperty("ImmagineIntestazione");
            if (imgProp?.GetValue(settings) is not byte[] bytes || bytes.Length == 0)
                return null;

            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
            File.WriteAllBytes(destinationPath, bytes);
            return destinationPath;
        }
        catch
        {
            return null;
        }
    }

    public static string? FindLegacySettingsBin()
    {
        var candidates = new[]
        {
            Path.Combine(AppPaths.Root, "Settings.bin"),
            Path.Combine(AppPaths.Root, "..", "PhotoCrash", "Settings.bin"),
            Path.Combine(AppPaths.Root, "..", "FotoCrash", "Settings.bin"),
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Progetti", "PhotoCrash", "Settings.bin"),
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Progetti", "FotoCrash", "Settings.bin")
        };

        foreach (var path in candidates)
        {
            try
            {
                var full = Path.GetFullPath(path);
                if (File.Exists(full))
                    return full;
            }
            catch
            {
                /* ignore */
            }
        }

        return null;
    }
}