using System.Runtime.InteropServices;
using Vortice.DirectInput;

namespace WheelBridge;

/// <summary>One physical DirectInput device with its latest state.</summary>
public sealed class Pad : IDisposable
{
    [DllImport("kernel32.dll")]
    private static extern IntPtr GetConsoleWindow();

    private readonly IDirectInputDevice8 _dev;
    public string Name { get; }
    public int[] Axes { get; } = new int[8];
    public bool[] Buttons { get; } = new bool[128];
    public int Pov { get; private set; } = -1;

    private Pad(string name, IDirectInputDevice8 dev)
    {
        Name = name;
        _dev = dev;
    }

    public static List<Pad> OpenAll(IDirectInput8 di, IntPtr window = default)
    {
        if (window == IntPtr.Zero) window = GetConsoleWindow();
        var pads = new List<Pad>();
        foreach (var inst in di.GetDevices(DeviceClass.GameControl, DeviceEnumerationFlags.AttachedOnly))
        {
            // Skip the virtual pad we create ourselves, otherwise we would read our own output.
            if (inst.ProductName.Contains("XBOX 360", StringComparison.OrdinalIgnoreCase) ||
                inst.ProductName.Contains("Xbox Controller", StringComparison.OrdinalIgnoreCase))
                continue;

            var dev = di.CreateDevice(inst.InstanceGuid);
            dev.SetDataFormat<RawJoystickState>();
            dev.SetCooperativeLevel(window, CooperativeLevel.NonExclusive | CooperativeLevel.Background);
            dev.Acquire();
            pads.Add(new Pad(inst.ProductName, dev));
        }
        return pads;
    }

    public void Update()
    {
        try
        {
            _dev.Poll();
        }
        catch
        {
            // Lost acquisition (e.g. device briefly reset). Try to reacquire next tick.
            try { _dev.Acquire(); } catch { }
            return;
        }
        var s = _dev.GetCurrentJoystickState();
        Axes[0] = s.X; Axes[1] = s.Y; Axes[2] = s.Z;
        Axes[3] = s.RotationX; Axes[4] = s.RotationY; Axes[5] = s.RotationZ;
        Axes[6] = s.Sliders[0]; Axes[7] = s.Sliders[1];
        for (int i = 0; i < Buttons.Length && i < s.Buttons.Length; i++) Buttons[i] = s.Buttons[i];
        Pov = s.PointOfViewControllers[0];
    }

    public void Dispose() => _dev.Dispose();
}
