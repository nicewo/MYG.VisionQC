using System.Drawing;
using System.Drawing.Imaging;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

// Generates synthetic 640x480 frames for Demo mode:
//   dark part body (x 200..440, y 120..360), a bright 30x30 hole, a 4 px guide rail at y 150..153,
//   and a QR code "MYG-001" on the right.
// Usage: dotnet run --project tools/SampleGen [outputFolder]   (default: samples/Demo/cam0)

const int Width = 640;
const int Height = 480;
const string QrText = "MYG-001";

string outDir = args.Length > 0 ? args[0] : Path.Combine("samples", "Demo", "cam0");
Directory.CreateDirectory(outDir);

// name, top-edge tilt in px (right end lower than left end), hole present?
var frames = new[]
{
    (Name: "frame_001.png", Tilt: 0, Hole: true),   // OK
    (Name: "frame_002.png", Tilt: 4, Hole: true),   // OK, slight edge tilt
    (Name: "frame_003.png", Tilt: 0, Hole: false),  // NOK: hole filled with dark material
};

foreach (var f in frames)
{
    string path = Path.Combine(outDir, f.Name);
    Render(path, f.Tilt, f.Hole);
    Console.WriteLine($"Wrote {Path.GetFullPath(path)}");
}

static void Render(string path, int tilt, bool hole)
{
    using var bmp = new Bitmap(Width, Height, PixelFormat.Format24bppRgb);
    using var g = Graphics.FromImage(bmp);
    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
    g.Clear(Color.FromArgb(200, 200, 200));

    using var dark = new SolidBrush(Color.FromArgb(45, 45, 45));

    // Thin dark guide rail (4 px) left of the part; provides the GapRunL edge.
    g.FillRectangle(dark, 60, 150, 131, 4);

    // Dark part body (bottom edge optionally tilted).
    g.FillPolygon(dark, new[]
    {
        new Point(200, 120),
        new Point(440, 120),
        new Point(440, 360 + tilt),
        new Point(200, 360),
    });

    // Bright hole inside the part; NOK frame fills it with dark material.
    if (hole)
    {
        using var brightHole = new SolidBrush(Color.FromArgb(200, 200, 200));
        g.FillRectangle(brightHole, 300, 200, 30, 30);
    }

    // QR code on a white label, right side of the image.
    const int qrSize = 110;
    const int qrX = 480;
    const int qrY = 300;
    using (var label = new SolidBrush(Color.White))
        g.FillRectangle(label, qrX - 6, qrY - 6, qrSize + 12, qrSize + 12);

    var writer = new QRCodeWriter();
    BitMatrix matrix = writer.encode(
        QrText,
        BarcodeFormat.QR_CODE,
        qrSize,
        qrSize,
        new Dictionary<EncodeHintType, object> { [EncodeHintType.MARGIN] = 0 });

    using (var black = new SolidBrush(Color.Black))
    {
        for (int y = 0; y < matrix.Height; y++)
            for (int x = 0; x < matrix.Width; x++)
                if (matrix[x, y])
                    g.FillRectangle(black, qrX + x, qrY + y, 1, 1);
    }

    bmp.Save(path, ImageFormat.Png);
}
