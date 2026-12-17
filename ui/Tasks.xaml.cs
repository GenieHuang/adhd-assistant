using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;

namespace Clementia
{
    public partial class Tasks : Window
    {
        private readonly State state;
        private Todo editing;
        private string language;

        public Tasks(State state)
        {
            InitializeComponent();
            this.state = state;
            ShowDone.IsChecked = state.ShowDone;
            List.ItemsSource = state.Tasks;
            SelectKind();
            Loaded += delegate { Input.Focus(); };
            state.Changed += Refresh;
            Closed += delegate { state.Changed -= Refresh; };
            Refresh();
        }

        private void Refresh()
        {
            if (editing != null && !state.Tasks.Contains(editing))
            {
                editing = state.Tasks.Find(t => t.Id == editing.Id);
                if (editing == null) { Submit.Content = Lang.Get("Add"); Cancel.Visibility = Visibility.Collapsed; Kind.IsEnabled = true; }
            }
            if (language != state.Language)
            {
                language = state.Language;
                SelectKind();
                Submit.Content = editing == null ? Lang.Get("Add") : Lang.Get("Save");
            }
            int remaining = state.Remaining.Count();
            Carry.Content = Lang.Get("Bring forward ({0})", remaining);
            Carry.Visibility = remaining > 0 ? Visibility.Visible : Visibility.Collapsed;
            List.Items.Refresh();
            Empty.Visibility = state.Tasks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            Scroll.Visibility = state.Tasks.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        private void Typing(object sender, RoutedEventArgs e)
        {
            Submit.IsEnabled = !String.IsNullOrWhiteSpace(Input.Text);
            Prompt.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (Problem != null) Problem.Visibility = Visibility.Collapsed;
        }

        private void Choose(object sender, RoutedEventArgs e)
        {
            SelectKind();
            Input.Focus();
        }

        private void SelectKind()
        {
            bool meeting = MeetingTab.IsChecked == true;
            Prompt.Text = meeting ? Lang.Get("Meeting title…") : Lang.Get("Add a task…");
            AutomationProperties.SetName(Input, meeting ? Lang.Get("Meeting title") : Lang.Get("Task"));
            Times.Visibility = meeting ? Visibility.Visible : Visibility.Collapsed;
            TimeHint.Text = Lang.Get("Local time, e.g. 14:30 or 2:30 PM. Today ends at 4 AM.");
            Problem.Visibility = Visibility.Collapsed;
            Scroll.MaxHeight = Math.Max(156, Math.Min(306, SystemParameters.WorkArea.Height - (meeting ? 510 : 380)));
        }

        private void Commit(object sender, RoutedEventArgs e)
        {
            string text = Input.Text.Trim();
            if (text.Length == 0) return;
            var now = DateTime.Now;
            var item = editing ?? new Todo();
            if (MeetingTab.IsChecked == true)
            {
                string error = state.SetMeeting(item, Starts.Text, Ends.Text, now);
                if (error != null)
                {
                    Problem.Text = error;
                    Problem.Visibility = Visibility.Visible;
                    return;
                }
            }
            item.Text = text;
            if (editing == null) state.Tasks.Add(item);
            state.Arrange(now);
            state.Save();
            if (editing == null) Scroll.ScrollToEnd();
            SetEditor(null);
        }

        private void Edit(object sender, RoutedEventArgs e)
        {
            SetEditor((Todo)((FrameworkElement)sender).DataContext);
        }

        private void Remove(object sender, RoutedEventArgs e)
        {
            var task = (Todo)((FrameworkElement)sender).DataContext;
            if (state.Active == task) state.EndFocus(DateTime.Now);
            if (editing == task) SetEditor(null);
            state.Tasks.Remove(task);
            state.Arrange(DateTime.Now);
            state.Save();
        }

        private void PlanDay(object sender, RoutedEventArgs e) { ((Widget)Application.Current.MainWindow).OpenPlanner(); }
        private void Bring(object sender, RoutedEventArgs e) { state.BringForward(DateTime.Now); }

        private void Update(object sender, RoutedEventArgs e)
        {
            if (sender != ShowDone)
            {
                state.Check((Todo)((FrameworkElement)sender).DataContext);
                return;
            }
            state.ShowDone = ShowDone.IsChecked == true;
            state.Save(false);
        }

        private void SetEditor(Todo task)
        {
            editing = task;
            Kind.IsEnabled = task == null;
            if (task != null)
            {
                TaskTab.IsChecked = !task.Meeting;
                MeetingTab.IsChecked = task.Meeting;
            }
            Starts.Text = task != null && task.Meeting ? task.Start.ToString("HH:mm", CultureInfo.InvariantCulture) : "";
            Ends.Text = task != null && task.Meeting ? task.End.ToString("HH:mm", CultureInfo.InvariantCulture) : "";
            SelectKind();
            Input.Text = task == null ? "" : task.Text;
            Submit.Content = task == null ? Lang.Get("Add") : Lang.Get("Save");
            Cancel.Visibility = task == null ? Visibility.Collapsed : Visibility.Visible;
            Input.Focus();
            Input.SelectAll();
        }

        private void CancelEdit(object sender, RoutedEventArgs e) { SetEditor(null); }

        private void Keys(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape) return;
            if (editing != null) SetEditor(null);
            else Close();
        }
    }
}
