// EN: Checks on a drawn cartoon face. Reference numbers come from the original libfacedetection C++ code on the same pixels.
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using RetroBatMarqueeManager.Application.Services;

int failures = 0;
void Check(string what, bool ok, string detail) { Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}: {detail}"); if (!ok) failures++; }

// 1. Detector: same answer as the original.
var pic = Draw(640, 360, 320, 90, 40, false);
FaceDetector.Detect(pic, 640, 360, 0.45f);
var clock = System.Diagnostics.Stopwatch.StartNew();
var found = FaceDetector.Detect(pic, 640, 360, 0.45f);
clock.Stop();
var best = found.OrderByDescending(f => f.Score).FirstOrDefault();
Check("detector", Math.Abs(best.Score - 0.895) < 0.015 && Math.Abs(best.X - 290.5) < 2 && Math.Abs(best.Y - 47.5) < 2 && Math.Abs(best.W - 62.5) < 2 && Math.Abs(best.H - 86.5) < 2,
    $"{best} in {clock.ElapsedMilliseconds} ms");
Check("flat picture has no face", FaceDetector.Detect(Enumerable.Repeat((byte)90, 640 * 360 * 3).ToArray(), 640, 360, 0.45f).Count == 0, "");

// 2. The app's real placement method, from a file on disk.
Place("plain", false, 48);
Place("busy lower half", true, 48);

Console.WriteLine(failures == 0 ? "All checks passed." : $"{failures} check(s) failed.");
return failures == 0 ? 0 : 1;

void Place(string name, bool busy, double expectedTop)
{
    string file = Path.Combine(Path.GetTempPath(), $"facecheck-{busy}.png");
    var px = Draw(1920, 1080, 960, 270, 120, busy);
    using (var bmp = new Bitmap(1920, 1080, PixelFormat.Format24bppRgb))
    {
        var d = bmp.LockBits(new Rectangle(0, 0, 1920, 1080), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
        for (int y = 0; y < 1080; y++) Marshal.Copy(px, y * 5760, d.Scan0 + y * d.Stride, 5760);
        bmp.UnlockBits(d);
        bmp.Save(file, ImageFormat.Png);
    }
    var service = (ImageConversionService)RuntimeHelpers.GetUninitializedObject(typeof(ImageConversionService));
    var log = new ListLogger();
    typeof(ImageConversionService).GetField("_logger", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(service, log);
    int dy = (int)typeof(ImageConversionService).GetMethod("ComputeAutoAnchorOffsetY", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(service, new object[] { file, 1920, 540 })!;
    double top = 270 - dy;
    Check($"placement ({name})", Math.Abs(top - expectedTop) < 20 && log.Lines.Any(l => l.Contains("faces: 1")), $"top {top}, expected about {expectedTop}. {string.Join(" | ", log.Lines)}");
}

static byte[] Draw(int w, int h, int cx, int cy, int r, bool busy)
{
    var a = new byte[w * h * 3];
    for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++) Set(a, w, x, y, 90 + x * 60 / w, 70 + y * 50 / h, 60);
    void El(int ex, int ey, int rx, int ry, int b, int g, int rr)
    {
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double dx = ((x - cx) * 100.0 - ex * r) / (rx * r), dy = ((y - cy) * 100.0 - ey * r) / (ry * r);
                if (dx * dx + dy * dy <= 1) Set(a, w, x, y, b, g, rr);
            }
    }
    El(0, -25, 95, 115, 25, 35, 50); El(0, 330, 170, 200, 110, 50, 40); El(0, 110, 34, 50, 120, 150, 205); El(0, 0, 78, 102, 150, 180, 235);
    foreach (int s in new[] { -1, 1 }) { El(s * 32, -14, 17, 9, 245, 245, 245); El(s * 32, -14, 8, 8, 40, 30, 30); El(s * 32, -34, 20, 5, 35, 45, 60); }
    El(0, 16, 9, 22, 125, 155, 212); El(0, 34, 15, 7, 100, 125, 185); El(0, 58, 28, 9, 90, 80, 175);
    if (busy)
        for (int y = 640; y < h; y++)
            for (int x = 0; x < w; x++) if ((x / 24 + y / 24) % 2 == 0) Set(a, w, x, y, 60, 150, 235);
    return a;
}

static void Set(byte[] a, int w, int x, int y, int b, int g, int r) { int p = (y * w + x) * 3; a[p] = (byte)b; a[p + 1] = (byte)g; a[p + 2] = (byte)r; }

sealed class ListLogger : ILogger<ImageConversionService>
{
    public List<string> Lines { get; } = new();
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => Lines.Add(formatter(state, exception));
}
