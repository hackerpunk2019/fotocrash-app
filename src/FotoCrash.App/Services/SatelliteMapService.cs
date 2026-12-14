using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FotoCrash.App.Helpers;

namespace FotoCrash.App.Services;

/// <summary>
/// Geocoding (Nominatim) + mosaico tile satellitari (Google Maps, fallback Esri).
/// </summary>
public sealed class SatelliteMapService
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("PhotoCrash/1.0 (FotoCrash desktop; fascicoli fotografici)");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/json,image/*,*/*");
        return c;
    }

    public async Task<(double Lat, double Lon, string DisplayName)> GeocodeAsync(
        string query,
        CancellationToken ct = default)
    {
        var url =
            "https://nominatim.openstreetmap.org/search?format=json&limit=1&addressdetails=0&q=" +
            Uri.EscapeDataString(query);

        using var resp = await Http.GetAsync(url, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
        if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() == 0)
            throw new InvalidOperationException(
                "Indirizzo non trovato. Compila via, nr. e comune in Dettagli contenuto.");

        var first = doc.RootElement[0];
        var lat = double.Parse(first.GetProperty("lat").GetString()!, CultureInfo.InvariantCulture);
        var lon = double.Parse(first.GetProperty("lon").GetString()!, CultureInfo.InvariantCulture);
        var name = first.TryGetProperty("display_name", out var dn)
            ? dn.GetString() ?? query
            : query;
        return (lat, lon, name);
    }

    /// <summary>Scarica mosaico Google Maps (livello lyrs) e salva JPEG normalizzato.</summary>
    public async Task<string> DownloadSatelliteJpegAsync(
        double lat,
        double lon,
        string destinationPath,
        string mapLayer = "s",
        int zoom = 20,
        int tilesAcross = 3,
        int tilesDown = 3,
        CancellationToken ct = default)
    {
        // Zoom 19–20 = dettaglio edificio/incrocio sul punto geocodificato.
        zoom = Math.Clamp(zoom, 14, 21);
        tilesAcross = Math.Clamp(tilesAcross, 2, 5);
        tilesDown = Math.Clamp(tilesDown, 2, 5);
        var lyrs = string.IsNullOrWhiteSpace(mapLayer) ? "s" : mapLayer.Trim();

        LonLatToTile(lon, lat, zoom, out var centerX, out var centerY);
        var startX = centerX - tilesAcross / 2;
        var startY = centerY - tilesDown / 2;
        const int tileSize = 256;

        var tileBytes = new byte[tilesDown * tilesAcross][];
        for (var ty = 0; ty < tilesDown; ty++)
        {
            for (var tx = 0; tx < tilesAcross; tx++)
            {
                var i = ty * tilesAcross + tx;
                tileBytes[i] = await DownloadTileBytesAsync(zoom, startX + tx, startY + ty, lyrs, ct)
                    .ConfigureAwait(false);
            }
        }

        BitmapSource mosaic;
        if (Application.Current?.Dispatcher is { } dispatcher
            && !dispatcher.CheckAccess())
        {
            mosaic = await dispatcher.InvokeAsync(
                () => ComposeMosaic(tileBytes, tilesAcross, tilesDown, tileSize));
        }
        else
        {
            mosaic = ComposeMosaic(tileBytes, tilesAcross, tilesDown, tileSize);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        var covered = ImageHelper.CoverOnCanvas(
            mosaic, ImageHelper.StandardWidth, ImageHelper.StandardHeight);
        File.WriteAllBytes(destinationPath, ImageHelper.ToJpegBytes(covered, quality: 92));
        return destinationPath;
    }

    private static BitmapSource ComposeMosaic(
        byte[]?[] tileBytes,
        int tilesAcross,
        int tilesDown,
        int tileSize)
    {
        var width = tilesAcross * tileSize;
        var height = tilesDown * tileSize;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, width, height));
            for (var ty = 0; ty < tilesDown; ty++)
            {
                for (var tx = 0; tx < tilesAcross; tx++)
                {
                    var bytes = tileBytes[ty * tilesAcross + tx];
                    if (bytes is null || bytes.Length < 64)
                        continue;
                    var bmp = DecodeBitmap(bytes);
                    dc.DrawImage(bmp, new Rect(tx * tileSize, ty * tileSize, tileSize, tileSize));
                }
            }
        }

        var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }

    private async Task<byte[]?> DownloadTileBytesAsync(
        int z, int x, int y, string lyrs, CancellationToken ct)
    {
        var n = 1 << z;
        x = ((x % n) + n) % n;
        if (y < 0 || y >= n)
            return null;

        // Google Maps levels: s sat, y hybrid, m roadmap, t terrain.
        var urls = new List<string>
        {
            $"https://mt1.google.com/vt/lyrs={lyrs}&x={x}&y={y}&z={z}",
            $"https://mt0.google.com/vt/lyrs={lyrs}&x={x}&y={y}&z={z}",
            $"https://mt2.google.com/vt/lyrs={lyrs}&x={x}&y={y}&z={z}"
        };

        // Solo per satellitare puro: fallback Esri se Google non risponde.
        if (lyrs.Equals("s", StringComparison.OrdinalIgnoreCase))
        {
            urls.Add(
                $"https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}");
        }

        foreach (var url in urls)
        {
            try
            {
                using var resp = await Http.GetAsync(url, ct).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode)
                    continue;
                var bytes = await resp.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
                if (bytes.Length >= 64)
                    return bytes;
            }
            catch
            {
                // prova URL successivo
            }
        }

        return null;
    }

    private static BitmapSource DecodeBitmap(byte[] bytes)
    {
        using var ms = new MemoryStream(bytes);
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.StreamSource = ms;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    private static void LonLatToTile(double lon, double lat, int zoom, out int x, out int y)
    {
        lat = Math.Clamp(lat, -85.05112878, 85.05112878);
        var n = 1 << zoom;
        x = (int)Math.Floor((lon + 180.0) / 360.0 * n);
        var latRad = lat * Math.PI / 180.0;
        y = (int)Math.Floor(
            (1.0 - Math.Log(Math.Tan(latRad) + 1.0 / Math.Cos(latRad)) / Math.PI) / 2.0 * n);
    }
}
