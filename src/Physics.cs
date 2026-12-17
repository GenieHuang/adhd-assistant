using System;

namespace Clementia
{
    // Distance is in icon heights and time in seconds, independent of display scaling.
    internal sealed class Physics
    {
        private const double Gravity = 5.6;
        private double vertical, angular, turnTime, duration;
        public double Height { get; private set; }
        public double Roll { get; private set; }
        public double Turn { get; private set; }
        public double Squash { get; private set; }
        public bool Active { get { return Height > 0 || vertical != 0 || duration > 0 || angular != 0 || Roll != 0 || Squash > 0; } }

        public void Launch(double peak, bool spin)
        {
            vertical = Math.Sqrt(2 * Gravity * Math.Max(0, peak - Height));
            Squash = 0;
            if (!spin) return;
            turnTime = 0;
            duration = Math.Max(0.48, 2 * Math.Sqrt(2 * peak / Gravity));
        }

        public void Swing(double strength)
        {
            Height = vertical = duration = Turn = Squash = 0;
            angular = 55 * strength;
        }

        public void Step(double dt, double pull)
        {
            if (duration > 0)
            {
                turnTime += dt;
                double t = Math.Min(1, turnTime / duration);
                Turn = 360 * t * t * (3 - 2 * t);
                if (t >= 1) Turn = duration = 0;
            }

            // Short steps keep the pendulum and landing stable during slow window drags.
            while (dt > 0)
            {
                double step = Math.Min(dt, 1.0 / 120);
                dt -= step;
                angular += ((pull - Roll) * 138 - angular * 8.5) * step;
                Roll += angular * step;
                Squash *= Math.Exp(-step * 20);
                if (Height == 0 && vertical == 0) continue;
                Height += vertical * step - 0.5 * Gravity * step * step;
                vertical -= Gravity * step;
                if (Height <= 0)
                {
                    Height = 0;
                    Squash = Math.Min(0.095, -vertical * 0.052);
                    vertical = vertical < -0.32 ? -vertical * 0.32 : 0;
                }
            }
            if (pull == 0 && Math.Abs(Roll) < 0.045 && Math.Abs(angular) < 0.4) Roll = angular = 0;
            if (Squash < 0.001) Squash = 0;
        }
    }
}
