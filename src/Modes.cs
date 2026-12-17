using System;

namespace Clementia
{
    public enum Intensity { Auto, Calm, Normal, Playful }

    // Only the user's selection is saved. Temporary changes stay in memory.
    internal sealed class Modes
    {
        private long playfulUntil, normalUntil;
        public Intensity Current { get; private set; }
        public event Action Changed;

        public void Update(Intensity choice, long now, bool nearby = false, bool playing = false, bool quiet = false)
        {
            if (choice != Intensity.Auto || quiet)
                playfulUntil = normalUntil = 0;
            else if (playing)
            {
                playfulUntil = now + 3000;
                normalUntil = now + 6000;
            }
            else if (nearby)
                normalUntil = Math.Max(normalUntil, now + 3000);

            var next = choice;
            if (choice == Intensity.Auto)
                next = now < playfulUntil ? Intensity.Playful : now < normalUntil ? Intensity.Normal : Intensity.Calm;
            if (Current == next) return;
            Current = next;
            if (Changed != null) Changed();
        }
    }
}
