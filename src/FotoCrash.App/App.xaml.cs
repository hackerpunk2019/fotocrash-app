using System.Windows;
using System.Windows.Threading;
using FotoCrash.App.Helpers;

namespace FotoCrash.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        if (e.Args.Any(a => string.Equals(a, "--smoke-test", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                var code = SmokeTest.Run();
                Shutdown(code);
            }
            catch (Exception ex)
            {
                try
                {
                    System.IO.File.WriteAllText(
                        System.IO.Path.Combine(AppContext.BaseDirectory, "smoke-last.txt"),
                        "FAIL\n" + ex);
                }
                catch { /* ignore */ }
                Shutdown(1);
            }

            return;
        }

        if (e.Args.Any(a => string.Equals(a, "--regression", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                var cyclesArg = e.Args.SkipWhile(a =>
                        !string.Equals(a, "--regression", StringComparison.OrdinalIgnoreCase))
                    .Skip(1)
                    .FirstOrDefault();
                var cycles = int.TryParse(cyclesArg, out var n) && n > 0 ? n : 3;
                var code = RegressionSuite.Run(cycles);
                Shutdown(code);
            }
            catch (Exception ex)
            {
                try
                {
                    System.IO.File.WriteAllText(
                        System.IO.Path.Combine(AppContext.BaseDirectory, "regression-last.txt"),
                        "FAIL\n" + ex);
                }
                catch { /* ignore */ }
                Shutdown(1);
            }

            return;
        }

        // Autore: PHOTOCRASH_LICENSE_ADMIN=1 PhotoCrash.exe --gen-license <email-o-utente> [N]
        if (e.Args.Any(a => string.Equals(a, "--gen-license", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                var admin = Environment.GetEnvironmentVariable("PHOTOCRASH_LICENSE_ADMIN");
                if (!string.Equals(admin, "1", StringComparison.Ordinal))
                {
                    System.IO.File.WriteAllText(
                        System.IO.Path.Combine(AppContext.BaseDirectory, "license-gen.txt"),
                        "Negato: imposta PHOTOCRASH_LICENSE_ADMIN=1");
                    Shutdown(2);
                    return;
                }

                var rest = e.Args.SkipWhile(a =>
                        !string.Equals(a, "--gen-license", StringComparison.OrdinalIgnoreCase))
                    .Skip(1)
                    .ToList();
                var userId = rest.ElementAtOrDefault(0);
                var countArg = rest.ElementAtOrDefault(1);
                if (string.IsNullOrWhiteSpace(userId) || int.TryParse(userId, out _))
                {
                    System.IO.File.WriteAllText(
                        System.IO.Path.Combine(AppContext.BaseDirectory, "license-gen.txt"),
                        "Uso: --gen-license <email-o-utente> [N]\n" +
                        "Esempio: --gen-license mario.rossi@email.it 1");
                    Shutdown(3);
                    return;
                }

                var count = int.TryParse(countArg, out var n) && n > 0 ? Math.Min(n, 50) : 1;
                var lines = new System.Collections.Generic.List<string>
                {
                    $"# PhotoCrash license keys — {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC",
                    "# Feature: DANN · Validity: 1 year · Single-use · Bound to user",
                    $"# User: {userId}",
                    $"# Support: {Services.LicenseService.SupportEmail}",
                    ""
                };
                for (var i = 0; i < count; i++)
                    lines.Add(Services.LicenseService.GenerateKey(userId));

                var outPath = System.IO.Path.Combine(AppContext.BaseDirectory, "license-gen.txt");
                System.IO.File.WriteAllLines(outPath, lines);
                Shutdown(0);
            }
            catch (Exception ex)
            {
                try
                {
                    System.IO.File.WriteAllText(
                        System.IO.Path.Combine(AppContext.BaseDirectory, "license-gen.txt"),
                        "FAIL\n" + ex);
                }
                catch { /* ignore */ }
                Shutdown(1);
            }

            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        base.OnStartup(e);
        var main = new MainWindow();
        MainWindow = main;
        main.Show();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            "Si è verificato un errore imprevisto:\n\n" + e.Exception.Message,
            "PhotoCrash",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }

    private static void OnDomainUnhandledException(object? sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is not Exception ex)
            return;
        try
        {
            MessageBox.Show(
                "Errore critico:\n\n" + ex.Message,
                "PhotoCrash",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        catch { /* ignore */ }
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
    }
}
