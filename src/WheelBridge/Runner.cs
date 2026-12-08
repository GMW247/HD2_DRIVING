using System.Diagnostics;
using System.Runtime.InteropServices;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets.Xbox360;

namespace WheelBridge;

/// <summary>Latest output values, published by the loop for display.</summary>
public sealed class LiveState
{
    public volatile bool Running;
    public double Steer, Throttle, Brake;
}

public static class Runner
{
    [DllImport("winmm.dll")]
    private static extern uint timeBeginPeriod(uint ms);

    [DllImport("winmm.dll")]
    private static extern uint timeEndPeriod(uint ms);

    private static readonly Xbox360Button[] AllButtons = typeof(Xbox360Button)
        .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
        .Where(f => f.FieldType == typeof(Xbox360Button))
        .Select(f => (Xbox360Button)f.GetValue(null)!)
        .ToArray();

    private static double ReadPedal(Pad? pad, PedalBinding? b, ref double state, double dt, double pressSeconds, double releaseSeconds)
    {
        if (pad is null || b is null) return 0;
        if (b.Button is not int idx) return Mapper.Pedal(pad.Axes[b.Axis], b);

        // Digital paddle: hold to climb toward full, release to fall back, at separate rates.
        bool held = pad.Buttons[idx];
        double seconds = held ? pressSeconds : releaseSeconds;
        double target = held ? 1 : 0;
        if (seconds <= 0) { state = target; return state; }
        double step = dt / seconds;
        state = held ? Math.Min(1, state + step) : Math.Max(0, state - step);
        return state;
    }

    public static int Run(List<Pad> pads, Profile p, string? profilePath = null,
        CancellationToken token = default, LiveState? live = null, Action<string>? log = null, bool useConsole = true)
    {
        log ??= Console.WriteLine;
        if (p.Steering is null)
        {
            log("Profile has no steering binding. Run 'calibrate' first.");
            return 1;
        }

        Pad? Find(string name) => pads.FirstOrDefault(x => x.Name == name);
        var steerPad = Find(p.Steering.Device);
        var thrPad = p.Throttle is null ? null : Find(p.Throttle.Device);
        var brkPad = p.Brake is null ? null : Find(p.Brake.Device);
        var dpadPad = string.IsNullOrEmpty(p.DpadDevice) ? null : Find(p.DpadDevice);
        if (steerPad is null)
        {
            log($"Steering device '{p.Steering.Device}' not found.");
            return 1;
        }

        // Resolve button targets once, and report bad names instead of silently ignoring them.
        var buttons = new List<(Pad pad, int index, Xbox360Button target)>();
        foreach (var b in p.Buttons)
        {
            var pad = Find(b.Device);
            var target = AllButtons.FirstOrDefault(t => t.Name == b.Target);
            if (pad is null || target is null)
            {
                log($"Skipping button binding {b.Device}#{b.Button} -> {b.Target} (device or target not found).");
                continue;
            }
            buttons.Add((pad, b.Button, target));
        }

        using var client = new ViGEmClient();
        var pad360 = client.CreateXbox360Controller();
        pad360.AutoSubmitReport = false;
        pad360.Connect();

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
        if (useConsole) Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

        log("Virtual Xbox 360 controller connected.");
        if (useConsole) Console.WriteLine("Ctrl+C to stop. Steering keys (this window focused): [ = less sensitive   ] = more sensitive   S = save to profile.json");
        timeBeginPeriod(1);
        bool tty = useConsole && !Console.IsOutputRedirected;
        if (live is not null) live.Running = true;
        if (tty) Console.CursorVisible = false;
        int top = tty ? Console.CursorTop : 0;
        var clock = Stopwatch.StartNew();
        long lastPrint = 0;
        double lastTick = 0, thrState = 0, brkState = 0;
        long saved = -10000;

        try
        {
            while (!cts.IsCancellationRequested)
            {
                foreach (var pd in pads) pd.Update();

                double steer = Mapper.Steering(steerPad.Axes[p.Steering.Axis], p.Steering, p.SteeringDeadzone, p.SteeringCurve, p.SteeringRange);
                double now = clock.Elapsed.TotalSeconds;
                double dt = now - lastTick;
                lastTick = now;
                double thr = ReadPedal(thrPad, p.Throttle, ref thrState, dt, p.ButtonPedalRampSeconds, p.ButtonPedalReleaseSeconds);
                double brk = ReadPedal(brkPad, p.Brake, ref brkState, dt, p.ButtonPedalRampSeconds, p.ButtonPedalReleaseSeconds);

                pad360.SetAxisValue(Xbox360Axis.LeftThumbX, Mapper.ToStick(steer));
                if (p.PedalMode == PedalMode.Triggers)
                {
                    pad360.SetSliderValue(Xbox360Slider.RightTrigger, Mapper.ToTrigger(thr));
                    pad360.SetSliderValue(Xbox360Slider.LeftTrigger, Mapper.ToTrigger(brk));
                    pad360.SetAxisValue(Xbox360Axis.LeftThumbY, 0);
                }
                else
                {
                    pad360.SetAxisValue(Xbox360Axis.LeftThumbY, Mapper.ToStick(thr - brk));
                    pad360.SetSliderValue(Xbox360Slider.RightTrigger, 0);
                    pad360.SetSliderValue(Xbox360Slider.LeftTrigger, 0);
                }

                foreach (var t in AllButtons) pad360.SetButtonState(t, false);
                foreach (var (bp, idx, target) in buttons)
                    if (bp.Buttons[idx]) pad360.SetButtonState(target, true);

                if (dpadPad is not null)
                {
                    var (up, down, left, right) = Mapper.Dpad(dpadPad.Pov);
                    if (up) pad360.SetButtonState(Xbox360Button.Up, true);
                    if (down) pad360.SetButtonState(Xbox360Button.Down, true);
                    if (left) pad360.SetButtonState(Xbox360Button.Left, true);
                    if (right) pad360.SetButtonState(Xbox360Button.Right, true);
                }

                pad360.SubmitReport();
                if (live is not null) { live.Steer = steer; live.Throttle = thr; live.Brake = brk; }

                if (tty && !Console.IsInputRedirected)
                {
                    while (Console.KeyAvailable)
                    {
                        var key = Console.ReadKey(intercept: true).KeyChar;
                        if (key == ']') p.SteeringRange = Math.Max(0.05, Math.Round(p.SteeringRange - 0.05, 2));
                        else if (key == '[') p.SteeringRange = Math.Min(1.0, Math.Round(p.SteeringRange + 0.05, 2));
                        else if ((key == 's' || key == 'S') && profilePath is not null) { p.Save(profilePath); saved = clock.ElapsedMilliseconds; }
                    }
                }

                if (tty && clock.ElapsedMilliseconds - lastPrint > 50)
                {
                    lastPrint = clock.ElapsedMilliseconds;
                    Console.SetCursorPosition(0, top);
                    Console.WriteLine($"Steer {steer,6:F2}  Throttle {thr,4:F2}  Brake {brk,4:F2}  SteeringRange {p.SteeringRange:F2}{(clock.ElapsedMilliseconds - saved < 2000 ? "  (saved)" : "")}          ");
                }
                Thread.Sleep(2);
            }
        }
        finally
        {
            timeEndPeriod(1);
            if (tty) Console.CursorVisible = true;
            pad360.Disconnect();
            if (live is not null) { live.Running = false; live.Steer = live.Throttle = live.Brake = 0; }
            log(useConsole ? "\nStopped." : "Stopped.");
        }
        return 0;
    }
}
