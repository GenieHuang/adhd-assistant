using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Clementia
{
    public partial class Widget
    {
        private readonly DispatcherTimer clock = new DispatcherTimer { Interval = Slow };
        private readonly Stopwatch time = Stopwatch.StartNew();
        private readonly Random random = new Random();
        private readonly Faces faces = new Faces();
        private Sprites mascot;
        private long waveAt, waveEnd, gameUntil, changedAt;
        private string idlePose;
        private double wobble;
        private long blinkAt = 3200, blinkUntil, workingUntil, happyUntil;
        private bool dragging, asleep, allDone;
        private Intensity? selection;
        private string mood;
        private uint lastInput;
        private System.Drawing.Point pointer;

        private bool Gentle { get { return state.Companion == "Clementia"; } }

        [StructLayout(LayoutKind.Sequential)]
        private struct InputTime { public uint Size, Tick; }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref InputTime input);

        private void Motion()
        {
            bool preview = selection.HasValue && selection != state.Motion && state.Motion != Intensity.Auto;
            selection = state.Motion;
            var icon = (ImageSource)Application.Current.Resources["DesktopIcon"];
            var theme = Palette.Find(state.Companion);
            if (theme != null && mascot != theme.Frames)
            {
                mascot = theme.Frames;
                Avatar.Effect = null;
                Face.Source = null;
                Face.Visibility = Visibility.Hidden;
                Stage.Visibility = Visibility.Hidden;
                waveAt = time.ElapsedMilliseconds + 13000;
                waveEnd = 0;
                mood = null;
            }
            if (theme == null && (mascot != null || faces.Source != icon))
            {
                mascot = null;
                Avatar.ClearValue(EffectProperty);
                Face.Visibility = Visibility.Visible;
                Avatar.SetResourceReference(System.Windows.Controls.Image.SourceProperty,"DesktopIcon");
                faces.Load(state.Icon, icon);
                mood = null;
            }
            if (mascot != null) Portrait.Visibility = Visibility.Visible;
            Ground.Visibility = state.Animate ? Visibility.Visible : Visibility.Hidden;
            if (state.Animate != clock.IsEnabled)
            {
                clock.IsEnabled = state.Animate;
                physics = new Physics();
                leanX = leanY = floatHeight = sway = breath = 0;
                workingUntil = happyUntil = blinkUntil = 0;
                asleep = false;
                lastInput = 0;
                Frame(time.ElapsedMilliseconds, new Point(-state.Size, -state.Size));
            }
            if (preview) Hop(0.17, false);
            React();
        }

        private void Tick(object sender, EventArgs e)
        {
            // Windows provides a timestamp only. Stationary-pointer activity approximates typing.
            var position = System.Windows.Forms.Cursor.Position;
            var input = new InputTime { Size = 8 };
            if (GetLastInputInfo(ref input))
            {
                asleep = unchecked((uint)Environment.TickCount - input.Tick) >= 60000;
                if (position != pointer) workingUntil = 0;
                else if (input.Tick != lastInput && lastInput != 0 && !asleep
                    && !physics.Active && !dragging && !single.IsEnabled)
                    workingUntil = time.ElapsedMilliseconds + 1800;
                pointer = position;
                lastInput = input.Tick;
            }
            React();
            if (IsLoaded) Frame(time.ElapsedMilliseconds, Spot.PointFromScreen(new Point(position.X, position.Y)));
        }

        private void Celebrate(bool finished)
        {
            Praise(finished ? Lang.Get("Wonderful! All done for today!") : Lang.Get("You did it! Nice work."));
            if (!state.Animate) return;
            allDone = finished;
            happyUntil = time.ElapsedMilliseconds + (finished ? 2300 : 1400);
            React();
            Hop(finished ? 0.26 : 0.17, finished && state.Motion != Intensity.Calm);
        }

        private void React()
        {
            long now = time.ElapsedMilliseconds;
            string next = "idle";
            if (state.Animate)
            {
                if (dragging) next = "drag";
                else if (now < happyUntil) next = allDone ? "cheer" : "happy";
                else if (mascot != null && state.Rest != null && now < gameUntil) next = "play";
                else if (bedtime && state.Focus == null) next = "sleep";
                else if (reminder == 2) next = "pout";
                else if (reminder == 1 || overtime) next = mascot == null ? "hover" : "think";
                else if (asleep) next = "sleep";
                else if (Peek.IsOpen) next = "hover";
                else if (mascot != null && state.Rest != null) next = "play";
                else if (mascot != null && state.Focus != null && !state.Focus.Paused) next = "focus";
                else if (now < workingUntil) next = "work";
                else if (mascot != null && now >= waveAt && state.Motion != Intensity.Calm)
                {
                    next = idlePose = random.Next(3) == 0 ? "think" : "wave";
                    waveEnd = now + 1800;
                    waveAt = now + (state.Modes.Current == Intensity.Playful ?
                        random.Next(16000,28000) : random.Next(42000,76000));
                }
                else if (mascot != null && now < waveEnd && state.Motion != Intensity.Calm) next = idlePose;
                else if (now < blinkUntil) next = "blink";
                else if (now >= blinkAt)
                {
                    next = "blink";
                    blinkUntil = now + 130;
                    blinkAt = now + random.Next(3300, 6200);
                }
            }
            if (mood == next) return;
            mood = next;
            changedAt = now;
            if (mascot != null) Avatar.Source = mascot.Get(mood);
            else
            {
                Face.Source = faces.Get(mood == "drag" ? "hover" : mood);
                if (mood == "pout" && Face.Source == null) Face.Source = faces.Get("work");
                Texture();
            }
            Huff.Visibility = mood == "pout" && !Gentle ? Visibility.Visible : Visibility.Hidden;
            Spark.Visibility = mood == "hover" ? Visibility.Visible : Visibility.Hidden;
            Heart.Visibility = mood == "happy" || mood == "cheer" ? Visibility.Visible : Visibility.Hidden;
            Stars.Visibility = mood == "cheer" ? Visibility.Visible : Visibility.Hidden;
            Notes.Visibility = mood == "work" ? Visibility.Visible : Visibility.Hidden;
            Doze.Visibility = mood == "sleep" ? Visibility.Visible : Visibility.Hidden;
            Accent.Visibility = mood == "idle" || mood == "blink" || mood == "drag" || mood == "wave" ||
                mood == "think" || mood == "play" || mood == "focus" ? Visibility.Hidden : Visibility.Visible;
        }

        private bool Gesture(long now, double dt)
        {
            double seconds = (now - changedAt) / 1000.0;
            double target = 0;
            bool waving = mood == "wave" || mood == "hover" || mood == "cheer" || mood == "happy";
            if (waving && seconds < 1.6)
            {
                // Clementia greets with a single, slower sway.
                double rate = Gentle ? 1.25 : 3.2;
                target = Math.Sin(seconds * Math.PI * rate) * (1.6 - seconds) * 5;
            }
            else if (mood == "think") target = -7;
            else if (mood == "pout") target = 5;
            else if (mood == "play" && seconds < 2.8) target = 3 * Math.Sin(seconds * 10);
            else if (mood == "drag") target = -5;
            if (Gentle && mood != "play") target *= 0.45;
            if (state.Motion == Intensity.Calm) target *= 0.4;
            wobble += (target - wobble) * (state.Animate ? 1 - Math.Exp(-dt * 14) : 1);
            Tilt.Angle += wobble;
            return (waving && seconds < 1.6) || Math.Abs(target-wobble)>0.1;
        }
    }
}
