using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Clementia
{
    // Keep automatic removal and brush corrections separate so the slider never loses a stroke.
    internal sealed class Cutout
    {
        private readonly int w, h, background;
        private readonly int[] original, filtered, output;
        private sbyte[] strokes, undo;
        public readonly bool SuggestRemoval;
        public BitmapSource Canvas { get; private set; }

        public Cutout(BitmapSource image)
        {
            w = image.PixelWidth;
            h = image.PixelHeight;
            original = new int[w * h];
            image.CopyPixels(original, w * 4, 0);
            filtered = new int[w * h];
            output = new int[w * h];
            strokes = new sbyte[w * h];

            var samples = Edges().Where((i, n) => n % Math.Max(1, (w + h) / 24) == 0)
                                 .Select(i => original[i]).ToArray();
            background = samples.OrderByDescending(c => samples.Count(p => Distance(p, c) < 24)).First();
            SuggestRemoval = samples.Count(p => Distance(p, background) < 24) > samples.Length * 0.6
                && samples.All(p => (uint)p >> 24 > 245);
        }

        private IEnumerable<int> Edges()
        {
            for (int x = 0; x < w; x++) yield return x;
            for (int x = 0; x < w; x++) yield return (h - 1) * w + x;
            for (int y = 0; y < h; y++) yield return y * w;
            for (int y = 0; y < h; y++) yield return y * w + w - 1;
        }

        private static int Distance(int a, int b)
        {
            int r = Math.Abs(((a >> 16) & 255) - ((b >> 16) & 255));
            int g = Math.Abs(((a >> 8) & 255) - ((b >> 8) & 255));
            int blue = Math.Abs((a & 255) - (b & 255));
            return Math.Max(r, Math.Max(g, blue));
        }

        // A blended edge is closer to the background than its opaque neighbor.
        // Remove that contribution from RGB as well as alpha to avoid a pale fringe.
        private int Edge(int i, int tolerance)
        {
            int color = original[i];
            int distance = Distance(color, background);
            int solid = distance;
            if (i % w > 0) solid = Math.Max(solid, Distance(original[i - 1], background));
            if (i % w < w - 1) solid = Math.Max(solid, Distance(original[i + 1], background));
            if (i >= w) solid = Math.Max(solid, Distance(original[i - w], background));
            if (i + w < original.Length) solid = Math.Max(solid, Distance(original[i + w], background));

            double coverage = Math.Min((double)distance / solid, (distance - tolerance) / 18.0);
            int result = (int)(((uint)color >> 24) * coverage) << 24;
            for (int shift = 0; shift < 24; shift += 8)
            {
                int bg = (background >> shift) & 255;
                int value = bg + (((color >> shift) & 255) - bg) * solid / distance;
                result |= Math.Max(0, Math.Min(255, value)) << shift;
            }
            return result;
        }

        public void Filter(bool remove, int tolerance)
        {
            original.CopyTo(filtered, 0);
            if (!remove) return;

            // Only flood pixels connected to the border, preserving enclosed details of the same color.
            var queue = new Queue<int>();
            var visited = new bool[original.Length];
            Action<int> visit = i =>
            {
                if (visited[i]) return;
                visited[i] = true;
                if (Distance(original[i], background) <= tolerance || (original[i] >> 24) == 0)
                {
                    filtered[i] = 0;
                    queue.Enqueue(i);
                }
                else filtered[i] = Edge(i, tolerance);
            };
            foreach (int i in Edges()) visit(i);
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                if (i % w > 0) visit(i - 1);
                if (i % w < w - 1) visit(i + 1);
                if (i >= w) visit(i - w);
                if (i + w < original.Length) visit(i + w);
            }
        }

        public void Begin() { undo = (sbyte[])strokes.Clone(); }
        public void Undo() { if (undo != null) strokes = undo; undo = null; }
        public void Reset() { Array.Clear(strokes, 0, strokes.Length); undo = null; }

        public void Paint(Point from, Point to, double radius, bool restore)
        {
            var line = to - from;
            int steps = Math.Max(1, (int)Math.Ceiling(line.Length / Math.Max(0.5, radius * 0.5)));
            for (int step = 0; step <= steps; step++)
            {
                Point center = from + line * ((double)step / steps);
                for (int y = Math.Max(0, (int)(center.Y - radius)); y <= Math.Min(h - 1, center.Y + radius); y++)
                for (int x = Math.Max(0, (int)(center.X - radius)); x <= Math.Min(w - 1, center.X + radius); x++)
                {
                    if ((new Point(x + 0.5, y + 0.5) - center).LengthSquared <= radius * radius)
                        strokes[y * w + x] = (sbyte)(restore ? 1 : -1);
                }
            }
        }

        // The editor keeps the original bounds. Only the desktop preview and saved PNG are trimmed.
        public BitmapSource Render()
        {
            int left = w, right = -1, top = h, bottom = -1;
            for (int i = 0; i < output.Length; i++)
            {
                output[i] = strokes[i] < 0 ? 0 : strokes[i] > 0 ? original[i] : filtered[i];
                if (output[i] >> 24 == 0) continue;
                left = Math.Min(left, i % w);
                right = Math.Max(right, i % w);
                top = Math.Min(top, i / w);
                bottom = i / w;
            }
            // WPF may still be displaying the previous crop. Give each frame its own pixels.
            Canvas = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, output, w * 4);
            Canvas.Freeze();
            if (right < left) return null;
            if (left == 0 && top == 0 && right == w - 1 && bottom == h - 1) return Canvas;
            var preview = new CroppedBitmap(Canvas, new Int32Rect(left, top, right - left + 1, bottom - top + 1));
            preview.Freeze();
            return preview;
        }
    }
}
