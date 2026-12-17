using System;

namespace Clementia
{
    // Keep UTC timestamps instead of counting UI ticks. A delayed tick never loses focus time.
    public sealed class Interval
    {
        public string Id;
        public int Seconds, Banked;
        public DateTime Started;
        public bool Paused;

        public int Elapsed(DateTime now)
        {
            return Banked + (Paused ? 0 : Math.Max(0, (int)(now.ToUniversalTime() - Started).TotalSeconds));
        }

        public void Toggle(DateTime now)
        {
            if (Paused) Started = now.ToUniversalTime();
            else Banked = Elapsed(now);
            Paused = !Paused;
        }

        public string Display(DateTime now)
        {
            int left = Seconds - Elapsed(now);
            var span = TimeSpan.FromSeconds(Math.Abs(left));
            return (left <= 0 ? "+" : "") + ((int)span.TotalMinutes).ToString("00") + ":" + span.Seconds.ToString("00");
        }
    }

    public sealed partial class State
    {
        public bool StartFocus(DateTime now)
        {
            var task = Next;
            if (Focus != null || Rest != null || task == null || Gap(now, task.Minutes, Meetings) > now) return false;
            Focus = new Interval { Id = task.Id, Seconds = task.Minutes * 60, Started = now.ToUniversalTime() };
            Snoozed = default(DateTime);
            Arrange(now);
            Save();
            return true;
        }

        internal void EndFocus(DateTime now)
        {
            if (Active != null) Active.Spent += Focus.Elapsed(now);
            Focus = null;
            Ready = now;
        }

        // A last-session "not yet" queues exactly one more session of the same length.
        public bool FinishSession(DateTime now)
        {
            var task = Active;
            if (task == null || Rest != null || Focus.Elapsed(now) < Focus.Seconds) return false;
            EndFocus(now);
            task.Finished++;
            if (task.Finished == task.Sessions) task.Sessions++;
            Arrange(now);
            Save();
            return true;
        }

        public void ToggleBreak(DateTime now)
        {
            if (Rest == null)
            {
                if (Focus != null && !Focus.Paused) Focus.Toggle(now);
                Rest = new Interval { Seconds = BreakMinutes * 60, Started = now.ToUniversalTime() };
            }
            else
            {
                Rest = null;
                Ready = now;
            }
            Arrange(now);
            Save();
        }
    }
}
