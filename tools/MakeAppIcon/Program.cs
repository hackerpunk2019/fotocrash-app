using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

static Bitmap Load(string path) => (Bitmap)Image.FromFile(path);

static Bitmap CropOpaqueContent(Bitmap src, byte alphaThreshold = 8)
{
    var w = src.Width;
    var h = src.Height;
    var minX = w;
    var minY = h;
    var maxX = 0;
    var maxY = 0;
    var found = false;

    for (var y = 0; y < h; y++)
    {
        for (var x = 0; x < w; x++)
        {
            var c = src.GetPixel(x, y);
            if (c.A <= alphaThreshold)
                continue;
            found = true;
            if (x < minX) minX = x;
            if (y < minY) minY = y;
            if (x > maxX) maxX = x;
            if (y > maxY) maxY = y;
        }
    }

    if (!found)
        return new Bitmap(src);

    // Pad slightly and force square canvas.
    var pad = 4;
    minX = Math.Max(0, minX - pad);
    minY = Math.Max(0, minY - pad);
    maxX = Math.Min(w - 1, maxX + pad);
    maxY = Math.Min(h - 1, maxY + pad);

    var contentW = maxX - minX + 1;
    var contentH = maxY - minY + 1;
    var side = Math.Max(contentW, contentH);
    var square = new Bitmap(side, side, PixelFormat.Format32bppArgb);
    using var g = Graphics.FromImage(square);
    g.Clear(Color.Transparent);
    g.DrawImage(
        src,
        (side - contentW) / 2,
        (side - contentH) / 2,
        new Rectangle(minX, minY, contentW, contentH),
        GraphicsUnit.Pixel);
    return square;
}

static Bitmap ResizeSquare(Bitmap src, int size)
{
    var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
    using var g = Graphics.FromImage(bmp);
    g.Clear(Color.Transparent);
    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
    g.SmoothingMode = SmoothingMode.HighQuality;
    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    g.CompositingMode = CompositingMode.SourceOver;
    g.DrawImage(src, 0, 0, size, size);
    return bmp;
}

static byte[] ToPngBytes(Bitmap bmp)
{
    using var ms = new MemoryStream();
    bmp.Save(ms, ImageFormat.Png);
    return ms.ToArray();
}

static void WriteIco(string path, IReadOnlyList<(int Size, byte[] Png)> images)
{
    using var fs = File.Create(path);
    using var bw = new BinaryWriter(fs);
    bw.Write((ushort)0);
    bw.Write((ushort)1);
    bw.Write((ushort)images.Count);

    var offset = 6 + (16 * images.Count);
    for (var i = 0; i < images.Count; i++)
    {
        var size = images[i].Size;
        bw.Write((byte)(size >= 256 ? 0 : size));
        bw.Write((byte)(size >= 256 ? 0 : size));
        bw.Write((byte)0);
        bw.Write((byte)0);
        bw.Write((ushort)1);
        bw.Write((ushort)32);
        bw.Write(images[i].Png.Length);
        bw.Write(offset);
        offset += images[i].Png.Length;
    }

    foreach (var img in images)
        bw.Write(img.Png);
}

var assets = args.Length > 0
    ? args[0]
    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "FotoCrash.App", "Assets"));

var sourceArg = args.Length > 1 ? args[1] : null;
var srcIcon = !string.IsNullOrWhiteSpace(sourceArg) && File.Exists(sourceArg)
    ? sourceArg
    : Path.Combine(assets, "app-icon-source.png");

if (!File.Exists(srcIcon))
    srcIcon = Path.Combine(assets, "app-icon-source.jpg");
if (!File.Exists(srcIcon))
    throw new FileNotFoundException("Icon source missing", srcIcon);

using var raw = Load(srcIcon);
using var cropped = CropOpaqueContent(raw);
var sizes = new[] { 16, 24, 32, 48, 64, 128, 256 };
var pngs = new List<(int, byte[])>();
foreach (var s in sizes)
{
    using var resized = ResizeSquare(cropped, s);
    pngs.Add((s, ToPngBytes(resized)));
}

var icoPath = Path.Combine(assets, "app.ico");
WriteIco(icoPath, pngs);
Console.WriteLine($"Wrote {icoPath} from {srcIcon}");

using (var png256 = ResizeSquare(cropped, 256))
    png256.Save(Path.Combine(assets, "app-icon.png"), ImageFormat.Png);

Console.WriteLine("Done.");
