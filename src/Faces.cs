using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Xml.Serialization;

namespace Clementia
{
    internal sealed class Faces
    {
        public ImageSource Source { get; private set; }
        private readonly Dictionary<string, ImageSource> frames = new Dictionary<string, ImageSource>();

        public static string Folder(string icon)
        {
            return Path.Combine(Library.Folder, Path.GetFileNameWithoutExtension(icon));
        }

        public static bool HasLayers(string icon)
        {
            return icon != null && File.Exists(Path.Combine(Folder(icon), "blink.png"));
        }

        public void Load(string icon, ImageSource image)
        {
            Source = image;
            frames.Clear();
            bool bean = image is DrawingImage;
            var fit = bean ? new Features() : Features.Read(icon);
            foreach (var mood in new[] { "blink", "hover", "work", "happy", "cheer", "sleep", "pout" })
            {
                try
                {
                    if (fit != null) frames[mood] = fit.Draw(image, mood);
                    else
                    {
                        string path = Path.Combine(Folder(icon), mood + ".png");
                        if (File.Exists(path)) frames[mood] = Library.Read(path);
                    }
                }
                catch (Exception) { frames[mood] = null; }
            }
        }

        public ImageSource Get(string mood)
        {
            ImageSource frame;
            frames.TryGetValue(mood, out frame);
            return frame;
        }
    }

    // Positions are measured in the saved icon's own coordinate system.
    public sealed class Features
    {
        public Point Left = new Point(31, 62);
        public Point Right = new Point(81, 62);
        public Point Mouth = new Point(56, 69);
        public double Eye = 0.19, Lip = 0.19;
        public string Color = "#FFFBEA";

        public Features Copy() { return (Features)MemberwiseClone(); }

        public static Features Read(string icon)
        {
            if (icon == null) return null;
            string path = Path.Combine(Faces.Folder(icon), "fit.xml");
            if (!File.Exists(path)) return null;
            try
            {
                using (var stream = File.OpenRead(path))
                {
                    var fit = (Features)new XmlSerializer(typeof(Features)).Deserialize(stream);
                    ColorConverter.ConvertFromString(fit.Color);
                    return fit;
                }
            }
            catch (Exception) { return null; }
        }

        public void Save(string icon)
        {
            string folder = Faces.Folder(icon);
            Directory.CreateDirectory(folder);
            using (var stream = File.Create(Path.Combine(folder, "fit.xml")))
                new XmlSerializer(typeof(Features)).Serialize(stream, this);
        }

        public DrawingImage Draw(ImageSource source, string mood)
        {
            var group = new DrawingGroup();
            var bounds = new Rect(0, 0, source.Width, source.Height);
            group.ClipGeometry = new RectangleGeometry(bounds);
            var tone = (Color)ColorConverter.ConvertFromString(Color);
            var skin = new RadialGradientBrush();
            skin.GradientStops.Add(new GradientStop(tone, 0.84));
            tone.A = 0;
            skin.GradientStops.Add(new GradientStop(tone, 1));
            var ink = new SolidColorBrush(System.Windows.Media.Color.FromRgb(48, 38, 46));
            Vector axis = Right - Left;
            double angle = Math.Atan2(axis.Y, axis.X) * 180 / Math.PI;
            using (var dc = group.Open())
            {
                dc.DrawRectangle(Brushes.Transparent, null, bounds);
                foreach (var point in new[] { Left, Right })
                {
                    dc.PushTransform(new RotateTransform(angle, point.X, point.Y));
                    double r = axis.Length * Eye;
                    var pen = new Pen(ink, r * 0.28) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                    if (mood == "hover")
                    {
                        dc.DrawEllipse(Brushes.White, null, point + new Vector(-0.22*r, -0.2*r), r*0.21, r*0.21);
                    }
                    else if (mood != "happy" || point == Left)
                    {
                        dc.DrawEllipse(skin, null, point, r * 1.21, r * 1.13);
                        double bend = mood == "cheer" || mood == "happy" ? -0.95 : 0.65;
                        if (mood == "work") bend = point == Left ? 0.08 : -0.08;
                        if (mood == "pout")
                        {
                            double slope = point == Left ? 0.32 : -0.32;
                            dc.DrawLine(pen, point - new Vector(r * 0.7, r * slope), point + new Vector(r * 0.7, r * slope));
                            dc.DrawEllipse(Brushes.LightPink, null, point + new Vector(0, r * 0.72), r * 0.62, r * 0.22);
                        }
                        else Arc(dc, pen, point, r * 0.72, bend);
                    }
                    dc.Pop();
                }
                if (mood != "blink")
                {
                    double r = axis.Length * Lip;
                    dc.PushTransform(new RotateTransform(angle, Mouth.X, Mouth.Y));
                    dc.DrawEllipse(skin, null, Mouth, r * 1.15, r * 0.9);
                    var line = new Pen(ink, r * 0.24) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                    if (mood == "sleep" || mood == "hover")
                        dc.DrawEllipse(ink, null, Mouth, r * 0.27, r * 0.38);
                    else if (mood == "cheer")
                    {
                        var smile = new StreamGeometry();
                        using (var path = smile.Open())
                        {
                            path.BeginFigure(Mouth - new Vector(r * 0.76, r * 0.3), true, true);
                            path.QuadraticBezierTo(Mouth + new Vector(0, r * 1.42),
                                Mouth + new Vector(r * 0.76, -r * 0.3), true, false);
                            path.QuadraticBezierTo(Mouth, Mouth - new Vector(r * 0.76, r * 0.3), true, false);
                        }
                        dc.DrawGeometry(Brushes.LightCoral, line, smile);
                    }
                    else Arc(dc, line, Mouth, r * 0.68, mood == "pout" ? -1.15 : mood == "happy" ? 1.05 : 0.18);
                    dc.Pop();
                }
            }
            var frame = new DrawingImage(group);
            frame.Freeze();
            return frame;
        }

        private static void Arc(DrawingContext dc, Pen pen, Point center, double radius, double bend)
        {
            var shape = new StreamGeometry();
            using (var path = shape.Open())
            {
                path.BeginFigure(center - new Vector(radius, 0), false, false);
                path.QuadraticBezierTo(center + new Vector(0, radius * bend), center + new Vector(radius, 0), true, false);
            }
            dc.DrawGeometry(null, pen, shape);
        }
    }
}
