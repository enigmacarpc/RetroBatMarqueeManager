using System.Numerics;
using System.Reflection;

namespace RetroBatMarqueeManager.Application.Services
{
    /// <summary>
    /// EN: Small face detector used to place marquee backgrounds so heads are not cut off. Plain C# port (no native library) of the
    /// network from libfacedetection by Shiqi Yu (BSD 3-clause, see Resources\facedetect.LICENSE.txt). Weights are an embedded resource.
    /// FR: Petit détecteur de visages utilisé pour placer les fonds de marquee sans couper les têtes.
    /// </summary>
    public static class FaceDetector
    {
        public readonly record struct Face(float Score, float X, float Y, float W, float H);

        private sealed class Layer
        {
            public int In, Out;
            public bool Depthwise;
            public float[] Weights = Array.Empty<float>();
            public float[] Bias = Array.Empty<float>();
        }

        private sealed class Blob
        {
            public readonly int Rows, Cols, Ch;
            public readonly float[] D;
            public Blob(int r, int c, int ch) { Rows = r; Cols = c; Ch = ch; D = new float[r * c * ch]; }
        }

        private const int LayerCount = 47;
        private static readonly Lazy<Layer[]> Net = new(Load);

        private static Layer[] Load()
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("facedetect.bin")
                          ?? throw new InvalidOperationException("facedetect.bin is missing from the build.");
            using var r = new BinaryReader(s);
            if (new string(r.ReadChars(4)) != "FD01") throw new InvalidDataException("facedetect.bin has an unexpected format.");
            var net = new Layer[LayerCount];
            for (int i = 0; i < net.Length; i++)
            {
                var l = new Layer { In = r.ReadByte(), Out = r.ReadByte(), Depthwise = r.ReadByte() != 0 };
                l.Weights = new float[l.Depthwise ? 9 * l.In : l.In * l.Out];
                l.Bias = new float[l.Out];
                for (int k = 0; k < l.Weights.Length; k++) l.Weights[k] = r.ReadSingle();
                for (int k = 0; k < l.Bias.Length; k++) l.Bias[k] = r.ReadSingle();
                net[i] = l;
            }
            return net;
        }

        /// <summary>EN: bgr = 3 bytes per pixel (blue, green, red), no row padding. Coordinates are returned in pixels of that image.</summary>
        public static List<Face> Detect(byte[] bgr, int width, int height, float minScore)
        {
            var n = Net.Value;
            var x = Head(bgr, width, height);
            x = Conv(x, n[0], true);
            x = Pool(Pair(x, n, 1));
            x = Pair(Pair(x, n, 3), n, 5);
            x = Pair(Pair(x, n, 7), n, 9);
            var b1 = Pair(Pair(Pool(x), n, 11), n, 13);
            var b2 = Pair(Pair(Pool(b1), n, 15), n, 17);
            var b3 = Pair(Pair(Pool(b2), n, 19), n, 21);

            var found = new List<Face>();
            b3 = Pair(b3, n, 27);
            Decode(b3, n, 33, 39, 45, 32, minScore, found);
            b2 = Pair(AddUpsampled(b3, b2), n, 25);
            Decode(b2, n, 31, 37, 43, 16, minScore, found);
            b1 = Pair(AddUpsampled(b2, b1), n, 23);
            Decode(b1, n, 29, 35, 41, 8, minScore, found);
            return found;
        }

        // EN: 1x1 convolution followed by a 3x3 depthwise one (the network's basic block).
        private static Blob Pair(Blob x, Layer[] n, int i, bool relu = true) => Conv(Conv(x, n[i], false), n[i + 1], relu);

        private static Blob Head(byte[] img, int w, int h)
        {
            var o = new Blob(((h - 1) / 32 + 1) * 16, ((w - 1) / 32 + 1) * 16, 32);
            for (int r = 0; r < o.Rows; r++)
                for (int c = 0; c < o.Cols; c++)
                {
                    int p = (r * o.Cols + c) * 32;
                    for (int fy = -1; fy <= 1; fy++)
                    {
                        int sy = r * 2 + fy;
                        if (sy < 0 || sy >= h) continue;
                        for (int fx = -1; fx <= 1; fx++)
                        {
                            int sx = c * 2 + fx;
                            if (sx < 0 || sx >= w) continue;
                            int q = (sy * w + sx) * 3, k = p + ((fy + 1) * 3 + fx + 1) * 3;
                            o.D[k] = img[q]; o.D[k + 1] = img[q + 1]; o.D[k + 2] = img[q + 2];
                        }
                    }
                }
            return o;
        }

        private static Blob Conv(Blob x, Layer l, bool relu)
        {
            if (x.Ch != l.In) throw new InvalidOperationException("Face detector: channel mismatch.");
            var o = new Blob(x.Rows, x.Cols, l.Out);
            int v = Vector<float>.Count;
            for (int r = 0; r < o.Rows; r++)
                for (int c = 0; c < o.Cols; c++)
                {
                    int op = (r * o.Cols + c) * l.Out;
                    if (!l.Depthwise)
                    {
                        int ip = (r * x.Cols + c) * l.In;
                        for (int ch = 0; ch < l.Out; ch++)
                        {
                            int wp = ch * l.In, i = 0;
                            var acc = Vector<float>.Zero;
                            for (; i <= l.In - v; i += v) acc += new Vector<float>(x.D, ip + i) * new Vector<float>(l.Weights, wp + i);
                            float s = Vector.Dot(acc, Vector<float>.One);
                            for (; i < l.In; i++) s += x.D[ip + i] * l.Weights[wp + i];
                            o.D[op + ch] = s + l.Bias[ch];
                        }
                    }
                    else
                    {
                        for (int rr = Math.Max(0, r - 1); rr <= Math.Min(x.Rows - 1, r + 1); rr++)
                            for (int cc = Math.Max(0, c - 1); cc <= Math.Min(x.Cols - 1, c + 1); cc++)
                            {
                                int ip = (rr * x.Cols + cc) * l.In, wp = ((rr - r + 1) * 3 + cc - c + 1) * l.In, i = 0;
                                for (; i <= l.In - v; i += v)
                                    (new Vector<float>(o.D, op + i) + new Vector<float>(x.D, ip + i) * new Vector<float>(l.Weights, wp + i)).CopyTo(o.D, op + i);
                                for (; i < l.In; i++) o.D[op + i] += x.D[ip + i] * l.Weights[wp + i];
                            }
                        for (int ch = 0; ch < l.Out; ch++) o.D[op + ch] += l.Bias[ch];
                    }
                }
            if (relu) for (int i = 0; i < o.D.Length; i++) if (o.D[i] < 0) o.D[i] = 0;
            return o;
        }

        private static Blob Pool(Blob x)
        {
            var o = new Blob((int)Math.Ceiling((x.Rows - 3.0) / 2) + 1, (int)Math.Ceiling((x.Cols - 3.0) / 2) + 1, x.Ch);
            for (int r = 0; r < o.Rows; r++)
                for (int c = 0; c < o.Cols; c++)
                    for (int ch = 0; ch < x.Ch; ch++)
                    {
                        float m = float.MinValue;
                        for (int rr = r * 2; rr < Math.Min(r * 2 + 2, x.Rows); rr++)
                            for (int cc = c * 2; cc < Math.Min(c * 2 + 2, x.Cols); cc++)
                                m = Math.Max(m, x.D[(rr * x.Cols + cc) * x.Ch + ch]);
                        o.D[(r * o.Cols + c) * x.Ch + ch] = m;
                    }
            return o;
        }

        private static Blob AddUpsampled(Blob small, Blob big)
        {
            if (small.Rows * 2 != big.Rows || small.Cols * 2 != big.Cols) throw new InvalidOperationException("Face detector: size mismatch.");
            var o = new Blob(big.Rows, big.Cols, big.Ch);
            for (int r = 0; r < big.Rows; r++)
                for (int c = 0; c < big.Cols; c++)
                {
                    int p = (r * big.Cols + c) * big.Ch, q = (r / 2 * small.Cols + c / 2) * big.Ch;
                    for (int ch = 0; ch < big.Ch; ch++) o.D[p + ch] = big.D[p + ch] + small.D[q + ch];
                }
            return o;
        }

        private static void Decode(Blob f, Layer[] n, int cls, int reg, int obj, int stride, float minScore, List<Face> found)
        {
            var pc = Pair(f, n, cls, false); var pr = Pair(f, n, reg, false); var po = Pair(f, n, obj, false);
            for (int r = 0; r < f.Rows; r++)
                for (int c = 0; c < f.Cols; c++)
                {
                    int i = r * f.Cols + c;
                    float score = MathF.Sqrt(Sigmoid(pc.D[i]) * Sigmoid(po.D[i]));
                    if (!(score >= minScore)) continue;
                    float w = MathF.Exp(pr.D[i * 4 + 2]) * stride, h = MathF.Exp(pr.D[i * 4 + 3]) * stride;
                    float x = pr.D[i * 4] * stride + c * stride - w / 2, y = pr.D[i * 4 + 1] * stride + r * stride - h / 2;
                    found.Add(new Face(score, x, y, w, h));
                }
        }

        private static float Sigmoid(float v) => 1f / (1f + MathF.Exp(-v));
    }
}
