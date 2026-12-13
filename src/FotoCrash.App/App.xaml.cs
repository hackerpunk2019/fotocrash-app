using System.Windows;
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

        base.OnStartup(e);
        var main = new MainWindow();
        MainWindow = main;
        main.Show();
    }
}
