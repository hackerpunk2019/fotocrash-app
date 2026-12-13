using System.IO;
using System.Windows.Media.Imaging;

namespace FotoCrash.App.Helpers;

public static class AppAssets
{
    public static string IconPath => Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
    public static string BrandPath => Path.Combine(AppContext.BaseDirectory, "Assets", "app-brand.png");

    public static BitmapImage? LoadBitmap(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return null;

        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.UriSource = new Uri(path, UriKind.Absolute);
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    public static BitmapFrame? LoadIconFrame(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return null;

        return BitmapFrame.Create(new Uri(path, UriKind.Absolute), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
    }
}
