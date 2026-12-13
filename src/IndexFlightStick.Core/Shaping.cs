namespace IndexFlightStick;

public static class Shaping
{
    public static double AngleToBipolar(double angleDeg, double rangeDeg)
    {
        if (rangeDeg < 1)
            rangeDeg = 1;
        return Clamp(angleDeg / rangeDeg, -1, 1);
    }

    public static double AngleToUnipolar(double angleDeg, double minDeg, double maxDeg)
    {
        double span = maxDeg - minDeg;
        if (Math.Abs(span) < 0.1)
            return 0.5;
        return Clamp((angleDeg - minDeg) / span, 0, 1);
    }

    /// <summary>
    /// Bipolar stick shaping. Curve 0 is linear. Curve 1 is a soft center (cubic) and still reaches ±1.
    /// </summary>
    public static double ShapeBipolar(double value, double deadzone, double curve, bool invert)
    {
        if (invert)
            value = -value;
        value = Clamp(value, -1, 1);
        deadzone = Clamp(deadzone, 0, 0.9);
        curve = Clamp(curve, 0, 1);
        double mag = Math.Abs(value);
        if (mag < deadzone)
            return 0;
        double t = (mag - deadzone) / (1 - deadzone);
        double shaped = t * (1 - curve) + curve * t * t * t;
        return Math.CopySign(shaped, value);
    }

    public static double ShapeUnipolar(double value, double deadzone, double curve, bool invert)
    {
        value = Clamp(value, 0, 1);
        if (invert)
            value = 1 - value;
        deadzone = Clamp(deadzone, 0, 0.9);
        curve = Clamp(curve, 0, 1);
        if (value < deadzone)
            return 0;
        double t = (value - deadzone) / (1 - deadzone);
        return Clamp(t * (1 - curve) + curve * t * t * t, 0, 1);
    }

    public static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;
}

public static class HatMath
{
    public const double Threshold = 0.5;

    /// <summary>
    /// Continuous hat in hundredths of a degree, clockwise from north. -1 is centered.
    /// X is right, Y is up.
    /// </summary>
    public static int FromVector(double x, double y, bool active)
    {
        if (!active || x * x + y * y < Threshold * Threshold)
            return -1;
        double deg = Math.Atan2(x, y) * (180.0 / Math.PI);
        if (deg < 0)
            deg += 360;
        int sector = (int)Math.Round(deg / 45.0) % 8;
        if (sector < 0)
            sector += 8;
        return sector * 4500;
    }

    public static string Label(int hundredths)
    {
        if (hundredths < 0)
            return "centered";
        return (hundredths / 4500) switch
        {
            0 => "N",
            1 => "NE",
            2 => "E",
            3 => "SE",
            4 => "S",
            5 => "SW",
            6 => "W",
            7 => "NW",
            _ => "centered",
        };
    }
}
