using System.Reflection;

namespace FotoCrash.App.Helpers;

/// <summary>Crediti, versione e licenza dell'applicazione.</summary>
public static class AppInfo
{
    public const string ProductName = "PhotoCrash";
    public const string Developer = "PhD Curzi F.L";
    public const string SupportEmail = "serafin654@proton.me";
    public const string RepositoryUrl = "https://github.com/hackerpunk2019/fotocrash-app";
    public const string LicenseName = "Edizione Base gratuita + modulo Premium a chiave";
    public const string LicenseSummary =
        "Edizione Base (freeware): fascicolo fotografico sinistri. " +
        "Modulo Premium (danneggiamenti / verbali): chiave monouso intestata all'utente, validità 1 anno. " +
        "Richieste chiave (indicare e-mail/nominativo): " + SupportEmail + ". " +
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

    /// <summary>Testo licenza senza nota aggiornamenti (la UI mostra il link a parte).</summary>
    public static string CreditsDetailed =>
        $"{ProductName}  ·  versione {Version}\n" +
        $"Sviluppatore  ·  {Developer}\n" +
        $"Licenza  ·  {LicenseName}\n\n" +
        $"{LicenseSummary}\n\n" +
        $"Supporto chiavi  ·  {SupportEmail}";

    /// <summary>Apre il repository nel browser predefinito.</summary>
    public static void OpenRepositoryInBrowser()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = RepositoryUrl,
                UseShellExecute = true
            });
            return;
        }
        catch
        {
            /* fallback sotto */
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/c start \"\" \"" + RepositoryUrl + "\"",
                CreateNoWindow = true,
                UseShellExecute = false
            });
            return;
        }
        catch
        {
            /* fallback sotto */
        }

        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = RepositoryUrl,
            UseShellExecute = true
        });
    }
}
