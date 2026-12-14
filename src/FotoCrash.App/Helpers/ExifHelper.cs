using System.IO;
using System.Windows.Media.Imaging;

namespace FotoCrash.App.Helpers;

public static class ExifHelper
{
    /// <summary>Data scatto EXIF se presente, altrimenti LastWriteTime del file.</summary>
    public static DateTime GetCaptureOrFileTime(string path)
    {
        try
        {
            using var fs = File.OpenRead(path);
            var decoder = BitmapDecoder.Create(
                fs,
                BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile,
                BitmapCacheOption.None);
            if (decoder.Frames.Count > 0
                && decoder.Frames[0].Metadata is BitmapMetadata meta
                && meta.DateTaken is { Length: > 0 } taken
                && DateTime.TryParse(taken, out var dt))
                return dt;
        }
        catch
        {
            /* fallback file time */
        }

        try
        {
            return File.GetLastWriteTime(path);
        }
        catch
        {
            return DateTime.MinValue;
        }
    }
}
