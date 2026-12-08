using System.Runtime.InteropServices;
using Vortice.DirectInput;

namespace WheelBridge;

internal static class Program
{
    private const string ProfilePath = "profile.json";

    [DllImport("kernel32.dll")]
    private static extern bool FreeConsole();

    [STAThread]
    private static int Main(string[] args)
    {
        string cmd = args.Length > 0 ? args[0].ToLowerInvariant() : "help";
        if (cmd == "gui") return Gui();
        using IDirectInput8 di = DInput.DirectInput8Create();

        switch (cmd)
        {
            case "list":
                return List(di);
            case "watch":
                return Watch(di, args.Length > 1 ? args[1] : null);
            case "calibrate":
                return Calibrate(di);
            case "calibrate-paddles":
                return CalibratePaddles(di);
            case "capture":
                return Capture.Run(Pad.OpenAll(di), "paddle-capture.txt");
            case "run":
                return RunBridge(di);
            default:
                Console.WriteLine("Usage:");
                Console.WriteLine("  WheelBridge gui               Window with live output and sensitivity sliders");
                Console.WriteLine("  WheelBridge list              List attached game controllers");
                Console.WriteLine("  WheelBridge watch [index]     Print live axes/buttons for a device");
                Console.WriteLine("  WheelBridge calibrate         Detect axes/buttons and write profile.json");
                Console.WriteLine("  WheelBridge calibrate-paddles Rebind throttle/brake to the wheel paddles (keeps the rest of profile.json)");
                Console.WriteLine("  WheelBridge capture           Timed capture of all axes/buttons to paddle-capture.txt");
                Console.WriteLine("  WheelBridge run               Translate wheel input to a virtual Xbox 360 controller");
                return 0;
        }
    }

    private static int Gui()
    {
        var profile = Profile.Load(ProfilePath);
        if (profile is null)
        {
            Console.WriteLine($"{ProfilePath} not found in {Environment.CurrentDirectory}. Run calibrate first.");
            return 1;
        }
        FreeConsole(); // hide the console window; the GUI reports status itself
        Application.EnableVisualStyles();
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.Run(new MainForm(ProfilePath, profile));
        return 0;
    }

    private static int List(IDirectInput8 di)
    {
        var devices = di.GetDevices(DeviceClass.GameControl, DeviceEnumerationFlags.AttachedOnly).ToList();
        if (devices.Count == 0)
        {
            Console.WriteLine("No game controllers found.");
            return 1;
        }
        for (int i = 0; i < devices.Count; i++)
        {
            var d = devices[i];
            Console.WriteLine($"[{i}] {d.InstanceName} | product: {d.ProductName} | type: {d.Type}/{d.Subtype} | guid: {d.InstanceGuid}");
        }
        return 0;
    }

    private static int Watch(IDirectInput8 di, string? indexArg)
    {
        var pads = Pad.OpenAll(di);
        if (!int.TryParse(indexArg ?? "0", out int idx) || idx < 0 || idx >= pads.Count)
        {
            Console.WriteLine("Invalid device index. Run 'list' first.");
            return 1;
        }
        var pad = pads[idx];
        Console.WriteLine($"Watching [{idx}] {pad.Name}. Ctrl+C to stop.");
        Console.CursorVisible = false;
        int top = Console.CursorTop;
        while (true)
        {
            pad.Update();
            string pressed = string.Join(",", pad.Buttons.Select((b, i) => (b, i)).Where(x => x.b).Select(x => x.i));
            Console.SetCursorPosition(0, top);
            Console.WriteLine($"X={pad.Axes[0],6} Y={pad.Axes[1],6} Z={pad.Axes[2],6} RX={pad.Axes[3],6} RY={pad.Axes[4],6} RZ={pad.Axes[5],6}   ");
            Console.WriteLine($"Slider0={pad.Axes[6],6} Slider1={pad.Axes[7],6} POV0={pad.Pov,6}   ");
            Console.WriteLine($"Buttons: {pressed,-60}");
            Thread.Sleep(16);
        }
    }

    private static int Calibrate(IDirectInput8 di)
    {
        var pads = Pad.OpenAll(di);
        if (pads.Count == 0) { Console.WriteLine("No game controllers found."); return 1; }
        var profile = Calibrator.Run(pads);
        if (profile.Steering is null) return 1;
        profile.Save(ProfilePath);
        Console.WriteLine($"\nSaved {Path.GetFullPath(ProfilePath)}");
        return 0;
    }

    private static int CalibratePaddles(IDirectInput8 di)
    {
        var profile = Profile.Load(ProfilePath);
        if (profile is null) { Console.WriteLine($"{ProfilePath} not found. Run calibrate first."); return 1; }
        var pads = Pad.OpenAll(di);
        File.Copy(ProfilePath, "profile.pedals.bak.json", overwrite: true);
        Calibrator.RunPaddles(pads, profile);
        profile.Save(ProfilePath);
        Console.WriteLine("Saved profile.json (previous version kept as profile.pedals.bak.json).");
        return 0;
    }

    private static int RunBridge(IDirectInput8 di)
    {
        var profile = Profile.Load(ProfilePath);
        if (profile is null)
        {
            Console.WriteLine($"{ProfilePath} not found. Run 'calibrate' first.");
            return 1;
        }
        var pads = Pad.OpenAll(di);
        return Runner.Run(pads, profile, ProfilePath);
    }
}
