using System.Text.Json;
using System.Text.Json.Serialization;

namespace WheelBridge;

/// <summary>Index into the 8 DirectInput axes: X,Y,Z,RX,RY,RZ,Slider0,Slider1.</summary>
public static class AxisNames
{
    public static readonly string[] All = { "X", "Y", "Z", "RX", "RY", "RZ", "Slider0", "Slider1" };
}

public sealed class SteeringBinding
{
    public string Device { get; set; } = "";
    public int Axis { get; set; }
    public int Center { get; set; }
    public int Left { get; set; }
    public int Right { get; set; }
}

public sealed class PedalBinding
{
    public string Device { get; set; } = "";
    public int Axis { get; set; }
    /// <summary>Raw value with the pedal released.</summary>
    public int Rest { get; set; }
    /// <summary>Raw value with the pedal fully pressed.</summary>
    public int Full { get; set; }
    /// <summary>If set, this pedal is a wheel button (digital) instead of an axis.</summary>
    public int? Button { get; set; }
}

public sealed class ButtonBinding
{
    public string Device { get; set; } = "";
    public int Button { get; set; }
    /// <summary>Name of a Xbox360Button member, e.g. A, B, X, Y, LeftShoulder, Start.</summary>
    public string Target { get; set; } = "";
}

public enum PedalMode
{
    /// <summary>Throttle to right trigger, brake to left trigger.</summary>
    Triggers,
    /// <summary>Throttle minus brake on left stick Y (up = forward).</summary>
    LeftStickY,
}

public sealed class Profile
{
    public SteeringBinding? Steering { get; set; }
    public PedalBinding? Throttle { get; set; }
    public PedalBinding? Brake { get; set; }
    public List<ButtonBinding> Buttons { get; set; } = new();

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PedalMode PedalMode { get; set; } = PedalMode.Triggers;

    /// <summary>
    /// Fraction of the wheel's turn (from center to full lock) that gives full stick deflection.
    /// 1.0 = the wheel's whole rotation; 0.3 = full stick at 30% of the turn (much more responsive).
    /// </summary>
    public double SteeringRange { get; set; } = 1.0;

    /// <summary>Fraction of steering travel around center that is ignored (0..1).</summary>
    public double SteeringDeadzone { get; set; } = 0.02;

    /// <summary>Steering response exponent. 1 = linear, above 1 = softer near center.</summary>
    public double SteeringCurve { get; set; } = 1.0;

    /// <summary>Seconds for a button-based pedal (paddle) to climb from 0 to full while held. 0 = instant.</summary>
    public double ButtonPedalRampSeconds { get; set; } = 1.0;

    /// <summary>Seconds for a button-based pedal (paddle) to fall from full to 0 after release. 0 = instant.</summary>
    public double ButtonPedalReleaseSeconds { get; set; } = 0.3;

    /// <summary>Device name whose POV hat drives the D-pad. Empty = disabled.</summary>
    public string DpadDevice { get; set; } = "";

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static Profile? Load(string path) =>
        File.Exists(path) ? JsonSerializer.Deserialize<Profile>(File.ReadAllText(path), Options) : null;

    public void Save(string path) => File.WriteAllText(path, JsonSerializer.Serialize(this, Options));
}
