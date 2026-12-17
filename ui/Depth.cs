using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Clementia
{
    public partial class Widget
    {
        private Physics physics = new Physics();
        private double lastX, leanX, leanY, floatHeight, phase, sway, breath;
        private long lastFrame;
        private static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(16);
        private static readonly TimeSpan Slow = TimeSpan.FromMilliseconds(90);

        private double Strength
        {
            get { return state.Modes.Current == Intensity.Calm ? 0.28 : state.Modes.Current == Intensity.Playful ? 1.35 : 1; }
        }

        // Curve the textured surface in depth. Compensate for the camera's perspective
        // so the front view aligns exactly with the unprojected portrait.
        private static MeshGeometry3D Surface()
        {
            const int n = 16;
            var mesh = new MeshGeometry3D();
            for (int row = 0; row <= n; row++)
            for (int col = 0; col <= n; col++)
            {
                double u = (double)col / n, v = (double)row / n;
                double x = 2 * u - 1, y = 1 - 2 * v;
                double z = 0.22 * (1 - x*x) * (1 - y*y);
                double scale = 1 - z / 7;
                mesh.Positions.Add(new Point3D(x * scale, y * scale, z));
                mesh.TextureCoordinates.Add(new Point(u, v));
                if (col == n || row == n) continue;
                int a = row * (n + 1) + col, b = a + n + 1;
                foreach (int i in new[] { a, b, a + 1, a + 1, b, b + 1 }) mesh.TriangleIndices.Add(i);
            }
            mesh.Freeze();
            return mesh;
        }

        private void Texture()
        {
            var art = new DrawingGroup();
            var rect = new Rect(0, 0, faces.Source.Width, faces.Source.Height);
            using (var dc = art.Open())
            {
                dc.DrawImage(faces.Source, rect);
                if (Face.Source != null) dc.DrawImage(Face.Source, rect);
            }
            var brush = new ImageBrush(new DrawingImage(art)) { Stretch = Stretch.Uniform };
            var front = new DiffuseMaterial(brush);
            var back = new DiffuseMaterial(brush) { Color = Color.FromRgb(195, 206, 222) };
            front.Freeze();
            back.Freeze();
            Figure.Material = front;
            Figure.BackMaterial = back;
        }

        private void StartGesture()
        {
            workingUntil = 0;
            lastFrame = time.ElapsedMilliseconds;
            state.Modes.Update(state.Motion, lastFrame, playing: true);
            clock.Interval = Fast;
        }

        private void BeginSwing()
        {
            if (!state.Animate) return;
            StartGesture();
            lastX = Left;
            physics.Swing(Strength);
        }

        private void Hop(double peak, bool spin)
        {
            if (!state.Animate) return;
            StartGesture();
            if (Gentle && (mood == "cheer" || mood == "happy")) peak *= 0.4;
            physics.Launch(peak * Strength, spin && mascot == null);
        }

        private void Frame(long now, Point cursor)
        {
            double dt = Math.Max(0, Math.Min(0.1, (now - lastFrame) / 1000.0));
            lastFrame = now;
            double size = state.Size;
            var direction = new Vector(cursor.X / size - 0.5, cursor.Y / size - 0.5);
            double near = dragging || asleep ? 0 : Math.Max(0, 1 - direction.Length / 1.55);
            bool working = state.Animate && (mood == "work" || mood == "focus");
            state.Modes.Update(state.Motion, now, nearby: near > 0 || Peek.IsOpen, playing: dragging,
                quiet: !state.Animate || asleep || working);
            bool playful = state.Modes.Current == Intensity.Playful;
            bool calm = state.Modes.Current == Intensity.Calm;
            double strength = state.Animate ? Strength : 0;
            double speed = (Left - lastX) / (size * Math.Max(0.01, dt));
            lastX = Left;
            physics.Step(dt, dragging ? Math.Max(-17, Math.Min(17, speed * 2.6)) * strength : 0);

            // Ease toward the pointer within a short radius, even before it reaches the icon.
            // Keep the current pose steady through a run of typing.
            double ease = working ? 0 : 1 - Math.Exp(-dt * 12);
            double targetX = direction.X * near * 29 * strength;
            double targetY = (direction.Y * near * 19 - (Peek.IsOpen ? 5 : 0)) * strength;
            leanX += (targetX - leanX) * ease;
            leanY += (targetY - leanY) * ease;
            if (Math.Abs(leanX) < 0.08 && targetX == 0) leanX = 0;
            if (Math.Abs(leanY) < 0.08 && targetY == 0) leanY = 0;

            if (!working && !asleep && !calm) phase += dt * Math.PI / (playful ? 1.15 : 2.1);
            double wave = (1 - Math.Cos(phase)) / 2;
            double idle = calm ? 0 : 0.01 + (playful ? 0.054 : 0.034) * wave;
            double targetHeight = (asleep ? 0 : dragging ? 0.07 : Peek.IsOpen ? 0.045 : idle) * strength;
            double targetSway = playful && state.Animate && !asleep && !dragging ? 4 * Math.Sin(phase) : 0;
            // Keep the painted companions rigid through breathing and landing.
            double targetBreath = mascot == null ? (asleep ? 0.035 : calm ? 0 : 0.012 * wave) * strength : 0;
            floatHeight += (targetHeight - floatHeight) * ease;
            sway += (targetSway - sway) * ease;
            breath += (targetBreath - breath) * ease;
            double height = physics.Height + floatHeight;
            double squash = mascot == null ? physics.Squash + breath : 0;
            Breath.ScaleX = mascot == null ? 1 + 0.55 * physics.Squash : 1;
            Breath.ScaleY = 1 - squash;
            double roll = 19 * Math.Tanh(physics.Roll / 19);
            Tilt.Angle = roll + leanX * 0.24 + sway;
            Jump.X = -Math.Sin(roll * Math.PI / 180) * size * 0.38;
            Jump.Y = (squash * 0.48 - height) * size;
            BadgeLift.Y = -physics.Height * size;
            Shade.ScaleX = Shade.ScaleY = Math.Max(0.38, 1 - height * 1.6);
            Ground.Opacity = Math.Max(0.16, 0.8 - height * 1.8);
            Yaw.Angle = mascot == null ? physics.Turn + leanX + roll * 0.5 : 0;
            Pitch.Angle = mascot == null ? leanY - physics.Height * 22 : 0;
            bool projected = mascot == null && (Yaw.Angle != 0 || Pitch.Angle != 0);
            Stage.Visibility = projected ? Visibility.Visible : Visibility.Hidden;
            Portrait.Visibility = projected ? Visibility.Hidden : Visibility.Visible;
            bool gesturing = mascot != null && Gesture(now, dt);
            bool moving = dragging || physics.Active || (!working && (Math.Abs(targetX - leanX) + Math.Abs(targetY - leanY) > 0.1
                          || Math.Abs(targetHeight - floatHeight) > 0.002 || Math.Abs(targetSway - sway) > 0.15));
            clock.Interval = moving || gesturing ? Fast : Slow;
        }
    }
}
