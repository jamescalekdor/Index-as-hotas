namespace IndexFlightStick;

/// <summary>
/// Index controller orientation as a flight stick.
/// OpenVR is right-handed, +Y up, and the controller points along -Z.
/// Pitch up means the tip rises. Yaw right means the tip swings right.
/// Roll right means the top of the controller tilts right.
/// </summary>
public readonly record struct StickAngles(double PitchUpDeg, double YawRightDeg, double RollRightDeg);

public static class StickMath
{
    public readonly struct Quat
    {
        public double X { get; }
        public double Y { get; }
        public double Z { get; }
        public double W { get; }

        public Quat(double x, double y, double z, double w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }

        public static Quat Identity => new(0, 0, 0, 1);

        public Quat Normalized()
        {
            double n = Math.Sqrt(X * X + Y * Y + Z * Z + W * W);
            if (n < 1e-12)
                return Identity;
            return new Quat(X / n, Y / n, Z / n, W / n);
        }

        public static Quat Inverse(Quat q)
        {
            var n = q.Normalized();
            return new Quat(-n.X, -n.Y, -n.Z, n.W);
        }

        public static Quat Multiply(Quat a, Quat b) => new(
            a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
            a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
            a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
            a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

        public static Quat FromAxisAngle(double ax, double ay, double az, double radians)
        {
            double len = Math.Sqrt(ax * ax + ay * ay + az * az);
            if (len < 1e-12)
                return Identity;
            double s = Math.Sin(radians / 2);
            return new Quat(ax / len * s, ay / len * s, az / len * s, Math.Cos(radians / 2));
        }

        /// <summary>
        /// Rotation part of an OpenVR 3x4 row-major matrix. Translation (m3, m7, m11) is ignored.
        /// </summary>
        public static Quat FromOpenVr(
            float m0, float m1, float m2,
            float m4, float m5, float m6,
            float m8, float m9, float m10)
            => FromRotationMatrix(m0, m1, m2, m4, m5, m6, m8, m9, m10);
    }

    public static Quat Relative(Quat neutral, Quat current)
        => Quat.Multiply(Quat.Inverse(neutral), current).Normalized();

    public static StickAngles Angles(Quat rotation)
    {
        var q = rotation.Normalized();
        double x = q.X, y = q.Y, z = q.Z, w = q.W;
        double xx = x * x, yy = y * y, zz = z * z;
        double xy = x * y, xz = x * z, yz = y * z;
        double wx = w * x, wy = w * y, wz = w * z;

        double r00 = 1 - 2 * (yy + zz);
        double r01 = 2 * (xy - wz);
        double r02 = 2 * (xz + wy);
        double r10 = 2 * (xy + wz);
        double r11 = 1 - 2 * (xx + zz);
        double r12 = 2 * (yz - wx);
        double r20 = 2 * (xz - wy);
        double r21 = 2 * (yz + wx);
        double r22 = 1 - 2 * (xx + yy);

        // Device forward is -Z. Column 2 of R is where +Z goes, so forward is the negation.
        var forward = (-r02, -r12, -r22);
        var up = (r01, r11, r21);

        double pitch = Math.Asin(Clamp(forward.Item2, -1, 1)) * Deg;
        double yaw = Math.Atan2(forward.Item1, -forward.Item3) * Deg;

        // Upright direction in the plane perpendicular to forward, biased toward world +Y.
        var upright = (-forward.Item1 * forward.Item2, 1 - forward.Item2 * forward.Item2, -forward.Item3 * forward.Item2);
        double uprightLen = Math.Sqrt(upright.Item1 * upright.Item1 + upright.Item2 * upright.Item2 + upright.Item3 * upright.Item3);
        double roll = 0;
        if (uprightLen > 1e-4)
        {
            upright = (upright.Item1 / uprightLen, upright.Item2 / uprightLen, upright.Item3 / uprightLen);
            var right = Cross(forward, upright);
            roll = Math.Atan2(Dot(up, right), Dot(up, upright)) * Deg;
        }

        return new StickAngles(pitch, yaw, roll);
    }

    static Quat FromRotationMatrix(
        double m00, double m01, double m02,
        double m10, double m11, double m12,
        double m20, double m21, double m22)
    {
        double trace = m00 + m11 + m22;
        double x, y, z, w;
        if (trace > 0)
        {
            double s = Math.Sqrt(trace + 1) * 2;
            w = 0.25 * s;
            x = (m21 - m12) / s;
            y = (m02 - m20) / s;
            z = (m10 - m01) / s;
        }
        else if (m00 > m11 && m00 > m22)
        {
            double s = Math.Sqrt(1 + m00 - m11 - m22) * 2;
            w = (m21 - m12) / s;
            x = 0.25 * s;
            y = (m01 + m10) / s;
            z = (m02 + m20) / s;
        }
        else if (m11 > m22)
        {
            double s = Math.Sqrt(1 + m11 - m00 - m22) * 2;
            w = (m02 - m20) / s;
            x = (m01 + m10) / s;
            y = 0.25 * s;
            z = (m12 + m21) / s;
        }
        else
        {
            double s = Math.Sqrt(1 + m22 - m00 - m11) * 2;
            w = (m10 - m01) / s;
            x = (m02 + m20) / s;
            y = (m12 + m21) / s;
            z = 0.25 * s;
        }

        return new Quat(x, y, z, w).Normalized();
    }

    static (double x, double y, double z) Cross(
        (double x, double y, double z) a,
        (double x, double y, double z) b)
        => (a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);

    static double Dot((double x, double y, double z) a, (double x, double y, double z) b)
        => a.x * b.x + a.y * b.y + a.z * b.z;

    static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;

    const double Deg = 180.0 / Math.PI;
}
