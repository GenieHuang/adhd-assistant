using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Clementia
{
    public partial class Icons : Window
    {
        private sealed class Choice
        {
            public string File { get; set; }
            public ImageSource Thumbnail { get; set; }
            public Palette Theme { get; set; }
            public string Name { get { return Theme == null ? Path.GetFileNameWithoutExtension(File) ?? Lang.Get("Default") : Theme.Name; } }
        }

        private readonly State state;
        private string source;
        private Cutout editor;
        private Features pending;
        private Point previous;
        private bool uploads;
        private int pose;

        public Icons(State state)
        {
            InitializeComponent();
            this.state = state;
            ImageDrop.Enable(this, DropHint, Import);
            Actual.Width = Actual.Height = state.Size;
            Backdrop.Height = Math.Max(122, state.Size + 8);
            PreviewRow.Height += Backdrop.Height - 122;
            SizeLabel.Text = Lang.Get("{0} px", state.Size);
            FolderPath.ToolTip = Library.Folder;
            Refresh();
            Activated += delegate { if (IsLoaded && editor == null && uploads) Refresh(); };
        }

        private void Switch(object sender, RoutedEventArgs e)
        {
            uploads = !uploads;
            Gallery.SelectedItem = null;
            Refresh();
        }

        private void Refresh()
        {
            var current = Gallery.SelectedItem as Choice;
            SwitchGallery.Content = Lang.Get(uploads ? "Companions" : "My icons");
            Heading.Text = Lang.Get(uploads ? "My icons" : "Companions");
            Folder.Visibility = uploads ? Visibility.Visible : Visibility.Collapsed;
            FolderPath.Visibility = uploads ? Visibility.Visible : Visibility.Collapsed;
            if (!uploads)
            {
                var themes = Palette.All.Select(p => new Choice { Theme = p, Thumbnail = p.Thumbnail }).ToList();
                var theme = current == null ? Palette.Find(state.Companion) : current.Theme;
                Gallery.ItemsSource = themes;
                Gallery.SelectedItem = themes.Find(item => item.Theme == theme) ?? themes[0];
                Gallery.ScrollIntoView(Gallery.SelectedItem);
                return;
            }
            string selected = current == null ? state.Icon : current.File;
            var items = new List<Choice> { new Choice { Thumbnail = (ImageSource)FindResource("Bean") } };
            try
            {
                Directory.CreateDirectory(Library.Folder);
                foreach (var file in new DirectoryInfo(Library.Folder).GetFiles("*.png").OrderByDescending(f => f.LastWriteTimeUtc))
                {
                    var thumbnail = Library.Find(file.Name, 128);
                    if (thumbnail != null) items.Add(new Choice { File = file.Name, Thumbnail = thumbnail });
                }
                FolderPath.Text = Library.Folder;
                if (state.Companion == null && state.Icon != null && items.All(item => item.File != state.Icon))
                    SetIcon(null, items[0].Thumbnail);
            }
            catch (Exception error) { FolderPath.Text = error.Message; }
            Gallery.ItemsSource = items;
            Gallery.SelectedItem = items.FirstOrDefault(item => item.File == selected) ?? items[0];
            Gallery.ScrollIntoView(Gallery.SelectedItem);
        }

        private void SelectIcon(object sender, SelectionChangedEventArgs e)
        {
            var item = Gallery.SelectedItem as Choice;
            if (item == null) { Apply.IsEnabled = false; return; }
            var image = item.File == null ? item.Thumbnail : Library.Find(item.File);
            Artwork.Source = Preview.Source = image;
            pose = 0;
            ShowTheme(item.Theme);
            Apply.IsEnabled = image != null;
            AdjustFace.Visibility = item.File == null ? Visibility.Collapsed : Visibility.Visible;
            AdjustFace.Content = Faces.HasLayers(item.File) ? Lang.Get("Expressions") : Lang.Get("Fit face");
            Caption.Text = item.Theme == null ? Lang.Get("PNG, JPG, GIF, BMP or ICO") :
                Lang.Get("{0} · {1} theme", item.Name, Lang.Get(item.Theme.Theme));
        }

        private void ShowTheme(Palette theme)
        {
            Pose.Visibility = theme == null ? Visibility.Collapsed : Visibility.Visible;
            if (theme == null) Preview.ClearValue(EffectProperty);
            else Preview.Effect = null;
            CanvasFrame.Background = theme == null ? (Brush)FindResource("Checks") : theme.Tint;
            Backdrop.Background = theme == null ? (Brush)FindResource("Text") : theme.Accent;
        }

        private void NextPose(object sender, RoutedEventArgs e)
        {
            var item = Gallery.SelectedItem as Choice;
            if (item == null || item.Theme == null) return;
            pose = (pose + 1) % Sprites.Poses.Length;
            Artwork.Source = Preview.Source = item.Theme.Frames.Get(Sprites.Poses[pose]);
        }

        private void OpenFolder(object sender, RoutedEventArgs e)
        {
            try
            {
                Directory.CreateDirectory(Library.Folder);
                Process.Start("explorer.exe", "\"" + Library.Folder + "\"");
            }
            catch (Exception error) { Alert(error); }
        }

        private void Choose(object sender, RoutedEventArgs e)
        {
            var picker = new OpenFileDialog
            {
                Title = Lang.Get("Choose an icon"),
                Filter = ImageDrop.Filter
            };
            if (picker.ShowDialog(this) == true) Import(picker.FileName);
        }

        internal void Import(string file)
        {
            try { editor = new Cutout(Library.Read(file)); }
            catch (Exception error) { Alert(error); return; }
            source = file;
            ShowTheme(null);
            Surface.Cursor = Cursors.Cross;
            Saved.Visibility = Visibility.Collapsed;
            Tools.Visibility = Visibility.Visible;
            Back.Content = Lang.Get("Back");
            Browse.Content = Lang.Get("Change or drop an image");
            Caption.Text = Path.GetFileName(file);
            Apply.Content = Lang.Get("Save & use");
            Reset(null, null);
        }

        private void Reset(object sender, RoutedEventArgs e)
        {
            editor.Reset();
            Erase.IsChecked = true;
            Undo.IsEnabled = false;
            Remove.IsChecked = editor.SuggestRemoval;
            if (Tolerance.Value == 28) Filter(null, null);
            else Tolerance.Value = 28;
            if (Preview.Source == null && Remove.IsChecked == true)
            {
                Remove.IsChecked = false;
                Filter(null, null);
            }
        }

        private void Filter(object sender, RoutedEventArgs e)
        {
            if (editor == null) return;
            editor.Filter(Remove.IsChecked == true, (int)Tolerance.Value);
            Render();
        }

        private void Render()
        {
            pending = null;
            AdjustFace.Visibility = Visibility.Visible;
            AdjustFace.Content = Lang.Get("Fit face");
            try
            {
                Preview.Source = editor.Render();
                Artwork.Source = editor.Canvas;
                Blank.Text = Lang.Get("No visible pixels");
            }
            catch (COMException)
            {
                Preview.Source = Artwork.Source = null;
                Blank.Text = Lang.Get("Preview failed. Try Reset.");
            }
            Apply.IsEnabled = Preview.Source != null;
            AdjustFace.IsEnabled = Apply.IsEnabled;
            Blank.Visibility = Apply.IsEnabled ? Visibility.Collapsed : Visibility.Visible;
        }

        private void StartStroke(object sender, MouseButtonEventArgs e)
        {
            if (editor == null) return;
            editor.Begin();
            Undo.IsEnabled = true;
            previous = e.GetPosition(Artwork);
            Surface.CaptureMouse();
            MoveBrush(sender, e);
        }

        private void MoveBrush(object sender, MouseEventArgs e)
        {
            if (editor == null) return;
            var pointer = e.GetPosition(Surface);
            double radius = Diameter.Value / 2;
            Canvas.SetLeft(CursorRing, pointer.X - radius);
            Canvas.SetTop(CursorRing, pointer.Y - radius);
            CursorRing.Visibility = Visibility.Visible;
            if (!Surface.IsMouseCaptured || Artwork.ActualWidth <= 0) return;
            var point = e.GetPosition(Artwork);
            double scale = editor.Canvas.PixelWidth / Artwork.ActualWidth;
            editor.Paint(new Point(previous.X * scale, previous.Y * scale),
                         new Point(point.X * scale, point.Y * scale), radius * scale, Restore.IsChecked == true);
            previous = point;
            Render();
        }

        private void EndStroke(object sender, MouseButtonEventArgs e) { Surface.ReleaseMouseCapture(); }
        private void HideBrush(object sender, MouseEventArgs e) { CursorRing.Visibility = Visibility.Collapsed; }

        private void UndoStroke(object sender, RoutedEventArgs e)
        {
            editor.Undo();
            Undo.IsEnabled = false;
            Render();
        }

        private void GoBack(object sender, RoutedEventArgs e)
        {
            if (editor == null) { Close(); return; }
            editor = null;
            pending = null;
            AdjustFace.Content = Lang.Get("Fit face");
            AdjustFace.IsEnabled = true;
            Surface.Cursor = null;
            Tools.Visibility = Blank.Visibility = CursorRing.Visibility = Visibility.Collapsed;
            Saved.Visibility = Visibility.Visible;
            Back.Content = Lang.Get("Cancel");
            Browse.Content = Lang.Get("Choose or drop an image");
            Apply.Content = Lang.Get("Use icon");
            Refresh();
        }

        private void FitFace(object sender, RoutedEventArgs e)
        {
            var image = Preview.Source as BitmapSource;
            if (image == null) return;
            var file = editor == null ? ((Choice)Gallery.SelectedItem).File : null;
            if (Faces.HasLayers(file))
            {
                var frames = new Faces();
                frames.Load(file, image);
                var viewer = new Fit(image, null) { Owner = this };
                viewer.ShowLayers(frames);
                return;
            }
            var dialog = new Fit(image, pending ?? Features.Read(file)) { Owner = this };
            if (dialog.ShowDialog() != true) return;
            if (file == null)
            {
                pending = dialog.Result;
                AdjustFace.Content = Lang.Get("Edit fit");
                return;
            }
            try
            {
                dialog.Result.Save(file);
                if (state.Companion == null && file == state.Icon) SetIcon(file, image);
            }
            catch (Exception error) { Alert(error); }
        }

        private void Use(object sender, RoutedEventArgs e)
        {
            try
            {
                var selected = Gallery.SelectedItem as Choice;
                if (editor == null && selected != null && selected.Theme != null)
                {
                    Palette.Apply(selected.Theme, selected.Thumbnail);
                    state.Companion = selected.Name;
                    state.Save(false);
                    Close();
                    return;
                }
                string file = editor == null ? ((Choice)Gallery.SelectedItem).File
                    : Library.Save(source, (BitmapSource)Preview.Source);
                ImageSource image = file == null ? (ImageSource)FindResource("Bean") : Library.Find(file);
                if (image == null)
                {
                    if (editor == null) Refresh();
                    throw new IOException(Lang.Get("This icon is no longer available. Choose another image."));
                }
                if (pending != null) pending.Save(file);
                SetIcon(file, image);
                Close();
            }
            catch (Exception error) { Alert(error); }
        }

        private void SetIcon(string file, ImageSource image)
        {
            Palette.Apply(null, image);
            state.Companion = null;
            state.Icon = file;
            state.Save(false);
        }

        private void Keys(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) GoBack(sender, e);
        }

        private void Alert(Exception error)
        {
            MessageBox.Show(this, error.Message, Lang.Get("Desktop icon"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
