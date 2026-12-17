using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Clementia;

class Preview
{
    private static int Center(BitmapSource frame)
    {
        var pixel = new int[1];
        frame.CopyPixels(new Int32Rect(8, 8, 1, 1), pixel, 4, 0);
        return pixel[0];
    }

    [STAThread]
    static int Main()
    {
        // A black square on white produces a 16 x 16 crop of the 32 x 32 canvas.
        var pixels = new int[32 * 32];
        for (int y = 0; y < 32; y++)
        for (int x = 0; x < 32; x++)
            pixels[y * 32 + x] = x >= 8 && x < 24 && y >= 8 && y < 24 ? -16777216 : -1;
        var image = BitmapSource.Create(32, 32, 96, 96, PixelFormats.Bgra32, null, pixels, 128);
        var editor = new Cutout(image);
        editor.Filter(true, 28);
        var first = editor.Render();

        // Retain the first frame as WPF can do while a slider drag triggers more renders.
        var center = new Point(16, 16);
        editor.Paint(center, center, 3, false);
        for (int level = 0; level <= 160; level++)
        {
            editor.Filter(true, level);
            var frame = editor.Render();
            if (!frame.IsFrozen || !editor.Canvas.IsFrozen || frame.PixelWidth != 16 ||
                Center(first) == 0 || Center(frame) != 0)
            {
                Console.Error.WriteLine("Preview frames were not isolated at tolerance " + level);
                return 1;
            }
        }
        Console.WriteLine("Preview regression passed.");
        foreach (string name in new[] { "Zelda", "DeepSeek", "Administrator", "Kuro", "Clementia" })
        {
            var sheet = new Sprites(name);
            int idleWidth = 0;
            var hashes = new System.Collections.Generic.HashSet<int>();
            foreach (string pose in Sprites.Poses)
            {
                var frame = sheet.Get(pose);
                int size = frame.PixelWidth;
                var data = new int[size * size];
                frame.CopyPixels(data, size * 4, 0);
                int hash = 0, visible = 0, left = size, right = 0;
                for (int i = 0; i < data.Length; i++)
                {
                    hash = unchecked(hash * 31 + data[i]);
                    if (data[i] >> 24 == 0) continue;
                    visible++;
                    // Measure the head above the shoulders, ignoring translucent edges.
                    if (i / size < size * 0.455 && (uint)data[i] >> 24 >= 100)
                    {
                        left = Math.Min(left, i % size);
                        right = Math.Max(right, i % size);
                    }
                    if (i < size || i >= data.Length-size || i % size == 0 || i % size == size-1)
                        throw new Exception(name + " clipped " + pose);
                }
                if (!frame.IsFrozen || visible < data.Length / 10 || !hashes.Add(hash))
                    throw new Exception(name + " invalid frame " + pose);
                int width = right - left + 1;
                if (pose == "idle") idleWidth = width;
                // The projected span shortens when the head tilts.
                bool tilted = pose == "think" || pose == "sleep";
                if (width <= 0 || Math.Abs(width - idleWidth) > (tilted ? idleWidth * 0.05 : 2))
                    throw new Exception(name + " head width changed in " + pose + " from " + idleWidth + " to " + width);
            }
            Console.WriteLine("PASS " + name + " has ten transparent poses with consistent head sizes");
        }
        return 0;
    }
}
