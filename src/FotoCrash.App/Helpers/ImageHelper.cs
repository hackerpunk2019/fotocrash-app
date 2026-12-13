using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FotoCrash.App.Helpers;

public static class ImageHelper
{
    /// <summary>Standard canvas for every imported photo (width × height).</summary>
    public const int StandardWidth = 1600;
    public const int StandardHeight = 1200;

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

    /// <summary>
    /// Fits the image into an exact canvas (letterbox), preserving aspect ratio.
    /// All imported photos share the same pixel size.
    /// </summary>
    public static byte[] NormalizeToCanvas(
        string path,
        int rotationDegrees,
        int canvasWidth = StandardWidth,
        int canvasHeight = StandardHeight,
        Color? background = null)
    {
        var source = LoadBitmap(path);
        var rotated = ApplyRotation(source, rotationDegrees);
        var fitted = FitOnCanvas(rotated, canvasWidth, canvasHeight, background ?? Colors.White);
        return ToJpegBytes(fitted);
    }

    public static byte[] LoadRotatedJpegBytes(string path, int rotationDegrees, int? maxWidth = 1600)
    {
        // Prefer uniform canvas so every photo has identical dimensions in the DOCX.
        var longSide = maxWidth is > 0 ? maxWidth.Value : StandardWidth;
        var width = longSide;
        var height = (int)Math.Round(longSide * (StandardHeight / (double)StandardWidth));
        return NormalizeToCanvas(path, rotationDegrees, width, height);
    }

    public static byte[] LoadForDocumentSlot(
        string path,
        int rotationDegrees,
        double widthCm,
        double heightCm,
        int dpi = 150,
        bool coverFill = true)
    {
        var canvasWidth = Math.Max(1, (int)Math.Round(widthCm / 2.54 * dpi));
        var canvasHeight = Math.Max(1, (int)Math.Round(heightCm / 2.54 * dpi));
        var source = LoadBitmap(path);
        var rotated = ApplyRotation(source, rotationDegrees);
        var fitted = coverFill
            ? CoverOnCanvas(rotated, canvasWidth, canvasHeight)
            : FitOnCanvas(rotated, canvasWidth, canvasHeight, Colors.White);
        return ToJpegBytes(fitted);
    }

    /// <summary>
    /// Riempie esattamente il canvas (cover/crop), così tutte le foto hanno la stessa misura senza bande.
    /// </summary>
    public static BitmapSource CoverOnCanvas(BitmapSource source, int canvasWidth, int canvasHeight)
    {
        var scale = Math.Max(
            canvasWidth / (double)source.PixelWidth,
            canvasHeight / (double)source.PixelHeight);
        var drawW = Math.Max(1, (int)Math.Round(source.PixelWidth * scale));
        var drawH = Math.Max(1, (int)Math.Round(source.PixelHeight * scale));
        var offsetX = (canvasWidth - drawW) / 2.0;
        var offsetY = (canvasHeight - drawH) / 2.0;

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, canvasWidth, canvasHeight));
            dc.DrawImage(source, new Rect(offsetX, offsetY, drawW, drawH));
        }

        var rtb = new RenderTargetBitmap(canvasWidth, canvasHeight, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }

    public static string WriteNormalizedJpeg(
        string sourcePath,
        string destinationPath,
        int rotationDegrees = 0,
        int canvasWidth = StandardWidth,
        int canvasHeight = StandardHeight)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        var bytes = NormalizeToCanvas(sourcePath, rotationDegrees, canvasWidth, canvasHeight);
        File.WriteAllBytes(destinationPath, bytes);
        return destinationPath;
    }

    public static BitmapSource FitOnCanvas(
        BitmapSource source,
        int canvasWidth,
        int canvasHeight,
        Color background)
    {
        var scale = Math.Min(
            canvasWidth / (double)source.PixelWidth,
            canvasHeight / (double)source.PixelHeight);
        var drawW = Math.Max(1, (int)Math.Round(source.PixelWidth * scale));
        var drawH = Math.Max(1, (int)Math.Round(source.PixelHeight * scale));
        var offsetX = (canvasWidth - drawW) / 2.0;
        var offsetY = (canvasHeight - drawH) / 2.0;

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(background), null, new Rect(0, 0, canvasWidth, canvasHeight));
            dc.DrawImage(source, new Rect(offsetX, offsetY, drawW, drawH));
        }

        var rtb = new RenderTargetBitmap(canvasWidth, canvasHeight, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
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
