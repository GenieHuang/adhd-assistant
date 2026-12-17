using System;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Clementia
{
    // One transparent 5 x 2 sheet per companion. Cache the poses at load time.
    internal sealed class Sprites
    {
        internal static readonly string[] Poses = {
            "idle", "wave", "cheer", "pout", "think", "sleep", "play", "drag", "focus", "blink"
        };
        private readonly BitmapSource[] frames = new BitmapSource[Poses.Length];

        public Sprites(string name)
        {
            using (var file = Assembly.GetExecutingAssembly().GetManifestResourceStream("Clementia." + name + ".png"))
            {
                var sheet = BitmapFrame.Create(file, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
                int size = sheet.PixelWidth / 5;
                var sizes = Measurements(name);
                for (int i = 0; i < frames.Length; i++)
                {
                    var rect = new Int32Rect(i % 5 * size, i / 5 * size, size, size);
                    frames[i] = Align(new CroppedBitmap(sheet, rect), sizes, i);
                    frames[i].Freeze();
                }
            }
        }

        // Head span and chin line in the 384 px cells, in Poses order. Tilted
        // poses are measured along the head, so leaning does not cause a zoom.
        private static int[,] Measurements(string name)
        {
            switch (name)
            {
                case "Zelda": return new[,] {
                    {226,184}, {228,180}, {228,180}, {226,182}, {229,184},
                    {223,184}, {226,186}, {228,181}, {224,189}, {226,184} };
                case "DeepSeek": return new[,] {
                    {243,194}, {246,193}, {251,192}, {244,194}, {241,194},
                    {241,194}, {243,196}, {249,193}, {238,197}, {243,194} };
                case "Administrator": return new[,] {
                    {222,178}, {228,178}, {225,177}, {224,175}, {223,178},
                    {222,178}, {221,180}, {225,178}, {221,183}, {222,178} };
                case "Kuro": return new[,] {
                    {235,183}, {237,182}, {236,182}, {236,185}, {225,186},
                    {227,186}, {238,185}, {235,182}, {232,187}, {235,183} };
                case "Clementia": return new[,] {
                    {221,200}, {201,187}, {204,188}, {202,188}, {203,187},
                    {221,200}, {220,200}, {205,190}, {222,201}, {221,200} };
                default: return null;
            }
        }

        // Register the head to idle once. Ease the correction out below the
        // chin so the feet stay fixed and the neck has no visible join.
        private static BitmapSource Align(BitmapSource frame, int[,] sizes, int pose)
        {
            if (sizes == null || (sizes[pose,0] == sizes[0,0] && sizes[pose,1] == sizes[0,1]))
                return frame;

            int size = frame.PixelWidth, stride = size * 4;
            var pixels = new byte[stride * size];
            var source = new FormatConvertedBitmap(frame, PixelFormats.Pbgra32, null, 0);
            source.CopyPixels(pixels, stride, 0);
            var result = (byte[])pixels.Clone();
            double unit = size / 384.0, top = 6 * unit, chin = sizes[0,1] * unit;
            double width = (double)sizes[pose,0] / sizes[0,0];
            double height = (sizes[pose,1] * unit - top) / (chin - top);
            for (int y = 0; y < size; y++)
            {
                double t = Math.Max(0, (y + 0.5 - chin) / (size * 0.36));
                if (t >= 1) break;
                double weight = 1 - t * t * (3 - 2 * t);
                double scale = 1 + (width - 1) * weight;
                double sy = y + (height - 1) * (Math.Min(y + 0.5, chin) - top) * weight;
                int row = (int)Math.Max(0, sy);
                double fy = Math.Max(0, sy - row);
                for (int x = 0; x < size; x++)
                {
                    double sx = x + (scale - 1) * (x + 0.5 - size * 0.5);
                    if (sx < 0 || sx >= size - 1) continue;
                    int left = (int)sx, src = row * stride + left * 4;
                    double fx = sx - left;
                    int dst = y * stride + x * 4;
                    for (int c = 0; c < 4; c++, src++)
                    {
                        double a = pixels[src] * (1 - fx) + pixels[src + 4] * fx;
                        double b = pixels[src + stride] * (1 - fx) + pixels[src + stride + 4] * fx;
                        result[dst + c] = (byte)(a * (1 - fy) + b * fy + 0.5);
                    }
                }
            }
            return BitmapSource.Create(size, size, frame.DpiX, frame.DpiY, PixelFormats.Pbgra32, null, result, stride);
        }

        public BitmapSource Get(string mood)
        {
            if (mood == "happy") mood = "cheer";
            if (mood == "hover") mood = "wave";
            if (mood == "work") mood = "focus";
            return frames[Math.Max(0, Array.IndexOf(Poses, mood))];
        }
    }
}
