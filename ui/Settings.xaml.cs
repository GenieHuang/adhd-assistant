using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Input;

namespace Clementia
{
    public partial class Settings : Window
    {
        private readonly State state;
        private static readonly string[] Peaks = { "Flexible", "Morning", "Afternoon", "Evening", "Night" };

        public Settings(State state)
        {
            InitializeComponent();
            this.state = state;
            KeyPath.Text = Path.Combine("%LOCALAPPDATA%", new FileInfo(State.FilePath).Directory.Name, "Keys");
            Languages.ItemsSource = new[] { "English", "简体中文" };
            Languages.SelectedIndex = state.Language == "zh-CN" ? 1 : 0;
            Pages.MaxHeight = Math.Max(270, SystemParameters.WorkArea.Height - 155);
            BreakTime.Text = state.BreakMinutes.ToString();
            GentleTime.Text = state.Gentle.ToString();
            PoutTime.Text = state.Pout.ToString();
            Bed.IsChecked = state.BedEnabled;
            Bubbles.IsChecked = state.Bubbles;
            BedTime.Text = TimeSpan.FromMinutes(state.Bedtime).ToString(@"hh\:mm");
            WakeTime.Text = TimeSpan.FromMinutes(state.Wake).ToString(@"hh\:mm");
            ShowPeaks(Array.IndexOf(Peaks, state.Peak));
            Preferences.Text = state.Preferences;
            Provider.ItemsSource = new[] { "OpenAI", "DeepSeek" };
            Provider.SelectedItem = state.Provider;
            OnTop.IsChecked = state.OnTop;
            Locked.IsChecked = state.Locked;
            Animate.IsChecked = state.Animate;
            Level.ItemsSource = System.Enum.GetValues(typeof(Intensity));
            Level.SelectedItem = state.Motion;
            SizeSlider.Maximum = State.MaxSize;
            SizeSlider.Minimum = State.MinSize;
            SyncSize();
            DescribeMotion();
            state.Modes.Changed += DescribeMotion;
            state.Changed += SyncSize;
            Closed += delegate
            {
                Secret.Clear();
                if (testing != null) testing.Cancel();
                state.Modes.Changed -= DescribeMotion;
                state.Changed -= SyncSize;
            };
        }

        private void ShowPeaks(int index)
        {
            Peak.ItemsSource = Array.ConvertAll(Peaks, key => Lang.Get(key));
            Peak.SelectedIndex = Math.Max(0, index);
        }

        private void SetLanguage(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (!IsLoaded || Languages.SelectedIndex < 0) return;
            state.Language = Languages.SelectedIndex == 1 ? "zh-CN" : "en";
            Lang.Apply(state.Language);
            ShowPeaks(Peak.SelectedIndex);
            Level.Items.Refresh();
            DescribeMotion();
            KeyInfo();
            FocusStatus.Text = AIStatus.Text = "";
            state.Save(false);
        }

        private void SaveFocus(object sender, RoutedEventArgs e)
        {
            int pause, gentle, pout;
            DateTime bed, wake;
            if (!Int32.TryParse(BreakTime.Text, out pause) || pause < 1 || pause > 180 ||
                !Int32.TryParse(GentleTime.Text, out gentle) || gentle < 1 ||
                !Int32.TryParse(PoutTime.Text, out pout) || pout <= gentle || pout > 720)
            {
                FocusStatus.Text = Lang.Get("Use a 1–180 minute break and increasing reminders from 1 to 720 minutes.");
                return;
            }
            if (!DateTime.TryParseExact(BedTime.Text, "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out bed) ||
                !DateTime.TryParseExact(WakeTime.Text, "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out wake) || bed == wake)
            {
                FocusStatus.Text = Lang.Get("Use two different 24-hour times, such as 01:30 and 09:00.");
                return;
            }
            state.BedEnabled = Bed.IsChecked == true;
            state.Bubbles = Bubbles.IsChecked == true;
            state.Bedtime = (int)bed.TimeOfDay.TotalMinutes;
            state.Wake = (int)wake.TimeOfDay.TotalMinutes;
            state.BreakMinutes = pause;
            state.Gentle = gentle;
            state.Pout = pout;
            state.Peak = Peaks[Peak.SelectedIndex];
            state.Preferences = Preferences.Text.Trim();
            state.Arrange(DateTime.Now);
            state.Save();
            FocusStatus.Text = Lang.Get("Preferences saved.");
        }

        internal void ShowAI() { Tabs.SelectedItem = AI; }
        private CancellationTokenSource testing;
        private string Selected { get { return (string)Provider.SelectedItem; } }

        private void ChooseProvider(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (Selected == null || state == null) return;
            Secret.Clear();
            Model.Text = Selected == "OpenAI" ? state.OpenModel : state.DeepModel;
            AIStatus.Text = "";
            KeyInfo();
        }

        private void KeyInfo()
        {
            bool saved = Clementia.Keys.Exists(Selected);
            KeyStatus.Text = saved ? Lang.Get("Key saved. Leave blank to keep it.") : Lang.Get("No key saved for {0}.", Selected);
            Test.IsEnabled = saved && testing == null;
            Forget.IsEnabled = saved && testing == null;
        }

        private void SaveAI(object sender, RoutedEventArgs e)
        {
            string model = Model.Text.Trim();
            if (model.StartsWith("sk-", StringComparison.OrdinalIgnoreCase) ||
                !System.Text.RegularExpressions.Regex.IsMatch(model, @"^[a-zA-Z0-9_.:-]{1,100}$"))
            {
                AIStatus.Text = Lang.Get("Enter a model name.");
                return;
            }
            try
            {
                using (var value = Secret.SecurePassword)
                    if (value.Length > 0) Clementia.Keys.Save(Selected, Secret.Password.Trim());
                state.Provider = Selected;
                if (Selected == "OpenAI") state.OpenModel = model;
                else state.DeepModel = model;
                state.Save();
                AIStatus.Text = Lang.Get("{0} selected for planning.", Selected);
            }
            catch { AIStatus.Text = Lang.Get("Could not save this key securely. Check the key and Windows folder permissions."); }
            finally { Secret.Clear(); KeyInfo(); }
        }

        private void RemoveKey(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(this, Lang.Get("Remove the saved {0} key?", Selected), "Clementia", MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            try { Clementia.Keys.Delete(Selected); AIStatus.Text = Lang.Get("Saved key removed."); }
            catch { AIStatus.Text = Lang.Get("Could not remove the key. Check folder permissions."); }
            Secret.Clear();
            KeyInfo();
        }

        private async void TestKey(object sender, RoutedEventArgs e)
        {
            if (testing != null) return;
            testing = new CancellationTokenSource();
            Provider.IsEnabled = false;
            KeyInfo();
            AIStatus.Text = Lang.Get("Testing the saved key without sending tasks…");
            try
            {
                await Client.Send(Selected, null, testing.Token);
                AIStatus.Text = Lang.Get("Connected to {0}.", Selected);
            }
            catch (PlanError error) { AIStatus.Text = error.Message; }
            catch { AIStatus.Text = Lang.Get("Connection failed. Check your internet connection."); }
            finally
            {
                testing.Dispose();
                testing = null;
                Provider.IsEnabled = true;
                KeyInfo();
            }
        }

        private void Customize(object sender, RoutedEventArgs e)
        {
            new Icons(state) { Owner = this }.ShowDialog();
        }

        private void SyncSize()
        {
            SizeSlider.Value = state.Size;
            SizeLabel.Text = Lang.Get("{0} px", state.Size);
            Smaller.IsEnabled = state.Size > State.MinSize;
            Larger.IsEnabled = state.Size < State.MaxSize;
        }

        private void Nudge(object sender, RoutedEventArgs e)
        {
            state.Resize(state.Size + (sender == Larger ? 1 : -1));
        }

        private void Resize(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (IsLoaded) state.Resize((int)e.NewValue);
        }

        private void SetLevel(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded || Level.SelectedItem == null) return;
            state.Motion = (Intensity)Level.SelectedItem;
            state.Save(false);
            DescribeMotion();
        }

        private void DescribeMotion()
        {
            if (!state.Animate) MotionHint.Text = Lang.Get("Turn on animations to choose a mode.");
            else if (state.Motion == Intensity.Auto)
            {
                switch (state.Modes.Current)
                {
                    case Intensity.Playful: MotionHint.Text = Lang.Get("Playful now. Clementia will settle in a few seconds."); break;
                    case Intensity.Normal: MotionHint.Text = Lang.Get("Normal now. Click or drag Clementia to see Playful."); break;
                    default: MotionHint.Text = Lang.Get("Calm now. Move near Clementia to see Normal."); break;
                }
            }
            else if (state.Motion == Intensity.Calm) MotionHint.Text = Lang.Get("Still at rest, with small hops and no automatic spins.");
            else if (state.Motion == Intensity.Normal) MotionHint.Text = Lang.Get("Gentle floating and medium hops.");
            else MotionHint.Text = Lang.Get("A lively sway, bigger jumps and stronger swings.");
        }

        private void Update(object sender, RoutedEventArgs e)
        {
            state.OnTop = OnTop.IsChecked == true;
            state.Locked = Locked.IsChecked == true;
            state.Animate = Animate.IsChecked == true;
            state.Save(false);
            DescribeMotion();
        }

        private void Reset(object sender, RoutedEventArgs e)
        {
            state.Left = state.Top = null;
            state.Save(false);
        }

        private void Quit(object sender, RoutedEventArgs e) { Application.Current.Shutdown(); }

        private void Keys(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) Close();
        }
    }
}
