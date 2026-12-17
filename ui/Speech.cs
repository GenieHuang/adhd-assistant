using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Clementia
{
    public partial class Widget
    {
        private readonly DispatcherTimer quiet = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) };
        private Interval announced;
        private string ready, meetingId;
        private bool sleeping;
        private long nextNap;

        private static CustomPopupPlacement[] SpeechPlacement(Size card, Size icon, Point offset)
        {
            double y = (icon.Height - card.Height) / 2;
            return new[] {
                new CustomPopupPlacement(new Point(-card.Width, y), PopupPrimaryAxis.Vertical),
                new CustomPopupPlacement(new Point(icon.Width, y), PopupPrimaryAxis.Vertical)
            };
        }

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr window, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr window, int index, int value);

        private void PositionTail(object sender, EventArgs e)
        {
            var source = PresentationSource.FromVisual(Balloon) as HwndSource;
            if (source == null || !IsLoaded) return;
            // Keep mouse clicks and focus on the application underneath the transparent popup.
            const int extendedStyle = -20, transparent = 0x20, noActivate = 0x08000000;
            SetWindowLong(source.Handle, extendedStyle, GetWindowLong(source.Handle, extendedStyle) | transparent | noActivate);
            bool left = Balloon.PointToScreen(new Point()).X < Spot.PointToScreen(new Point()).X;
            TailRight.Visibility = left ? Visibility.Visible : Visibility.Hidden;
            TailLeft.Visibility = left ? Visibility.Hidden : Visibility.Visible;
        }

        private void Say(string message)
        {
            if (!IsLoaded || !state.Bubbles || dragging) return;
            quiet.Stop();
            Words.Text = message;
            Speech.IsOpen = true;
            quiet.Start();
        }

        private void Hush()
        {
            quiet.Stop();
            Speech.IsOpen = false;
        }

        private void Announce(DateTime now)
        {
            int previous = reminder;
            bool night = bedtime;
            bedtime = state.Night(now);
            reminder = state.Reminder(now);
            var run = state.Rest ?? state.Focus;
            overtime = run != null && !run.Paused && run.Elapsed(now) >= run.Seconds;
            var task = state.Next;
            var current = state.Meetings.FirstOrDefault(m => m.Start <= now && now < m.End);
            bool meeting = current != null;
            string due = run == null && task != null && task.At <= now && !meeting && !bedtime ? task.Id : null;
            bool nap = asleep && !sleeping && time.ElapsedMilliseconds >= nextNap;

            // Announce transitions once. Pausing or hovering during overtime must not repeat the cue.
            if (bedtime && !night) Say(Lang.Get("Time to wind down. Good night!"));
            else if (overtime && run != announced)
            {
                announced = run;
                if (state.Rest != null) Say(Lang.Get("Break’s up! Need a little longer?"));
                else if (task != null && task.Finished + 1 == task.Sessions) Say(Lang.Get("Time’s up! Did you finish?"));
                else Say(Lang.Get("Session done! Keep going?"));
            }
            else if (meeting && current.Id != meetingId && !bedtime) Say(Lang.Get("It’s meeting time!"));
            else if (reminder == 2 && previous != 2) Say(Lang.Get("Hmph! Shall we start?"));
            else if (reminder == 1 && previous != 1) Say(Lang.Get("Ready to focus together?"));
            else if (!Speech.IsOpen && due != null && due != ready) Say(Lang.Get("Your next task is ready!"));
            else if (!Speech.IsOpen && nap && run == null && !meeting && !bedtime && reminder == 0)
            {
                Say(Lang.Get("Zzz… just resting my eyes."));
                nextNap = time.ElapsedMilliseconds + 30 * 60 * 1000;
            }

            ready = due;
            meetingId = meeting ? current.Id : null;
            sleeping = asleep;
        }
    }
}
