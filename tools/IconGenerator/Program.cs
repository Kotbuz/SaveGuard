using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SaveGuard.IconGenerator;

/// <summary>
/// Рендерит векторный логотип SaveGuard (дискета со щитом) в многоразмерный .ico.
/// </summary>
public static class Program
{
    private static readonly int[] Sizes = { 16, 32, 48, 64, 128, 256 };

    [STAThread]
    public static int Main(string[] args)
    {
        var outputPath = args.Length > 0
            ? args[0]
            : Path.Combine("src", "SaveGuard.App", "saveguard.ico");

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);

        var pngs = new List<(int Size, byte[] Data)>();
        foreach (var size in Sizes)
        {
            pngs.Add((size, RenderPng(size)));
        }

        WriteIco(outputPath, pngs);
        Console.WriteLine($"ICO создан: {Path.GetFullPath(outputPath)} ({new FileInfo(outputPath).Length} байт)");
        return 0;
    }

    private static byte[] RenderPng(int size)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(size / 256.0, size / 256.0));
            DrawLogo(dc);
            dc.Pop();
        }

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var ms = new MemoryStream();
        encoder.Save(ms);
        return ms.ToArray();
    }

    private static void DrawLogo(DrawingContext dc)
    {
        var diskBrush = new LinearGradientBrush(
            Color.FromRgb(0x1E, 0x29, 0x3B), Color.FromRgb(0x0F, 0x17, 0x2A),
            new Point(36.0 / 256, 36.0 / 256), new Point(188.0 / 256, 188.0 / 256));
        var shieldBrush = new LinearGradientBrush(
            Color.FromRgb(0x3B, 0x82, 0xF6), Color.FromRgb(0x1D, 0x4E, 0xD8),
            new Point(128.0 / 256, 108.0 / 256), new Point(216.0 / 256, 228.0 / 256));

        var white = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
        var dark = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A));
        var gray = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));

        // Диск
        dc.DrawGeometry(diskBrush, null, ParsePath(
            "M52 36H156L188 68V172C188 180.837 180.837 188 172 188H52C43.1634 188 36 180.837 36 172V52C36 43.1634 43.1634 36 52 36Z"));

        // Шторка
        dc.DrawRoundedRectangle(white, null, new Rect(68, 36, 76, 48), 6, 6);
        dc.DrawRoundedRectangle(dark, null, new Rect(122, 44, 12, 32), 3, 3);

        // Наклейка
        dc.DrawRoundedRectangle(white, null, new Rect(60, 108, 104, 64), 6, 6);
        var linePen = new Pen(gray, 6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawLine(linePen, new Point(76, 128), new Point(132, 128));
        dc.DrawLine(linePen, new Point(76, 146), new Point(116, 146));

        // Белая высечка
        dc.DrawGeometry(Brushes.White, null, ParsePath(
            "M172 100L224 120V162C224 198 201 224 172 236C143 224 120 198 120 162V120L172 100Z"));

        // Щит
        dc.DrawGeometry(shieldBrush, null, ParsePath(
            "M172 108L216 125V161C216 192 196 215 172 226C148 215 128 192 128 161V125L172 108Z"));

        // Галочка
        var checkPen = new Pen(Brushes.White, 9)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round,
        };
        dc.DrawGeometry(null, checkPen, ParsePath("M155 166L167 178L191 152"));
    }

    private static Geometry ParsePath(string data) =>
        Geometry.Parse(data);

    private static void WriteIco(string path, List<(int Size, byte[] Data)> images)
    {
        using var fs = File.Create(path);
        using var bw = new BinaryWriter(fs);

        bw.Write((ushort)0);              // reserved
        bw.Write((ushort)1);              // type = icon
        bw.Write((ushort)images.Count);   // count

        var offset = 6 + (16 * images.Count);
        foreach (var (size, data) in images)
        {
            bw.Write((byte)(size >= 256 ? 0 : size)); // width
            bw.Write((byte)(size >= 256 ? 0 : size)); // height
            bw.Write((byte)0);            // palette
            bw.Write((byte)0);            // reserved
            bw.Write((ushort)1);          // planes
            bw.Write((ushort)32);         // bpp
            bw.Write((uint)data.Length);  // size
            bw.Write((uint)offset);       // offset
            offset += data.Length;
        }

        foreach (var (_, data) in images)
        {
            bw.Write(data);
        }
    }
}
