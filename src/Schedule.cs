using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Serialization;

namespace Clementia
{
    public sealed class Todo
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string Text { get; set; }
        public bool Done { get; set; }
        public DateTime Start, Origin;
        public bool Meeting;
        public int Minutes, Sessions = 1, Finished, Spent;
        [XmlIgnore] public DateTime At;

        public bool Untimed { get { return !Meeting && Minutes == 0; } }
        public DateTime End { get { return Start.AddMinutes(Minutes); } }
        public string Details
        {
            get
            {
                if (Meeting) return Start.ToString("HH:mm") + " – " + End.ToString("HH:mm") + "   " + Lang.Get("Meeting");
                if (Untimed) return Done ? Lang.Get("Completed") : Lang.Get("Untimed · Use AI planner to estimate");
                string prefix = At == default(DateTime) || Done ? "" : At.ToString("HH:mm") + "   ";
                return prefix + Lang.Get("{0} min × {1}", Minutes, Sessions) +
                    (Finished > 0 && !Done ? "   ·   " + Lang.Get("{0} finished", Finished) : "");
            }
        }

        public Todo Copy() { return (Todo)MemberwiseClone(); }
    }

    public sealed partial class State
    {
        public static DateTime DayOf(DateTime now) { return now.AddHours(-4).Date; }
        public IEnumerable<Todo> Remaining { get { return History.Where(t => !t.Meeting && !t.Done); } }
        public Todo Active { get { return Focus == null ? null : Tasks.Find(t => t.Id == Focus.Id); } }
        public Todo Next { get { return Active ?? Tasks.FirstOrDefault(t => !t.Done && !t.Meeting && !t.Untimed); } }

        public bool Night(DateTime now)
        {
            int minute = now.Hour * 60 + now.Minute;
            return BedEnabled && (Bedtime < Wake ? minute >= Bedtime && minute < Wake : minute >= Bedtime || minute < Wake);
        }

        public void RefreshDay(DateTime now, bool startup = false)
        {
            var day = DayOf(now);
            bool changed = false;
            if (startup)
            {
                // Old manual entries had a placeholder. Accepted plans always set Start.
                foreach (var t in Tasks.Where(t => !t.Done && !t.Meeting && t.Start == default(DateTime) &&
                    t.Origin == default(DateTime) && t.Minutes == 25 && t.Sessions == 1 &&
                    t.Finished == 0 && t.Spent == 0 && t != Active))
                {
                    t.Minutes = 0;
                    changed = true;
                }
            }
            if (Day == default(DateTime))
            {
                // Existing undated lists belong to the first day the upgrade runs.
                Day = day;
                Ready = now;
                changed = Tasks.Count > 0;
            }
            else if (Day < day)
            {
                LatestRequest = null;
                SubmittedAt = default(DateTime);
                // An open app can keep timing across 4 AM. On a later boot, offer old work for review.
                if (startup)
                {
                    if (Focus != null) EndFocus(Day.AddDays(1).AddHours(4));
                    Rest = null;
                }
                var current = Active;
                foreach (var task in Tasks)
                {
                    if (task == current) continue;
                    if (task.Origin == default(DateTime)) task.Origin = Day;
                    History.Add(task);
                }
                Tasks.Clear();
                if (current != null) Tasks.Add(current);
                Day = day;
                Ready = now;
                Snoozed = default(DateTime);
                changed = true;
            }
            foreach (var meeting in Tasks.Where(t => t.Meeting && !t.Done && t.End <= now))
            {
                meeting.Done = true;
                if (Ready < meeting.End) Ready = meeting.End;
                changed = true;
            }
            // If the user waited, the original gap before a meeting may have disappeared.
            var next = Next;
            if (next != null && Focus == null && Rest == null && next.At <= now && Gap(now, next.Minutes, Meetings) > now)
            {
                Ready = now;
                changed = true;
            }
            if (changed || Tasks.Any(t => !t.Done && !t.Untimed && t.At == default(DateTime))) Arrange(now);
            if (changed) Save();
        }

        public void BringForward(DateTime now)
        {
            foreach (var task in Remaining.ToList())
            {
                History.Remove(task);
                task.Start = default(DateTime);
                Tasks.Add(task);
            }
            Ready = now;
            Arrange(now);
            Save();
        }

        public IEnumerable<Todo> Meetings
        {
            get { return Tasks.Where(t => t.Meeting && !t.Done).OrderBy(t => t.Start); }
        }

        // Times before 04:00 are on the following calendar date in Clementia's planning day.
        private static bool ReadTime(string text, DateTime day, out DateTime time)
        {
            DateTime value;
            time = day;
            if (!DateTime.TryParseExact(text.Trim(), new[] { "H:mm", "h:mm tt", "h:mmtt" },
                CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out value)) return false;
            time = day.Add(value.TimeOfDay);
            if (value.Hour < 4) time = time.AddDays(1);
            return true;
        }

        public bool ConflictsWithFocus(DateTime start, DateTime end, DateTime now)
        {
            if (Focus == null || Focus.Paused || end <= now) return false;
            int remaining = Focus.Seconds - Focus.Elapsed(now);
            return remaining > 0 && start < now.AddSeconds(remaining);
        }

        public string SetMeeting(Todo item, string from, string to, DateTime now)
        {
            DateTime start, end;
            var day = DayOf(now);
            if (!ReadTime(from, day, out start) || !ReadTime(to, day, out end))
                return Lang.Get("Enter both times, for example 14:00 and 14:45.");
            if (end == day.AddHours(4)) end = end.AddDays(1);
            if (end <= start || end - start >= TimeSpan.FromDays(1))
                return Lang.Get("End must be after start, within the 4 AM to 4 AM day.");
            if (Meetings.Any(m => m.Id != item.Id && start < m.End && end > m.Start))
                return Lang.Get("This overlaps another meeting. Choose a different time.");
            if (ConflictsWithFocus(start, end, now))
                return Lang.Get("Pause or finish the overlapping focus session first.");
            bool moved = !item.Meeting || item.Start != start || item.End != end;
            item.Meeting = true;
            item.Start = item.At = start;
            item.Minutes = (int)(end - start).TotalMinutes;
            if (moved) item.Done = end <= now;
            return null;
        }

        public DateTime ResumeAt(DateTime now)
        {
            if (Focus == null || !Focus.Paused) return now;
            int left = Focus.Seconds - Focus.Elapsed(now);
            return left <= 0 ? now : Gap(now, left / 60.0, Meetings);
        }

        public static DateTime Gap(DateTime start, double minutes, IEnumerable<Todo> meetings)
        {
            foreach (var meeting in meetings)
                if (meeting.End > start && meeting.Start < start.AddMinutes(minutes)) start = meeting.End;
            return start;
        }

        // Sessions can straddle a meeting as a group, but each session needs a continuous gap.
        public static DateTime Layout(List<Todo> tasks, DateTime from, int pause, Interval focus, DateTime now)
        {
            var meetings = tasks.Where(t => t.Meeting && !t.Done).OrderBy(t => t.Start).ToList();
            foreach (var meeting in meetings) meeting.At = meeting.Start;
            var cursor = from;
            foreach (var task in tasks.Where(t => !t.Done && !t.Meeting && !t.Untimed))
            {
                if (task.Start > cursor) cursor = task.Start;
                for (int i = task.Finished; i < task.Sessions; i++)
                {
                    if (focus != null && focus.Id == task.Id && i == task.Finished)
                    {
                        task.At = focus.Started.ToLocalTime();
                        cursor = now.AddSeconds(Math.Max(0, focus.Seconds - focus.Elapsed(now)));
                    }
                    else
                    {
                        cursor = Gap(cursor, task.Minutes, meetings);
                        if (i == task.Finished) task.At = cursor;
                        cursor = cursor.AddMinutes(task.Minutes);
                    }
                    cursor = cursor.AddMinutes(pause);
                }
            }
            return cursor.AddMinutes(-pause);
        }

        public void Arrange(DateTime now)
        {
            if (Ready == default(DateTime)) Ready = now;
            var from = Ready;
            if (Rest != null) from = now.AddSeconds(Math.Max(0, Rest.Seconds - Rest.Elapsed(now)));
            Layout(Tasks, from, BreakMinutes, Focus, now);
        }

        public int Reminder(DateTime now)
        {
            var next = Next;
            if (next == null || Focus != null || Rest != null || Night(now) || now < Snoozed ||
                Meetings.Any(m => m.Start <= now && now < m.End) || Gap(now, next.Minutes, Meetings) > now) return 0;
            double minutes = Snoozed > next.At ? Gentle + (now - Snoozed).TotalMinutes : (now - next.At).TotalMinutes;
            return minutes >= Pout ? 2 : minutes >= Gentle ? 1 : 0;
        }
    }
}
