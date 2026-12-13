using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FotoCrash.App.Helpers;

public static class ImageHelper
{
    public static BitmapImage LoadBitmap(string path, int decodePixelWidth = 0)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.UriSource = new Uri(path, UriKind.Absolute);
        if (decodePixelWidth > 0)
            bmp.DecodePixelWidth = decodePixelWidth;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    public static BitmapSource ApplyRotation(BitmapSource source, int degrees)
    {
        degrees = Normalize(degrees);
        if (degrees == 0)
            return source;

        var transform = new RotateTransform(degrees);
        var rotated = new TransformedBitmap(source, transform);
        rotated.Freeze();
        return rotated;
    }

    public static byte[] ToJpegBytes(BitmapSource source, int quality = 90)
    {
        var encoder = new JpegBitmapEncoder { QualityLevel = quality };
        encoder.Frames.Add(BitmapFrame.Create(source));
        using var ms = new MemoryStream();
        encoder.Save(ms);
        return ms.ToArray();
    }

    public static byte[] LoadRotatedJpegBytes(string path, int rotationDegrees, int? maxWidth = 1600)
    {
        var source = LoadBitmap(path);
        var rotated = ApplyRotation(source, rotationDegrees);
        if (maxWidth is > 0 && rotated.PixelWidth > maxWidth.Value)
        {
            double scale = (double)maxWidth.Value / rotated.PixelWidth;
            var scaled = new TransformedBitmap(rotated, new ScaleTransform(scale, scale));
            scaled.Freeze();
            rotated = scaled;
        }

        return ToJpegBytes(rotated);
    }

    public static int Normalize(int degrees)
    {
        degrees %= 360;
        if (degrees < 0) degrees += 360;
        return degrees switch
        {
            90 or 180 or 270 => degrees,
            _ => 0
        };
    }
}
