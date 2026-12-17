using System;
using System.Threading;
using System.Windows;
using System.Windows.Input;

[assembly: System.Reflection.AssemblyTitle("Clementia")]
[assembly: System.Reflection.AssemblyProduct("Clementia")]

namespace Clementia
{
    public partial class App : Application
    {
        private EventWaitHandle wake;
        private RegisteredWaitHandle listener;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            bool first;
            wake = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Clementia.Assistant", out first);
            if (!first)
            {
                wake.Set();
                Shutdown();
                return;
            }

            State state;
            try
            {
                state = State.Load();
            }
            catch (Exception error)
            {
                MessageBox.Show(Lang.Get("Clementia could not read your list. The file was left untouched.") + "\n\n" +
                    State.FilePath + "\n" + error.GetBaseException().Message, "Clementia",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                Shutdown();
                return;
            }

            state.RefreshDay(DateTime.Now, true);
            var widget = new Widget(state);
            MainWindow = widget;
            widget.Show();
            // Launching a second time brings back settings, even if the icon is covered.
            listener = ThreadPool.RegisterWaitForSingleObject(wake, delegate
            {
                Dispatcher.BeginInvoke(new Action(() => widget.OpenSettings()));
            }, null, Timeout.Infinite, false);
        }

        private void Drag(object sender, MouseButtonEventArgs e)
        {
            Window.GetWindow((DependencyObject)sender).DragMove();
        }

        private void Dismiss(object sender, RoutedEventArgs e)
        {
            Window.GetWindow((DependencyObject)sender).Close();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (listener != null) listener.Unregister(null);
            wake.Dispose();
            base.OnExit(e);
        }
    }
}
