using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Clementia
{
    internal static class Library
    {
        public static string Folder
        {
            get { return Path.Combine(Path.GetDirectoryName(State.FilePath), "Icons"); }
        }

        // Copy the pixels before closing the stream so Explorer can always move or delete the file.
        public static BitmapSource Read(string path, int limit = 512)
        {
            using (var stream = File.OpenRead(path))
            {
                var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
                BitmapSource image = decoder is IconBitmapDecoder
                    ? decoder.Frames.OrderByDescending(f => f.PixelWidth).First() : decoder.Frames[0];
                if ((long)image.PixelWidth * image.PixelHeight > 64000000)
                    throw new InvalidDataException(Lang.Get("Please choose an image smaller than 64 megapixels."));

                double scale = (double)limit / Math.Max(image.PixelWidth, image.PixelHeight);
                if (scale < 1) image = new TransformedBitmap(image, new ScaleTransform(scale, scale));
                image = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
                int w = image.PixelWidth, h = image.PixelHeight;
                var pixels = new int[w * h];
                image.CopyPixels(pixels, w * 4, 0);
                if (!pixels.Any(p => (p >> 24) != 0))
                    throw new InvalidDataException(Lang.Get("The image is fully transparent."));
                return BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, w * 4);
            }
        }

        public static BitmapSource Find(string file, int limit = 512)
        {
            if (String.IsNullOrEmpty(file)) return null;
            try
            {
                if (file != Path.GetFileName(file) || !file.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    return null;
                return Read(Path.Combine(Folder, file), limit);
            }
            catch (Exception)
            {
                // A saved file may have been removed or damaged outside Clementia.
                return null;
            }
        }

        public static string Save(string source, BitmapSource icon)
        {
            Directory.CreateDirectory(Folder);
            string stem = Path.GetFileNameWithoutExtension(source);
            if (stem.Length > 80) stem = stem.Substring(0, 80);
            string name = stem + ".png";
            for (int i = 2; File.Exists(Path.Combine(Folder, name)) || Directory.Exists(Faces.Folder(name)); i++)
                name = stem + " (" + i + ").png";

            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(icon));
            using (var stream = new FileStream(Path.Combine(Folder, name), FileMode.CreateNew, FileAccess.Write))
                png.Save(stream);
            return name;
        }
    }
}
