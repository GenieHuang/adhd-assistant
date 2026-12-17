using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace Clementia
{
    public partial class Planner : Window
    {
        private readonly State state;
        private CancellationTokenSource request;
        private Plan plan;
        private string language;

        public Planner(State state)
        {
            InitializeComponent();
            this.state = state;
            Page.MaxHeight = Math.Max(280, SystemParameters.WorkArea.Height - 155);
            var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            clock.Tick += delegate { ShowTime(); };
            clock.Start();
            Loaded += delegate { Prompt.Focus(); };
            state.Changed += Refresh;
            Closed += delegate
            {
                clock.Stop();
                state.Changed -= Refresh;
                if (request != null) request.Cancel();
            };
            Refresh();
        }

        private void Refresh()
        {
            if (language != state.Language)
            {
                language = state.Language;
                Send.Content = request == null ? Lang.Get("Submit") : Lang.Get("Cancel request");
                if (plan != null) Rows.Items.Refresh();
                else Status.Text = request == null ? "" : Lang.Get("Planning with {0}…", state.Provider);
            }
            Provider.Text = state.Provider + "  ·  " + Client.Model(state);
            ShowTime();
            ShowLatest();
            int count = state.Remaining.Count();
            Previous.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
            Carry.Content = Lang.Get("Include unfinished work from earlier days ({0})", count);
            Earlier.Text = String.Join("\n", state.Remaining.Select(t => Lang.Date(t.Origin, false) + "   " + t.Text));
            if (plan != null && !plan.Current(state))
            {
                InvalidatePlan(null, null);
                Status.Text = Lang.Get("Your list or settings changed. Submit again for an updated proposal.");
            }
        }

        private void ShowTime()
        {
            var now = DateTime.Now;
            Context.Text = Lang.Date(now, true) + "  " + now.ToString("HH:mm") + "   ·   " +
                Lang.Get("{0} open today   ·   {1} focus", state.Tasks.Count(t => !t.Done), Lang.Get(state.Peak));
        }

        private void ShowLatest()
        {
            Latest.Visibility = state.LatestRequest == null ? Visibility.Collapsed : Visibility.Visible;
            Submitted.Text = state.SubmittedAt.ToString("HH:mm");
            SentText.Text = state.LatestRequest == "" ? Lang.Get("Plan my existing tasks.") : state.LatestRequest;
            Reuse.Visibility = String.IsNullOrEmpty(state.LatestRequest) ? Visibility.Collapsed : Visibility.Visible;
            Reuse.IsEnabled = request == null && Prompt.Text.Length == 0;
        }

        private void ReusePrompt(object sender, RoutedEventArgs e)
        {
            Prompt.Text = state.LatestRequest;
            Prompt.CaretIndex = Prompt.Text.Length;
            Prompt.Focus();
        }

        private void InvalidatePlan(object sender, RoutedEventArgs e)
        {
            if (Proposal == null) return;
            plan = null;
            Proposal.Visibility = Visibility.Collapsed;
            Example.Visibility = Prompt.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            Reuse.IsEnabled = request == null && Prompt.Text.Length == 0;
            Status.Text = "";
        }

        private async void Submit(object sender, RoutedEventArgs e)
        {
            if (request != null) { request.Cancel(); return; }
            var now = DateTime.Now;
            state.RefreshDay(now);
            bool carry = Carry.IsChecked == true;
            string prompt = Prompt.Text.Trim();
            if (prompt == "" && state.Tasks.All(t => t.Done) && (!carry || !state.Remaining.Any()))
            {
                Status.Text = Lang.Get("Describe a task or meeting first.");
                return;
            }
            int revision = state.Revision;
            request = new CancellationTokenSource();
            state.LatestRequest = prompt;
            state.SubmittedAt = now;
            Prompt.Clear();
            InvalidatePlan(null, null);
            ShowLatest();
            Message.ScrollToTop();
            Send.Content = Lang.Get("Cancel request");
            Status.Text = Lang.Get("Planning with {0}…", state.Provider);
            Prompt.IsReadOnly = true;
            Carry.IsEnabled = false;
            try
            {
                string answer = await Client.Send(state.Provider, Client.Body(state, now, prompt, carry), request.Token);
                if (!IsLoaded || request.IsCancellationRequested) return;
                if (revision != state.Revision) throw new PlanError(Lang.Get("Your list changed. Submit again to include the latest changes."));
                plan = Plan.Parse(state, answer, carry, DateTime.Now);
                Status.Text = String.IsNullOrWhiteSpace(plan.Note) ? Lang.Get("Review the proposal before accepting.") : plan.Note;
                Rows.ItemsSource = plan.Tasks.OrderBy(t => t.At).Select(t => new {
                    Item = t,
                    Estimate = plan.Estimates.ContainsKey(t.Id) ? plan.Estimates[t.Id] : null
                }).ToList();
                Proposal.Visibility = Visibility.Visible;
                Page.ScrollToEnd();
            }
            catch (PlanError error) { Status.Text = error.Message; }
            catch (OperationCanceledException) { Status.Text = Lang.Get("Request canceled or timed out. Your list is unchanged."); }
            catch { Status.Text = Lang.Get("Unable to get a valid plan. Check the connection and model. Your list is unchanged."); }
            finally
            {
                request.Dispose();
                request = null;
                Prompt.IsReadOnly = false;
                Carry.IsEnabled = true;
                Send.Content = Lang.Get("Submit");
                ShowLatest();
            }
        }

        private void Accept(object sender, RoutedEventArgs e)
        {
            if (plan == null) return;
            try { plan.Apply(state, DateTime.Now); Close(); }
            catch (PlanError error) { Status.Text = error.Message; }
        }

        private void Configure(object sender, RoutedEventArgs e)
        {
            ((Widget)Application.Current.MainWindow).OpenSettings().ShowAI();
        }
    }
}
