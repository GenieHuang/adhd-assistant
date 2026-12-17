using System;
using System.IO;
using System.Linq;
using System.Windows;

namespace Clementia
{
    internal static class ImageDrop
    {
        private static readonly string[] Extensions = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".ico" };
        public static string Filter { get { return Lang.Get("Images") + "|" + String.Join(";", Extensions.Select(ext => "*" + ext)); } }

        public static void Enable(Window target, UIElement hint, Action<string> import)
        {
            target.AllowDrop = true;
            DragEventHandler inspect = (sender, e) =>
            {
                string file = ImageFile(e);
                bool dropped = e.RoutedEvent == DragDrop.PreviewDropEvent;
                e.Handled = true;
                e.Effects = file == null ? DragDropEffects.None : DragDropEffects.Copy;
                hint.Visibility = !dropped && file != null ? Visibility.Visible : Visibility.Collapsed;

                // Finish Explorer's drag operation before opening a modal editor.
                if (dropped && file != null) target.Dispatcher.BeginInvoke(import, file);
            };
            target.PreviewDragEnter += inspect;
            target.PreviewDragOver += inspect;
            target.PreviewDragLeave += delegate { hint.Visibility = Visibility.Collapsed; };
            target.PreviewDrop += inspect;
        }

        private static string ImageFile(DragEventArgs e)
        {
            if ((e.AllowedEffects & DragDropEffects.Copy) == 0) return null;
            var files = e.Data.GetData(DataFormats.FileDrop, false) as string[];
            if (files == null || files.Length != 1 || !File.Exists(files[0])) return null;
            return Extensions.Contains(Path.GetExtension(files[0]), StringComparer.OrdinalIgnoreCase)
                ? files[0] : null;
        }
    }
}
