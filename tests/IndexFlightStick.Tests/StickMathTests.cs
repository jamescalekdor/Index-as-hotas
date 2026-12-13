using IndexFlightStick;

namespace IndexFlightStick.Tests;

public class StickMathTests
{
    const double Tol = 0.08;

    [Fact]
    public void Identity_is_centered()
    {
        var angles = StickMath.Angles(StickMath.Quat.Identity);
        Near(angles.PitchUpDeg, 0);
        Near(angles.YawRightDeg, 0);
        Near(angles.RollRightDeg, 0);
    }

    [Fact]
    public void Tip_up_is_positive_pitch()
    {
        var angles = StickMath.Angles(StickMath.Quat.FromAxisAngle(1, 0, 0, Rad(30)));
        Near(angles.PitchUpDeg, 30);
        Near(angles.YawRightDeg, 0);
        Near(angles.RollRightDeg, 0);
    }

    [Fact]
    public void Tip_right_is_positive_yaw()
    {
        // Positive rotation about +Y swings the tip left, so yaw-right is the opposite sign.
        var angles = StickMath.Angles(StickMath.Quat.FromAxisAngle(0, 1, 0, Rad(-30)));
        Near(angles.YawRightDeg, 30);
        Near(angles.PitchUpDeg, 0);
        Near(angles.RollRightDeg, 0);
    }

    [Fact]
    public void Top_tilts_right_is_positive_roll()
    {
        var angles = StickMath.Angles(StickMath.Quat.FromAxisAngle(0, 0, 1, Rad(-30)));
        Near(angles.RollRightDeg, 30);
        Near(angles.PitchUpDeg, 0);
        Near(angles.YawRightDeg, 0);
    }

    [Fact]
    public void OpenVr_matrix_tip_up_matches_quaternion()
    {
        double c = Math.Cos(Rad(30));
        double s = Math.Sin(Rad(30));
        var quat = StickMath.Quat.FromOpenVr(
            1, 0, 0,
            0, (float)c, (float)-s,
            0, (float)s, (float)c);
        var angles = StickMath.Angles(quat);
        Near(angles.PitchUpDeg, 30);
        Near(angles.YawRightDeg, 0, 0.5);
        Near(angles.RollRightDeg, 0, 0.5);
    }

    [Fact]
    public void Relative_to_self_is_zero()
    {
        var tilted = StickMath.Quat.FromAxisAngle(1, 0, 0, Rad(22));
        var angles = StickMath.Angles(StickMath.Relative(tilted, tilted));
        Near(angles.PitchUpDeg, 0);
        Near(angles.YawRightDeg, 0);
        Near(angles.RollRightDeg, 0);
    }

    [Fact]
    public void Auto_recenter_zeros_the_pose_you_connect_with()
    {
        var tracker = new NeutralTracker { AutoRecenterOnConnect = true };
        var held = StickMath.Quat.FromAxisAngle(1, 0, 0, Rad(18));
        var first = tracker.Observe(true, true, held);
        Near(first.PitchUpDeg, 0);

        var pulled = StickMath.Quat.Multiply(held, StickMath.Quat.FromAxisAngle(1, 0, 0, Rad(12)));
        var next = tracker.Observe(true, true, pulled);
        Near(next.PitchUpDeg, 12, 0.5);

        tracker.Observe(false, false, StickMath.Quat.Identity);
        var reconnected = tracker.Observe(true, true, pulled);
        Near(reconnected.PitchUpDeg, 0, 0.5);
    }

    [Fact]
    public void Manual_recenter_captures_the_current_pose()
    {
        var tracker = new NeutralTracker { AutoRecenterOnConnect = false };
        var tilted = StickMath.Quat.FromAxisAngle(0, 1, 0, Rad(-15));
        var before = tracker.Observe(true, true, tilted);
        Near(before.YawRightDeg, 15, 0.5);
        tracker.Recenter();
        var after = tracker.Observe(true, true, tilted);
        Near(after.YawRightDeg, 0, 0.5);
    }

    [Fact]
    public void Reset_restores_the_pose_from_when_tracking_started()
    {
        var tracker = new NeutralTracker { AutoRecenterOnConnect = true };
        var connect = StickMath.Quat.FromAxisAngle(1, 0, 0, Rad(10));
        var connected = tracker.Observe(true, true, connect);
        Near(connected.PitchUpDeg, 0, 0.5);

        var moved = StickMath.Quat.Multiply(connect, StickMath.Quat.FromAxisAngle(1, 0, 0, Rad(8)));
        tracker.Observe(true, true, moved);
        tracker.Recenter();
        var recentered = tracker.Observe(true, true, moved);
        Near(recentered.PitchUpDeg, 0, 0.5);

        tracker.ResetToDefault();
        var restored = tracker.Observe(true, true, moved);
        Near(restored.PitchUpDeg, 8, 0.5);

        var fresh = new NeutralTracker { AutoRecenterOnConnect = false };
        fresh.ResetToDefault();
        var neutral = fresh.Observe(true, true, connect);
        Near(neutral.PitchUpDeg, 10, 0.5);
    }

    [Fact]
    public void Recenter_roll_leaves_pitch_alone_and_reset_restores_roll()
    {
        var tracker = new NeutralTracker { AutoRecenterOnConnect = true };
        var connect = StickMath.Quat.FromAxisAngle(1, 0, 0, Rad(10));
        tracker.Observe(true, true, connect);
        var rolled = StickMath.Quat.Multiply(connect, StickMath.Quat.FromAxisAngle(0, 0, 1, Rad(12)));
        var moved = tracker.Observe(true, true, rolled);
        tracker.RecenterAxis(PoseAxis.Roll);
        var recentered = tracker.Observe(true, true, rolled);
        Near(recentered.RollRightDeg, 0, 0.8);
        Near(recentered.PitchUpDeg, moved.PitchUpDeg, 0.8);

        tracker.ResetAxis(PoseAxis.Roll);
        var restored = tracker.Observe(true, true, rolled);
        Near(restored.RollRightDeg, moved.RollRightDeg, 0.8);
        Near(restored.PitchUpDeg, moved.PitchUpDeg, 0.8);
    }

    static double Rad(double degrees) => degrees * Math.PI / 180.0;

    static void Near(double actual, double expected, double tol = Tol)
        => Assert.True(Math.Abs(actual - expected) <= tol, $"expected {expected} ± {tol}, was {actual}");
}

public class ShapingTests
{
    [Fact]
    public void Bipolar_keeps_endpoints_and_deadzone()
    {
        Assert.Equal(0, Shaping.ShapeBipolar(0.1, 0.2, 0, false));
        Assert.Equal(1, Shaping.ShapeBipolar(1, 0.2, 0.8, false), 3);
        Assert.Equal(-1, Shaping.ShapeBipolar(-1, 0, 1, false), 3);
        Assert.Equal(1, Shaping.ShapeBipolar(-1, 0, 0, true), 3);
    }

    [Fact]
    public void Soft_curve_reduces_the_middle_and_keeps_full_scale()
    {
        double mid = Shaping.ShapeBipolar(0.5, 0, 1, false);
        Assert.True(mid < 0.2, $"soft center should be well below 0.5, was {mid}");
        Assert.Equal(1, Shaping.ShapeBipolar(1, 0, 1, false), 3);
    }

    [Fact]
    public void Throttle_angle_push_forward_is_full()
    {
        Assert.Equal(0, Shaping.AngleToUnipolar(25, 25, -25), 3);
        Assert.Equal(1, Shaping.AngleToUnipolar(-25, 25, -25), 3);
        Assert.Equal(0.5, Shaping.AngleToUnipolar(0, 25, -25), 3);
    }

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(1, 0, 9000)]
    [InlineData(0, -1, 18000)]
    [InlineData(-1, 0, 27000)]
    public void Hat_points_clockwise_from_north(double x, double y, int expected)
        => Assert.Equal(expected, HatMath.FromVector(x, y, true));

    [Fact]
    public void Hat_centers_when_idle_or_inactive()
    {
        Assert.Equal(-1, HatMath.FromVector(0.1, 0.1, true));
        Assert.Equal(-1, HatMath.FromVector(1, 0, false));
        Assert.Equal("N", HatMath.Label(0));
        Assert.Equal("centered", HatMath.Label(-1));
    }
}
