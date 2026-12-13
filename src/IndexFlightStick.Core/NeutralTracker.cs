namespace IndexFlightStick;

public enum PoseAxis
{
    All,
    Pitch,
    Yaw,
    Roll,
}

/// <summary>
/// The first valid pose after a controller connects is that hand's default center.
/// Auto-recenter uses it immediately. A manual recenter replaces the active center.
/// Reset restores the connect-time pose, or identity if that pose was never stored.
/// One axis can be recentered or reset without moving the other two.
/// </summary>
public sealed class NeutralTracker
{
    StickMath.Quat _neutral = StickMath.Quat.Identity;
    StickMath.Quat _connect = StickMath.Quat.Identity;
    StickMath.Quat _last;
    double _biasPitch;
    double _biasYaw;
    double _biasRoll;
    bool _hasNeutral;
    bool _hasConnect;
    bool _lastValid;
    bool _seenThisConnection;

    public bool AutoRecenterOnConnect { get; set; } = true;

    public StickAngles Observe(bool connected, bool poseValid, StickMath.Quat current)
    {
        if (connected && poseValid && !_seenThisConnection)
        {
            _connect = current;
            _hasConnect = true;
            _seenThisConnection = true;
            if (AutoRecenterOnConnect)
            {
                _neutral = current;
                _hasNeutral = true;
                ClearBias();
            }
        }

        if (!connected)
            _seenThisConnection = false;

        if (!poseValid)
        {
            _lastValid = false;
            return default;
        }

        _last = current;
        _lastValid = true;
        return ApplyBias(Unbiased(current));
    }

    public void Recenter()
    {
        if (!_lastValid)
            return;
        _neutral = _last;
        _hasNeutral = true;
        ClearBias();
    }

    public void ResetToDefault()
    {
        if (_hasConnect)
        {
            _neutral = _connect;
            _hasNeutral = true;
        }
        else
        {
            _neutral = StickMath.Quat.Identity;
            _hasNeutral = false;
        }

        ClearBias();
    }

    public void RecenterAxis(PoseAxis axis)
    {
        if (axis == PoseAxis.All)
        {
            Recenter();
            return;
        }

        if (!_lastValid)
            return;
        SetBias(axis, Component(Unbiased(_last), axis));
    }

    public void ResetAxis(PoseAxis axis)
    {
        if (axis == PoseAxis.All)
        {
            ResetToDefault();
            return;
        }

        var basis = _hasNeutral ? _neutral : StickMath.Quat.Identity;
        var reference = _hasConnect ? _connect : StickMath.Quat.Identity;
        var atDefault = StickMath.Angles(StickMath.Relative(basis, reference));
        SetBias(axis, Component(atDefault, axis));
    }

    StickAngles Unbiased(StickMath.Quat current)
    {
        var basis = _hasNeutral ? _neutral : StickMath.Quat.Identity;
        return StickMath.Angles(StickMath.Relative(basis, current));
    }

    StickAngles ApplyBias(StickAngles raw) => new(
        raw.PitchUpDeg - _biasPitch,
        raw.YawRightDeg - _biasYaw,
        raw.RollRightDeg - _biasRoll);

    void ClearBias()
    {
        _biasPitch = 0;
        _biasYaw = 0;
        _biasRoll = 0;
    }

    void SetBias(PoseAxis axis, double value)
    {
        switch (axis)
        {
            case PoseAxis.Pitch:
                _biasPitch = value;
                break;
            case PoseAxis.Yaw:
                _biasYaw = value;
                break;
            case PoseAxis.Roll:
                _biasRoll = value;
                break;
        }
    }

    static double Component(StickAngles angles, PoseAxis axis) => axis switch
    {
        PoseAxis.Pitch => angles.PitchUpDeg,
        PoseAxis.Yaw => angles.YawRightDeg,
        PoseAxis.Roll => angles.RollRightDeg,
        _ => 0,
    };
}
