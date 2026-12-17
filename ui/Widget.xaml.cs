using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Screen = System.Windows.Forms.Screen;

namespace Clementia
{
    public partial class Widget : Window
    {
        private readonly State state;
        private readonly DispatcherTimer hide = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        private readonly DispatcherTimer single = new DispatcherTimer();
        private Point press;
        private bool doublePress;
        private string language;

        public Widget(State state)
        {
            this.state = state;
            Lang.Apply(state.Language);
            InitializeComponent();
            Figure.Geometry = Surface();
            ImageDrop.Enable(this, DropHint, Import);
            var choice = Palette.Find(state.Companion);
            Palette.Apply(choice, choice != null ? choice.Thumbnail :
                (ImageSource)Library.Find(state.Icon) ?? (ImageSource)FindResource("Bean"));
            Peek.CustomPopupPlacementCallback = Placement;
            Speech.CustomPopupPlacementCallback = SpeechPlacement;
            quiet.Tick += delegate { Hush(); };
            LocationChanged += delegate { Hush(); };
            single.Tick += delegate { single.Stop(); Open(() => new Tasks(state)); };
            hide.Tick += delegate
            {
                hide.Stop();
                if (!Spot.IsMouseOver && !Bubble.IsMouseOver) Peek.IsOpen = false;
            };
            SourceInitialized += delegate { Position(); };
            SystemEvents.DisplaySettingsChanged += DisplaysChanged;
            SystemEvents.TimeChanged += ClockChanged;
            state.Changed += Refresh;
            state.Completed += Celebrate;
            clock.Tick += Tick;
            daily.Tick += UpdateDay;
            daily.Start();
            Closed += delegate
            {
                SystemEvents.DisplaySettingsChanged -= DisplaysChanged;
                SystemEvents.TimeChanged -= ClockChanged;
                daily.Stop();
                Hush();
                clock.Stop();
                hide.Stop();
                single.Stop();
                state.Changed -= Refresh;
                state.Completed -= Celebrate;
            };
            Refresh();
            UpdateDay(null, null);
        }

        private void Refresh()
        {
            if (language != state.Language)
            {
                language = state.Language;
                praiseUntil = 0;
                Hush();
            }
            if (!state.Bubbles) Hush();
            Topmost = state.OnTop;
            if (Spot.Width != state.Size || !state.Left.HasValue)
            {
                // Give the artwork room to move without moving the hit target or the saved anchor.
                double side = Math.Ceiling(state.Size * 0.26);
                double head = Math.Ceiling(state.Size * 0.45);
                Spot.Width = Spot.Height = state.Size;
                Spot.Margin = DropHint.Margin = new Thickness(side, head, side, side);
                Width = state.Size + side * 2;
                Height = state.Size + head + side;
                Ground.Width = state.Size * 0.83;
                Ground.Height = state.Size * 0.115;
                Ground.Margin = new Thickness(0, 0, 0, -Ground.Height * 0.32);
                if (IsLoaded) Position();
            }
            Motion();
            if (Peek.IsOpen) Fill();
        }

        private static void ClockChanged(object sender, EventArgs e)
        {
            TimeZoneInfo.ClearCachedData();
        }

        private void DisplaysChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(Position));
        }

        // Screen uses physical pixels while WPF positions are in device-independent units.
        private void Position()
        {
            var home = SystemParameters.WorkArea;
            Place(state.Left ?? home.Right - state.Size - 22, state.Top ?? home.Bottom - state.Size - 12);
        }

        private void Place(double x, double y)
        {
            var source = PresentationSource.FromVisual(this);
            if (source == null) return;
            var scale = source.CompositionTarget.TransformToDevice;
            var area = Screen.FromRectangle(new System.Drawing.Rectangle(
                (int)(x * scale.M11), (int)(y * scale.M22),
                (int)(state.Size * scale.M11), (int)(state.Size * scale.M22))).WorkingArea;
            Left = Math.Max(area.Left / scale.M11, Math.Min(x, area.Right / scale.M11 - state.Size)) - Spot.Margin.Left;
            Top = Math.Max(area.Top / scale.M22, Math.Min(y, area.Bottom / scale.M22 - state.Size)) - Spot.Margin.Top;
        }

        private static CustomPopupPlacement[] Placement(Size panel, Size icon, Point offset)
        {
            // Align either edge with the icon. WPF chooses the first location that fits.
            return new[] {
                new CustomPopupPlacement(new Point(icon.Width - panel.Width, -panel.Height), PopupPrimaryAxis.Horizontal),
                new CustomPopupPlacement(new Point(0, -panel.Height), PopupPrimaryAxis.Horizontal),
                new CustomPopupPlacement(new Point(icon.Width - panel.Width, icon.Height), PopupPrimaryAxis.Horizontal),
                new CustomPopupPlacement(new Point(0, icon.Height), PopupPrimaryAxis.Horizontal)
            };
        }

        private void Reveal(object sender, MouseEventArgs e)
        {
            hide.Stop();
            if (Peek.IsOpen || single.IsEnabled || dragging || e.LeftButton == MouseButtonState.Pressed) return;
            Fill();
            Scroll.ScrollToTop();
            Peek.IsOpen = true;
            React();
        }

        private void Fill()
        {
            var visible = state.Tasks.Where(t => state.ShowDone || !t.Done).OrderBy(t => t.Done).ThenBy(t => t.Untimed).ThenBy(t => t.At).ToList();
            Preview.ItemsSource = visible;
            Count.Text = Lang.Get("{0} left", state.Tasks.Count(t => !t.Done));
            Badge.Visibility = state.Tasks.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            Manage.Content = state.Tasks.Count == 0 ? Lang.Get("+  Add a task") : Lang.Get("Edit list");
            int count = state.Remaining.Count();
            Earlier.Content = Lang.Get("{0} unfinished from earlier days · Plan today", count);
            Earlier.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
            var source = PresentationSource.FromVisual(this);
            if (source != null)
            {
                var origin = Spot.PointToScreen(new Point());
                var area = Screen.FromPoint(new System.Drawing.Point((int)origin.X, (int)origin.Y)).WorkingArea;
                double scale = source.CompositionTarget.TransformToDevice.M22;
                double space = Math.Max((origin.Y - area.Top) / scale, (area.Bottom - origin.Y) / scale - state.Size);
                Panel.MaxHeight = Math.Max(220, Math.Min(550, space - 58));
            }
            RenderTimer(DateTime.Now);
        }

        private void Stay(object sender, MouseEventArgs e) { hide.Stop(); }
        private void Leave(object sender, MouseEventArgs e) { hide.Start(); }
        private void Check(object sender, RoutedEventArgs e)
        {
            state.Check((Todo)((FrameworkElement)sender).DataContext);
        }

        private void Fold(object sender, EventArgs e)
        {
            React();
        }

        private void Zoom(object sender, MouseWheelEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
            single.Stop();
            state.Resize(state.Size + 4 * Math.Sign(e.Delta));
            Peek.IsOpen = false;
            e.Handled = true;
        }

        private void Press(object sender, MouseButtonEventArgs e)
        {
            doublePress = single.IsEnabled && e.ClickCount >= 2;
            single.Stop();
            Peek.IsOpen = false;
            press = e.GetPosition(Spot);
            Spot.CaptureMouse();
        }

        private void Move(object sender, MouseEventArgs e)
        {
            if (!Spot.IsMouseCaptured || state.Locked || e.LeftButton != MouseButtonState.Pressed) return;
            var delta = e.GetPosition(Spot) - press;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;

            Spot.ReleaseMouseCapture();
            Peek.IsOpen = false;
            dragging = true;
            BeginSwing();
            React();
            try { DragMove(); }
            finally { dragging = false; React(); }
            Place(Left + Spot.Margin.Left, Top + Spot.Margin.Top);
            state.Left = Left + Spot.Margin.Left;
            state.Top = Top + Spot.Margin.Top;
            state.Save(false);
            Hop(0.085, false);
        }

        private void Release(object sender, MouseButtonEventArgs e)
        {
            if (!Spot.IsMouseCaptured) return;
            Spot.ReleaseMouseCapture();
            if (!Spot.IsMouseOver) return;
            ClickIcon(doublePress);
        }

        private void ClickIcon(bool spin)
        {
            single.Stop();
            if (!state.Animate) { Edit(this, null); return; }
            if (spin && mascot != null)
            {
                allDone = false;
                happyUntil = time.ElapsedMilliseconds + 1600;
                React();
            }
            Hop(spin ? 0.2 : 0.095, spin && mascot == null);
            if (spin) return;
            single.Interval = TimeSpan.FromMilliseconds(System.Windows.Forms.SystemInformation.DoubleClickTime);
            single.Start();
        }

        private T Open<T>(Func<T> create) where T : Window
        {
            single.Stop();
            Peek.IsOpen = false;
            var panel = Application.Current.Windows.OfType<T>().FirstOrDefault();
            if (panel == null)
            {
                panel = create();
                panel.Show();
            }
            panel.Activate();
            return panel;
        }

        private void Import(string file)
        {
            single.Stop();
            Peek.IsOpen = false;
            var icons = new Icons(state) { WindowStartupLocation = WindowStartupLocation.CenterScreen };
            icons.Loaded += delegate { icons.Import(file); };
            icons.ShowDialog();
        }

        private void Edit(object sender, RoutedEventArgs e) { Open(() => new Tasks(state)); }
        private void Configure(object sender, RoutedEventArgs e) { OpenSettings(); }
        public Settings OpenSettings() { return Open(() => new Settings(state)); }
        public void OpenPlanner() { Open(() => new Planner(state)); }
        private void PlanDay(object sender, RoutedEventArgs e) { OpenPlanner(); }
    }
}
