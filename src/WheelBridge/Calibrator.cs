using Nefarius.ViGEm.Client.Targets.Xbox360;

namespace WheelBridge;

/// <summary>Interactive wizard that works out which axes are steering/pedals by watching what moves.</summary>
public static class Calibrator
{
    private const int MinMovement = 3000; // out of ~65535, ignores noise

    public static Profile Run(List<Pad> pads)
    {
        var profile = new Profile();

        Console.WriteLine("Calibration. Leave the wheel centered and the pedals released.");
        Prompt("Press Enter when ready.");
        var centered = Snapshot(pads);

        // Steering: left then right.
        Console.WriteLine("\nTurn the wheel fully LEFT and hold it.");
        Prompt("Press Enter while holding.");
        var left = Snapshot(pads);
        var steerKey = Biggest(centered, left, pads);
        if (steerKey is null) { Console.WriteLine("No steering movement detected."); return profile; }

        Console.WriteLine("\nTurn the wheel fully RIGHT and hold it.");
        Prompt("Press Enter while holding.");
        var right = Snapshot(pads);

        var (sd, sa) = steerKey.Value;
        profile.Steering = new SteeringBinding
        {
            Device = pads[sd].Name,
            Axis = sa,
            Center = centered[sd][sa],
            Left = left[sd][sa],
            Right = right[sd][sa],
        };
        Console.WriteLine($"Steering: {pads[sd].Name} axis {AxisNames.All[sa]} (center {profile.Steering.Center}, left {profile.Steering.Left}, right {profile.Steering.Right})");

        Console.WriteLine("\nRe-center the wheel.");
        Prompt("Press Enter.");
        var baseline = Snapshot(pads);

        profile.Throttle = CalibratePedal(pads, baseline, "THROTTLE", steerKey.Value);
        profile.Brake = CalibratePedal(pads, baseline, "BRAKE", steerKey.Value);

        Console.WriteLine("\nButtons. For each gamepad button, press the wheel button you want, then Enter. Just Enter to skip.");
        string[] targets = { "A", "B", "X", "Y", "LeftShoulder", "RightShoulder", "Start", "Back", "LeftThumb", "RightThumb" };
        foreach (var t in targets)
        {
            Console.Write($"Hold wheel button for {t} and press Enter (or Enter alone to skip): ");
            // Take the state before the user presses Enter is not possible with ReadLine; the user holds the button while pressing Enter.
            Console.ReadLine();
            var s = PressedButtons(pads);
            if (s.Count == 0) { Console.WriteLine("  skipped"); continue; }
            var (pi, bi) = s[0];
            profile.Buttons.Add(new ButtonBinding { Device = pads[pi].Name, Button = bi, Target = t });
            Console.WriteLine($"  {t} <- {pads[pi].Name} button {bi}");
        }

        profile.DpadDevice = pads[sd].Name;
        return profile;
    }

    /// <summary>Rebinds throttle and brake to the wheel paddles. Each paddle may be an analog axis or a button.</summary>
    public static void RunPaddles(List<Pad> pads, Profile profile)
    {
        Console.WriteLine("Paddle calibration. Leave the wheel centered and paddles/pedals released.");
        Prompt("Press Enter when ready.");
        var baseAxes = Snapshot(pads);
        var baseButtons = pads.Select(p => (bool[])p.Buttons.Clone()).ToArray();
        (int, int)? steer = profile.Steering is null ? null :
            Enumerable.Range(0, pads.Count).Where(i => pads[i].Name == profile.Steering.Device)
                .Select(i => ((int, int)?)(i, profile.Steering.Axis)).FirstOrDefault();

        profile.Throttle = CalibratePaddle(pads, baseAxes, baseButtons, "RIGHT paddle = THROTTLE (accelerate)", steer) ?? profile.Throttle;
        profile.Brake = CalibratePaddle(pads, baseAxes, baseButtons, "LEFT paddle = BRAKE", steer) ?? profile.Brake;
    }

    private static PedalBinding? CalibratePaddle(List<Pad> pads, int[][] baseAxes, bool[][] baseButtons, string label, (int dev, int axis)? steer)
    {
        Console.WriteLine($"\nSqueeze the {label} paddle fully and hold it. (Enter with nothing pressed keeps the current binding.)");
        Prompt("Press Enter while holding.");
        var pressed = Snapshot(pads);
        PedalBinding? result = null;
        // Buttons first: a newly pressed button is unambiguous, while axes can jump from the
        // pre-report default (32767) to their real resting value and look like movement.
        for (int d = 0; d < pads.Count && result is null; d++)
            for (int i = 0; i < pads[d].Buttons.Length; i++)
                if (pads[d].Buttons[i] && !baseButtons[d][i])
                {
                    result = new PedalBinding { Device = pads[d].Name, Button = i };
                    Console.WriteLine($"  button {i} on {result.Device} (digital, uses ramp)");
                    break;
                }
        if (result is null && Biggest(baseAxes, pressed, pads, steer) is { } k)
        {
            result = new PedalBinding { Device = pads[k.dev].Name, Axis = k.axis, Rest = baseAxes[k.dev][k.axis], Full = pressed[k.dev][k.axis] };
            Console.WriteLine($"  analog axis {AxisNames.All[k.axis]} on {result.Device} (rest {result.Rest}, full {result.Full})");
        }
        if (result is null) Console.WriteLine("  nothing detected, keeping current binding.");
        Console.WriteLine("Release it.");
        Prompt("Press Enter.");
        return result;
    }

    private static PedalBinding? CalibratePedal(List<Pad> pads, int[][] baseline, string label, (int dev, int axis) exclude)
    {
        Console.WriteLine($"\nPress the {label} pedal fully and hold. (Enter alone with the pedal released to skip.)");
        Prompt("Press Enter while holding.");
        var pressed = Snapshot(pads);
        var key = Biggest(baseline, pressed, pads, exclude);
        if (key is null) { Console.WriteLine($"{label}: no movement detected, skipped."); return null; }
        var (d, a) = key.Value;
        var b = new PedalBinding { Device = pads[d].Name, Axis = a, Rest = baseline[d][a], Full = pressed[d][a] };
        Console.WriteLine($"{label}: {pads[d].Name} axis {AxisNames.All[a]} (rest {b.Rest}, full {b.Full})");
        Console.WriteLine("Release the pedal.");
        Prompt("Press Enter.");
        return b;
    }

    private static void Prompt(string text)
    {
        Console.Write(text + " ");
        Console.ReadLine();
    }

    private static int[][] Snapshot(List<Pad> pads)
    {
        // A few updates so we read settled values.
        for (int i = 0; i < 3; i++)
        {
            foreach (var p in pads) p.Update();
            Thread.Sleep(10);
        }
        return pads.Select(p => (int[])p.Axes.Clone()).ToArray();
    }

    private static (int dev, int axis)? Biggest(int[][] a, int[][] b, List<Pad> pads, (int dev, int axis)? exclude = null)
    {
        int best = MinMovement;
        (int, int)? result = null;
        for (int d = 0; d < pads.Count; d++)
            for (int x = 0; x < 8; x++)
            {
                if (exclude is { } e && e.dev == d && e.axis == x) continue;
                int delta = Math.Abs(b[d][x] - a[d][x]);
                if (delta > best) { best = delta; result = (d, x); }
            }
        return result;
    }

    private static List<(int pad, int button)> PressedButtons(List<Pad> pads)
    {
        foreach (var p in pads) p.Update();
        var list = new List<(int, int)>();
        for (int d = 0; d < pads.Count; d++)
            for (int i = 0; i < pads[d].Buttons.Length; i++)
                if (pads[d].Buttons[i]) list.Add((d, i));
        return list;
    }
}
