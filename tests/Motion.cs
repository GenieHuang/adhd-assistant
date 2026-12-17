using System;
using Clementia;

class Motion
{
    static bool CheckModes()
    {
        var modes = new Modes();
        int changes = 0;
        modes.Changed += delegate { changes++; };
        modes.Update(Intensity.Auto, 0);
        if (modes.Current != Intensity.Calm) return false;
        modes.Update(Intensity.Auto, 100, nearby: true);
        modes.Update(Intensity.Auto, 150);
        if (modes.Current != Intensity.Normal || changes != 2) return false;

        modes.Update(Intensity.Auto, 200, playing: true);
        modes.Update(Intensity.Auto, 3000, playing: true);
        modes.Update(Intensity.Auto, 5999, nearby: true);
        if (modes.Current != Intensity.Playful) return false;
        modes.Update(Intensity.Auto, 6000);
        if (modes.Current != Intensity.Normal) return false;
        modes.Update(Intensity.Auto, 9000);
        if (modes.Current != Intensity.Calm || changes != 5) return false;

        modes.Update(Intensity.Auto, 10000, playing: true);
        modes.Update(Intensity.Auto, 10010, nearby: true, quiet: true);
        if (modes.Current != Intensity.Calm) return false;
        modes.Update(Intensity.Auto, 10100);
        if (modes.Current != Intensity.Calm) return false;
        foreach (var fixedMode in new[] { Intensity.Calm, Intensity.Normal, Intensity.Playful })
        {
            modes.Update(fixedMode, 10200, playing: true);
            if (modes.Current != fixedMode) return false;
            modes.Update(fixedMode, 10300, quiet: true);
            if (modes.Current != fixedMode) return false;
        }
        modes.Update(Intensity.Auto, 10400);
        return modes.Current == Intensity.Calm;
    }

    static bool Check(double dt)
    {
        var body = new Physics();
        for (int i = 0; i < 100; i++) body.Step(dt, 0);
        if (body.Active) return false;

        body.Launch(0.26, true);
        double peak = 0, turn = 0, rebound = 0;
        bool landed = false;
        for (double t = 0; t < 2; t += dt)
        {
            body.Step(dt, 0);
            if (body.Height < 0) return false;
            peak = Math.Max(peak, body.Height);
            turn = Math.Max(turn, body.Turn);
            if (body.Squash > 0) landed = true;
            if (landed) rebound = Math.Max(rebound, body.Height);
        }
        if (body.Active || Math.Abs(peak - 0.26) > 0.01 || turn < 335 ||
            body.Turn != 0 || rebound <= 0 || rebound >= peak * 0.25) return false;

        body.Swing(1);
        for (double t = 0; t < 0.25; t += dt) body.Step(dt, 12);
        if (body.Roll < 5) return false;
        body.Launch(0.085, false);
        for (double t = 0; t < 3; t += dt) body.Step(dt, 0);
        return !body.Active && body.Roll == 0 && body.Height == 0 && body.Turn == 0;
    }

    static int Main()
    {
        if (!CheckModes())
        {
            Console.Error.WriteLine("Unexpected motion mode.");
            return 1;
        }
        Console.WriteLine("Automatic and manual motion modes passed.");
        foreach (double dt in new[] { 1.0 / 120, 1.0 / 60, 1.0 / 30, 0.09 })
        {
            if (Check(dt)) continue;
            Console.Error.WriteLine("Unexpected movement at step " + dt);
            return 1;
        }
        Console.WriteLine("Motion regression passed.");
        return 0;
    }
}
