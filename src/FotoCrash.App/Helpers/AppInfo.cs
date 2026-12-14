using System.Reflection;

namespace FotoCrash.App.Helpers;

/// <summary>Crediti, versione e licenza dell'applicazione.</summary>
public static class AppInfo
{
    public const string ProductName = "PhotoCrash";
    public const string Developer = "PhD Curzi F.L";
    public const string SupportEmail = "serafin654@proton.me";
    /// <summary>Contatto fisso per segnalazioni, bug e richieste chiave.</summary>
    public const string ReportsEmail = SupportEmail;
    public const string RepositoryUrl = "https://github.com/hackerpunk2019/fotocrash-app";
    /// <summary>Pagina download (ZIP/RAR portable), non il codice sorgente.</summary>
    public const string ReleasesUrl = "https://github.com/hackerpunk2019/fotocrash-app/releases";
    /// <summary>Etichetta UI accanto al link Releases dopo ogni commit/fix.</summary>
    public const string UpdateFixLabel = "Update fix";
    public const string LicenseName = "Edizione Base gratuita + modulo Premium a chiave";
    public const string LicenseSummary =
        "Edizione Base (freeware): fascicolo fotografico sinistri. " +
        "Modulo Premium (fascicolo reati / verbali): chiave monouso intestata all'utente, validità 1 anno. " +
        "Segnalazioni / bug / richiesta chiave di licenza: " + ReportsEmail + ". " +
        "Vietata la rivendita come prodotto a pagamento senza autorizzazione dell'autore.";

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
        $"{ProductName} v{Version} — {Developer}";

    /// <summary>Riga crediti Home: sempre include mail Serafin per segnalazioni/bug.</summary>
    public static string CreditsFooter =>
        $"{CreditsLine}  ·  {LicenseName}  ·  Segnalazioni / bug / richiesta chiave di licenza: {ReportsEmail}";

    /// <summary>Testo licenza senza nota aggiornamenti (la UI mostra il link a parte).</summary>
    public static string CreditsDetailed =>
        $"{ProductName}  ·  versione {Version}\n" +
        $"Sviluppatore  ·  {Developer}\n" +
        $"Licenza  ·  {LicenseName}\n\n" +
        $"{LicenseSummary}\n\n" +
        $"Segnalazioni / bug / richiesta chiave di licenza  ·  {ReportsEmail}";

    /// <summary>Apre la pagina aggiornamenti (Releases) nel browser predefinito.</summary>
    public static void OpenRepositoryInBrowser() => OpenUrl(ReleasesUrl);

    public static void OpenUrl(string url)
    {
        // Preferisci shell execute sull'URL (associazione browser).
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
            return;
        }
        catch
        {
            /* fallback */
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/c start \"\" \"" + url.Replace("\"", "") + "\"",
                CreateNoWindow = true,
                UseShellExecute = false
            });
            return;
        }
        catch
        {
            /* fallback */
        }

        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = url,
            UseShellExecute = true
        });
    }
}
