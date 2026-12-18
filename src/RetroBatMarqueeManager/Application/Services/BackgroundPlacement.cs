namespace RetroBatMarqueeManager.Application.Services
{
    /// <summary>
    /// EN: Chooses which slice of a tall background to show. Faces found by <see cref="FaceDetector"/> come first; detail, contrast and
    /// skin tones decide the rest (and everything when there is no face), leaning toward the top where heads usually are.
    /// </summary>
    public static class BackgroundPlacement
    {
        public const float MinScore = 0.45f;

        /// <summary>EN: Drops repeated finds of the same face, very small or implausibly large ones, and background faces much smaller than the main one.</summary>
        public static List<FaceDetector.Face> MainFaces(IEnumerable<FaceDetector.Face> found, double fullH, double canvasH)
        {
            var kept = new List<FaceDetector.Face>();
            foreach (var q in found.Where(f => f.Score >= MinScore).OrderByDescending(f => f.Score))
            {
                bool repeat = kept.Any(p =>
                {
                    double ix = Math.Max(0, Math.Min(p.X + p.W, q.X + q.W) - Math.Max(p.X, q.X));
                    double iy = Math.Max(0, Math.Min(p.Y + p.H, q.Y + q.H) - Math.Max(p.Y, q.Y));
                    return ix * iy > 0.35 * Math.Min((double)p.W * p.H, (double)q.W * q.H);
                });
                if (!repeat) kept.Add(q);
            }
            kept.RemoveAll(f => f.H < 0.063 * canvasH || f.H > 0.75 * fullH);
            if (kept.Count > 0) { double big = kept.Max(f => f.H); kept.RemoveAll(f => f.H < 0.3 * big); }
            return kept;
        }

        /// <summary>
        /// EN: rowSum = interest of each row of the picture; fullH = picture height once scaled to the marquee width; faces are in those
        /// same pixels. Returns the top of the slice to show.
        /// </summary>
        public static double ChooseSliceTop(double[] rowSum, double fullH, int canvasW, int canvasH, IReadOnlyList<FaceDetector.Face> faces)
        {
            double room = fullH - canvasH;
            int rows = rowSum.Length, win = (int)Math.Round(canvasH / fullH * rows);
            if (win >= rows || win < 1) return room / 2;
            var cs = new double[rows + 1];
            for (int i = 0; i < rows; i++) cs[i + 1] = cs[i] + rowSum[i];
            int slack = rows - win;
            double top = 1e-6;
            for (int st = 0; st <= slack; st++) top = Math.Max(top, cs[st + win] - cs[st]);

            var weight = faces.Select(f => Math.Pow(f.Score, 1.5) * f.H).ToArray();
            double total = Math.Max(1e-6, weight.Sum());
            // EN: the game logo is drawn in the middle: a mild penalty keeps faces out from under it when there is room.
            double lx0 = 0.3125 * canvasW, lx1 = 0.6875 * canvasW, ly0 = 0.2037 * canvasH, ly1 = 0.7963 * canvasH;

            double bestScore = double.MinValue, bestTop = room / 2;
            for (int st = 0; st <= slack; st++)
            {
                double pos = (double)st / slack, y0 = Math.Min(st * fullH / rows, room);
                double score = (cs[st + win] - cs[st]) / top * (1 - 0.5 * Math.Max(0, pos - 0.35));
                if (faces.Count > 0)
                {
                    score *= 0.5;
                    for (int i = 0; i < faces.Count; i++)
                    {
                        var f = faces[i];
                        double a = Math.Max(0, f.Y - 0.35 * f.H), b = Math.Min(fullH, f.Y + 1.1 * f.H);   // the whole head, hair included
                        double seen = Math.Max(0, Math.Min(b, y0 + canvasH) - Math.Max(a, y0)) / Math.Max(1, Math.Min(b - a, canvasH));
                        double ox = Math.Max(0, Math.Min(f.X + f.W, lx1) - Math.Max(f.X, lx0)) / f.W;
                        double oy = Math.Max(0, Math.Min(f.Y + f.H, y0 + ly1) - Math.Max(f.Y, y0 + ly0)) / f.H;
                        score += weight[i] / total * (3 * seen * seen - 0.35 * ox * oy);
                    }
                }
                if (score > bestScore + 1e-9) { bestScore = score; bestTop = y0; }
            }
            return bestTop;
        }
    }
}
