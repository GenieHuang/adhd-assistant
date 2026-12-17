using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Clementia
{
    public partial class Fit : Window
    {
        private readonly BitmapSource image;
        private int step;
        private Faces layers;
        public Features Result { get; private set; }

        public Fit(BitmapSource image, Features saved)
        {
            InitializeComponent();
            this.image = image;
            Original.Source = image;
            Photo.Width = image.Width;
            Photo.Height = image.Height;
            Pose.ItemsSource = new[] { "Cheer", "Blink", "Hover", "Work", "Happy", "Sleep", "Pout" };
            Pose.SelectedIndex = 0;
            if (saved == null) Clear(null, null);
            else
            {
                Result = saved.Copy();
                Eye.Value = saved.Eye * 100;
                Lip.Value = saved.Lip * 100;
                step = 3;
                Preview();
            }
            KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Escape) Close(); };
        }

        internal void ShowLayers(Faces frames)
        {
            layers = frames;
            Title = Lang.Get("Expressions");
            Prompt.Text = Lang.Get("Choose a reaction to preview it on your icon.");
            Controls.IsEnabled = Done.IsEnabled = true;
            Photo.Cursor = Cursors.Arrow;
            Photo.IsHitTestVisible = false;
            foreach (UIElement child in Controls.Children)
                if (Grid.GetRow(child) > 0) child.Visibility = Visibility.Collapsed;
            Controls.RowDefinitions[1].Height = Controls.RowDefinitions[2].Height = new GridLength(0);
            Pick.Visibility = Restart.Visibility = Visibility.Collapsed;
            Done.Content = Lang.Get("Close");
            Change(null, null);
            ShowDialog();
        }

        private void Clear(object sender, RoutedEventArgs e)
        {
            Result = new Features();
            step = 0;
            Pins.Children.Clear();
            Layer.Source = null;
            Prompt.Text = Lang.Get("1 of 3   Click the center of the eye on the left.");
            Controls.IsEnabled = Done.IsEnabled = false;
            Photo.Cursor = Cursors.Cross;
        }

        private void Place(object sender, MouseButtonEventArgs e)
        {
            Mark(e.GetPosition(Photo));
        }

        private void Mark(Point point)
        {
            if (step == 3) return;
            if (step == 4)
            {
                Result.Color = Sample(point);
                step = 3;
                Preview();
                return;
            }
            if (step == 0)
            {
                Result.Left = point;
                Prompt.Text = Lang.Get("2 of 3   Click the center of the eye on the right.");
            }
            else if (step == 1)
            {
                if (point.X <= Result.Left.X + image.Width * 0.02) return;
                Result.Right = point;
                Result.Color = Sample(Result.Left + (point - Result.Left) / 2);
                Prompt.Text = Lang.Get("3 of 3   Click the center of the mouth.");
            }
            else
            {
                Result.Mouth = point;
                step = 3;
                Preview();
                return;
            }
            step++;
            double radius = Math.Max(image.Width, image.Height) / 45;
            var pin = new Ellipse { Width = radius * 2, Height = radius * 2, Stroke = Brushes.White,
                StrokeThickness = radius * 0.35, Fill = Brushes.MediumSeaGreen };
            Canvas.SetLeft(pin, point.X - radius);
            Canvas.SetTop(pin, point.Y - radius);
            Pins.Children.Add(pin);
        }

        private string Sample(Point point)
        {
            var pixel = new byte[4];
            image.CopyPixels(new Int32Rect(Math.Max(0, Math.Min(image.PixelWidth-1, (int)point.X)),
                Math.Max(0, Math.Min(image.PixelHeight-1, (int)point.Y)), 1, 1), pixel, 4, 0);
            return Color.FromRgb(pixel[2], pixel[1], pixel[0]).ToString();
        }

        private void PickColor(object sender, RoutedEventArgs e)
        {
            step = 4;
            Layer.Source = null;
            Photo.Cursor = Cursors.Cross;
            Prompt.Text = Lang.Get("Click a clear area of the face to match the color.");
            Controls.IsEnabled = Done.IsEnabled = false;
        }

        private void Change(object sender, RoutedEventArgs e)
        {
            if (layers != null) Layer.Source = layers.Get(Pose.SelectedItem.ToString().ToLowerInvariant());
            else if (step == 3) Preview();
        }

        private void Preview()
        {
            Pins.Children.Clear();
            Photo.Cursor = Cursors.Arrow;
            Prompt.Text = Lang.Get("Adjust the shapes until they cover the eyes and mouth.");
            Controls.IsEnabled = Done.IsEnabled = true;
            Result.Eye = Eye.Value / 100;
            Result.Lip = Lip.Value / 100;
            Swatch.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Result.Color));
            Layer.Source = Result.Draw(image, Pose.SelectedItem.ToString().ToLowerInvariant());
        }

        private void Accept(object sender, RoutedEventArgs e) { DialogResult = true; }
    }
}
