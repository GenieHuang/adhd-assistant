using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace Clementia
{
    public partial class Widget
    {
        private readonly DispatcherTimer daily = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private bool bedtime, expired, overtime;
        private int reminder;
        private string praise;
        private long praiseUntil;

        private void UpdateDay(object sender, EventArgs args)
        {
            var now = DateTime.Now;
            state.RefreshDay(now);
            Announce(now);
            React();
            if (Peek.IsOpen) RenderTimer(now);
        }

        private void Praise(string text)
        {
            praise = text;
            praiseUntil = time.ElapsedMilliseconds + 12000;
            Say(text);
            if (Peek.IsOpen) RenderTimer(DateTime.Now);
        }

        private void RenderTimer(DateTime now)
        {
            var task = state.Next;
            var run = state.Rest ?? state.Focus;
            var meeting = state.Meetings.FirstOrDefault();
            var nextFree = task == null ? now : State.Gap(now, task.Minutes, state.Meetings);
            int alert = state.Reminder(now);
            string note = time.ElapsedMilliseconds < praiseUntil ? praise :
                alert == 2 ? Lang.Get("Hmph! I’m ready when you are. Shall we start?") :
                alert == 1 ? Lang.Get("Ready for a little focus time together?") : "";
            if (state.Night(now)) note = (Lang.Get("Time for bed. Your unfinished work will be here tomorrow.") + " " + note).Trim();
            Notice.Text = note;
            Notice.Visibility = note == "" ? Visibility.Collapsed : Visibility.Visible;
            Meeting.Visibility = meeting == null ? Visibility.Collapsed : Visibility.Visible;
            if (meeting != null)
                Meeting.Text = (meeting.Start <= now ? Lang.Get("In progress") : Lang.Get("Meeting")) + "  ·  " +
                    meeting.Start.ToString("HH:mm") + "–" + meeting.End.ToString("HH:mm") + "   " + meeting.Text;

            Timing.Visibility = run == null ? Visibility.Collapsed : Visibility.Visible;
            Primary.Visibility = task == null && run == null ? Visibility.Collapsed : Visibility.Visible;
            Secondary.Visibility = Visibility.Collapsed;
            Secondary.IsEnabled = true;
            RestButton.Visibility = state.Rest != null ? Visibility.Collapsed : Visibility.Visible;
            RestButton.Content = Lang.Get("Start break  ·  {0} min", state.BreakMinutes);
            Primary.IsEnabled = true;
            expired = run != null && run.Elapsed(now) >= run.Seconds;
            if (run != null)
            {
                Digits.Text = run.Display(now);
                Progress.Value = Math.Min(1, (double)run.Elapsed(now) / run.Seconds);
                Secondary.Visibility = Visibility.Visible;
                Secondary.Content = run.Paused ? Lang.Get("Resume") : Lang.Get("Pause");
                if (state.Rest != null)
                {
                    Phase.Text = run.Paused ? Lang.Get("BREAK PAUSED") : expired ? Lang.Get("EXTRA BREAK TIME") : Lang.Get("BREAK");
                    Subject.Text = Lang.Get("Rest or play");
                    Prompt.Text = state.Focus == null ? Lang.Get("Return whenever you’re ready.") : Lang.Get("Your focus session is paused.");
                    Primary.Content = Lang.Get("End break");
                    return;
                }
            }
            if (task == null)
            {
                if (state.Tasks.Any(t => t.Untimed && !t.Done))
                {
                    Phase.Text = Lang.Get("UNTIMED");
                    Subject.Text = Lang.Get("Ready to plan");
                    Prompt.Text = Lang.Get("Use AI planner to estimate each task’s sessions, or check off tasks anytime.");
                    return;
                }
                Phase.Text = Lang.Get("FREE TIME");
                Subject.Text = state.Tasks.Count > 0 && state.Tasks.All(t => t.Done) ? Lang.Get("All done for today") : Lang.Get("No focus tasks yet");
                Prompt.Text = Lang.Get("Take a break or plan your next task.");
                return;
            }

            Subject.Text = task.Text;
            string progress = Lang.Get("Session {0} of {1}", task.Finished + 1, task.Sessions);
            if (run == null)
            {
                Phase.Text = Lang.Get("NEXT UP") + (task.At > now ? "   ·   " + task.At.ToString("HH:mm") : "");
                Prompt.Text = progress + "   ·   " + Lang.Get("{0} min", task.Minutes);
                Primary.Content = Lang.Get("Start focus");
                if (nextFree > now)
                {
                    Primary.IsEnabled = false;
                    Prompt.Text += "   ·   " + Lang.Get("Free at {0}", nextFree.ToString("HH:mm"));
                }
                if (alert > 0)
                {
                    Secondary.Visibility = Visibility.Visible;
                    Secondary.Content = Lang.Get("Snooze 5 min");
                }
                return;
            }

            Phase.Text = (run.Paused ? Lang.Get("PAUSED") : expired ? Lang.Get("EXTRA FOCUS") : Lang.Get("FOCUS")) + "   ·   " + progress;
            Primary.Content = Lang.Get("Completed");
            if (run.Paused)
            {
                var resume = state.ResumeAt(now);
                Secondary.IsEnabled = resume <= now;
                Prompt.Text = resume > now ? Lang.Get("Resume after the meeting at {0}.", resume.ToString("HH:mm")) : Lang.Get("Resume when you’re ready.");
            }
            else if (!expired) Prompt.Text = Lang.Get("Finish early whenever the task is done.");
            else if (task.Finished + 1 == task.Sessions)
            {
                Prompt.Text = Lang.Get("Did you finish? Keep going or queue one more.");
                Secondary.Content = Lang.Get("Not yet · +{0} min", task.Minutes);
            }
            else
            {
                Prompt.Text = Lang.Get("Keep going or finish this session.");
                Secondary.Content = Lang.Get("Finish session");
            }
        }

        private void ActionClick(object sender, RoutedEventArgs e)
        {
            praiseUntil = 0;
            if (state.Rest != null)
            {
                state.ToggleBreak(DateTime.Now);
                Say(state.Focus == null ? Lang.Get("Break over! Feeling refreshed?") : Lang.Get("Ready to resume?"));
            }
            else if (state.Active != null)
            {
                var task = state.Active;
                task.Done = true;
                state.Check(task);
            }
            else if (state.StartFocus(DateTime.Now)) Say(Lang.Get("Let’s focus together!"));
        }

        private void Alternate(object sender, RoutedEventArgs e)
        {
            var now = DateTime.Now;
            var run = state.Rest ?? state.Focus;
            if (run == null)
            {
                state.Snoozed = now.AddMinutes(5);
                state.Save(false);
                Say(Lang.Get("I’ll wait five minutes."));
            }
            else if (state.Rest == null && expired && !run.Paused)
            {
                bool extra = state.Active.Finished + 1 == state.Active.Sessions;
                if (state.FinishSession(now))
                    Praise(extra ? Lang.Get("Keep going! One more session.") : Lang.Get("Nice work! Take a breather?"));
            }
            else
            {
                if (state.Rest == null && state.ResumeAt(now) > now) return;
                run.Toggle(now);
                state.Save();
                Say(run.Paused ? Lang.Get("Paused. Take your time.") : state.Rest != null ? Lang.Get("Back to your break!") : Lang.Get("Back to it!"));
            }
        }

        private void BreakClick(object sender, RoutedEventArgs e)
        {
            praiseUntil = 0;
            state.ToggleBreak(DateTime.Now);
            gameUntil = time.ElapsedMilliseconds + 2800;
            Say(Lang.Get("Break time! Enjoy it."));
        }
    }
}
