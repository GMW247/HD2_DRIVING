namespace WheelBridge;

/// <summary>Pure conversion functions from raw device values to gamepad values. No I/O.</summary>
public static class Mapper
{
    /// <summary>Returns -1 (full left) .. 1 (full right).</summary>
    public static double Steering(int raw, SteeringBinding b, double deadzone, double curve, double range = 1.0)
    {
        double offset = raw - b.Center;
        double leftSpan = b.Left - b.Center;
        double rightSpan = b.Right - b.Center;

        double v;
        if (offset == 0) v = 0;
        else if (leftSpan != 0 && Math.Sign(offset) == Math.Sign(leftSpan)) v = -Math.Min(1, offset / leftSpan);
        else if (rightSpan != 0 && Math.Sign(offset) == Math.Sign(rightSpan)) v = Math.Min(1, offset / rightSpan);
        else v = 0;

        if (range > 0 && range < 1) v = Math.Clamp(v / range, -1, 1);

        double mag = Math.Abs(v);
        if (mag <= deadzone) return 0;
        mag = (mag - deadzone) / (1 - deadzone);
        if (curve != 1.0) mag = Math.Pow(mag, curve);
        return Math.Sign(v) * Math.Clamp(mag, 0, 1);
    }

    /// <summary>Returns 0 (released) .. 1 (fully pressed).</summary>
    public static double Pedal(int raw, PedalBinding b)
    {
        double span = b.Full - b.Rest;
        if (span == 0) return 0;
        return Math.Clamp((raw - b.Rest) / span, 0, 1);
    }

    /// <summary>Converts a DirectInput POV value (hundredths of degrees, 0 = up) to D-pad directions.</summary>
    public static (bool up, bool down, bool left, bool right) Dpad(int pov)
    {
        if (pov < 0 || pov > 36000) return (false, false, false, false);
        int deg = pov / 100;
        bool up = deg >= 315 || deg <= 45;
        bool right = deg >= 45 && deg <= 135;
        bool down = deg >= 135 && deg <= 225;
        bool left = deg >= 225 && deg <= 315;
        return (up, down, left, right);
    }

    public static short ToStick(double v) => (short)Math.Round(Math.Clamp(v, -1, 1) * 32767);
    public static byte ToTrigger(double v) => (byte)Math.Round(Math.Clamp(v, 0, 1) * 255);
}
