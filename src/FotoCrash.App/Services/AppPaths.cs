using System.IO;

namespace FotoCrash.App.Services;

public static class AppPaths
{
    public static string Root => AppContext.BaseDirectory;

    public static string ProjectsDirectory => Path.Combine(Root, "Projects");

    public static string DataDirectory => Path.Combine(Root, "Data");

    public static string SettingsPath => Path.Combine(DataDirectory, "settings.json");

    public static string DefaultLogoPath => Path.Combine(Root, "Assets", "logo.jpg");

    public static string UserLogoPath => Path.Combine(DataDirectory, "logo.jpg");

    public static string OutputDirectory => Path.Combine(Root, "Output");

    public static string TemplatesDirectory => Path.Combine(Root, "Assets", "Templates");

    public static string VerbaliDirectory => Path.Combine(TemplatesDirectory, Models.VerbaleCatalog.FolderName);

    public static string ResolveTemplatePath(string relativeToTemplates) =>
        Path.Combine(TemplatesDirectory, relativeToTemplates);

    public static void EnsureDirectories()
    {
        Directory.CreateDirectory(ProjectsDirectory);
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(OutputDirectory);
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
}
