using System.Reflection;

namespace FotoCrash.App.Helpers;

/// <summary>Crediti, versione e repository dell'applicazione.</summary>
public static class AppInfo
{
    public const string ProductName = "FotoCrash";
    public const string Developer = "Phd Curzi Fernando Lucio";
    public const string RepositoryUrl = "https://github.com/hackerpunk2019/fotocrash-app";
    public const string UpdatesNote =
        "Per verificare gli aggiornamenti vai sul repository: " + RepositoryUrl;

    public static string Version
    {
        get
        {
            var asm = Assembly.GetExecutingAssembly();
            var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(info))
            {
                var plus = info.IndexOf('+');
                return plus > 0 ? info[..plus] : info;
            }

            return asm.GetName().Version?.ToString(3) ?? "1.0.0";
        }
    }

    public static string CreditsLine =>
        $"{ProductName} v{Version} — Sviluppato da {Developer}";

    public static string CreditsDetailed =>
        $"{ProductName} versione {Version}\n" +
        $"Sviluppatore: {Developer}\n\n" +
        UpdatesNote;
}
