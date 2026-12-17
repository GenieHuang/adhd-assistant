using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Clementia
{
    internal sealed class Palette
    {
        public static readonly Palette[] All = {
            new Palette("Zelda", "Forest", "16664F", "E2F3E8", "D49B36", "FBFCF6"),
            new Palette("DeepSeek", "Ocean", "3159B1", "E4EFFF", "55ADE6", "F8FAFF"),
            new Palette("Administrator", "Polar", "37445D", "E9EDF4", "F3AD36", "FFFCF6"),
            new Palette("Kuro", "Twilight", "704299", "F2E7FF", "DA74B9", "FDF9FF"),
            new Palette("Clementia", "Glacier", "465D8C", "E6EEFB", "BF9254", "F8FBFF")
        };

        public string Name { get; private set; }
        public string Theme { get; private set; }
        public Brush Accent { get; private set; }
        public Brush Tint { get; private set; }
        public Brush Detail { get; private set; }
        public Brush Paper { get; private set; }
        private Sprites sprites;

        private Palette(string name,string theme,string accent,string tint,string detail,string paper)
        {
            Name=name; Theme=theme;
            Accent=Paint(accent); Tint=Paint(tint); Detail=Paint(detail); Paper=Paint(paper);
        }

        private static SolidColorBrush Paint(string rgb)
        {
            var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+rgb));
            brush.Freeze();
            return brush;
        }

        private Brush Mix(string target,double amount)
        {
            var a=((SolidColorBrush)Accent).Color;
            var b=Paint(target).Color;
            return new SolidColorBrush(Color.FromRgb((byte)(a.R+(b.R-a.R)*amount),
                (byte)(a.G+(b.G-a.G)*amount),(byte)(a.B+(b.B-a.B)*amount)));
        }

        public ImageSource Thumbnail
        {
            get { return Frames.Get("idle"); }
        }

        public Sprites Frames { get { return sprites ?? (sprites=new Sprites(Name)); } }

        public static Palette Find(string name) { return All.FirstOrDefault(p=>p.Name==name); }

        public static void Apply(Palette choice,ImageSource picture)
        {
            var palette=choice ?? All[0];
            var app=Application.Current.Resources;
            app["Accent"]=palette.Accent;
            app["Tint"]=palette.Tint;
            app["Detail"]=palette.Detail;
            app["Paper"]=palette.Paper;
            app["Text"]=palette.Mix("131421",0.52);
            app["Muted"]=palette.Mix("5F6472",0.72);
            app["Line"]=palette.Mix("FFFFFF",0.79);
            app["Hover"]=palette.Mix("FFFFFF",0.84);
            app["Pressed"]=palette.Mix("000000",0.18);
            app["DesktopIcon"]=picture;
        }
    }
}
