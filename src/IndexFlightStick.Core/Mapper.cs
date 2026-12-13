namespace IndexFlightStick;

public static class TriggerButton
{
    public const double Pull = 0.08;

    public static bool Pressed(double pull, bool click) => click || pull >= Pull;
}

public static class Mapper
{
    public static (HandSample Stick, HandSample Throttle) Assign(HandSample? left, HandSample? right, AppConfig config)
    {
        left ??= HandSample.Absent;
        right ??= HandSample.Absent;
        bool rightIsStick = config.StickHand != StickHand.Left;
        var preferred = rightIsStick ? right : left;
        var other = rightIsStick ? left : right;
        if (config.SingleControllerIsStick && !preferred.Present && other.Present)
            return (other, HandSample.Absent);
        return (preferred, other);
    }

    public static OutputState Map(HandSample? stick, HandSample? throttle, AppConfig config, AxisHold hold)
    {
        stick ??= HandSample.Absent;
        throttle ??= HandSample.Absent;
        var state = new OutputState
        {
            StickPresent = stick.Present,
            ThrottlePresent = throttle.Present,
            StickRole = stick.Role,
            ThrottleRole = throttle.Role,
            StickPitch = stick.PitchUpDeg,
            StickRoll = stick.RollRightDeg,
            StickYaw = stick.YawRightDeg,
            ThrottlePitch = throttle.PitchUpDeg,
        };
        for (int i = 0; i < state.Axes.Length; i++)
            state.Axes[i] = 0.5;

        foreach (var binding in config.Axes)
        {
            int index = (int)binding.Axis;
            if (index < 0 || index >= state.Axes.Length)
                continue;
            state.Unipolar[index] = binding.Unipolar;
            bool available = TryDomain(binding, stick, throttle, out double domain);
            double shaped = binding.Unipolar
                ? Shaping.ShapeUnipolar(available ? domain : 0, binding.Deadzone, binding.Curve, binding.Invert)
                : 0;
            if (binding.Unipolar)
            {
                state.Axes[index] = hold.Unipolar(index, available, shaped, config.HoldThrottleOnDisconnect, config.ThrottleFallback);
            }
            else if (available)
            {
                double bipolar = Shaping.ShapeBipolar(domain, binding.Deadzone, binding.Curve, binding.Invert);
                state.Axes[index] = (bipolar + 1) / 2;
            }
            else
            {
                state.Axes[index] = 0.5;
            }
        }

        Array.Clear(state.Buttons);
        foreach (var binding in config.Buttons)
        {
            if (binding.Index < 1 || binding.Index > state.Buttons.Length)
                continue;
            state.Buttons[binding.Index - 1] = ButtonDown(binding.Source, stick, throttle);
        }

        state.HatHundredths = Hat(config.Hat, stick, throttle);
        return state;
    }

    static int Hat(PovSource source, HandSample stick, HandSample throttle)
    {
        HandSample hand;
        double x;
        double y;
        bool active;
        switch (source)
        {
            case PovSource.StickTrackpad:
                hand = stick;
                x = hand.TrackpadX;
                y = hand.TrackpadY;
                active = hand.Present && hand.TrackpadTouch;
                break;
            case PovSource.StickThumbstick:
                hand = stick;
                x = hand.ThumbX;
                y = hand.ThumbY;
                active = hand.Present;
                break;
            case PovSource.ThrottleTrackpad:
                hand = throttle;
                x = hand.TrackpadX;
                y = hand.TrackpadY;
                active = hand.Present && hand.TrackpadTouch;
                break;
            case PovSource.ThrottleThumbstick:
                hand = throttle;
                x = hand.ThumbX;
                y = hand.ThumbY;
                active = hand.Present;
                break;
            default:
                return -1;
        }

        return HatMath.FromVector(x, y, active);
    }

    static bool ButtonDown(ButtonSource source, HandSample stick, HandSample throttle)
    {
        if (source == ButtonSource.None)
            return false;
        bool throttleSide = source is ButtonSource.ThrottleTrigger
            or ButtonSource.ThrottleGrip
            or ButtonSource.ThrottleA
            or ButtonSource.ThrottleB
            or ButtonSource.ThrottleStickClick
            or ButtonSource.ThrottleTrackpadClick
            or ButtonSource.ThrottleTrackpadTouch;
        var hand = throttleSide ? throttle : stick;
        if (!hand.Present)
            return false;
        return source switch
        {
            ButtonSource.StickTrigger or ButtonSource.ThrottleTrigger => hand.TriggerPressed,
            ButtonSource.StickGrip or ButtonSource.ThrottleGrip => hand.GripPressed,
            ButtonSource.StickA or ButtonSource.ThrottleA => hand.A,
            ButtonSource.StickB or ButtonSource.ThrottleB => hand.B,
            ButtonSource.StickStickClick or ButtonSource.ThrottleStickClick => hand.StickClick,
            ButtonSource.StickTrackpadClick or ButtonSource.ThrottleTrackpadClick => hand.TrackpadClick,
            ButtonSource.StickTrackpadTouch or ButtonSource.ThrottleTrackpadTouch => hand.TrackpadTouch,
            _ => false,
        };
    }

    static bool TryDomain(AxisBinding binding, HandSample stick, HandSample throttle, out double domain)
    {
        domain = 0;
        if (binding.Source == ControlSource.None)
            return false;
        if (binding.Source == ControlSource.Constant)
        {
            double c = Shaping.Clamp(binding.Constant, 0, 1);
            domain = binding.Unipolar ? c : c * 2 - 1;
            return true;
        }

        bool throttleSide = IsThrottle(binding.Source);
        var hand = throttleSide ? throttle : stick;
        if (!hand.Present)
            return false;
        if (NeedsPose(binding.Source) && !hand.PoseValid)
            return false;

        bool unit = binding.Source is ControlSource.StickTrigger
            or ControlSource.StickGrip
            or ControlSource.ThrottleTrigger
            or ControlSource.ThrottleGrip;
        double raw = binding.Source switch
        {
            ControlSource.StickPitch or ControlSource.ThrottlePitch => hand.PitchUpDeg,
            ControlSource.StickRoll or ControlSource.ThrottleRoll => hand.RollRightDeg,
            ControlSource.StickYaw or ControlSource.ThrottleYaw => hand.YawRightDeg,
            ControlSource.StickThumbX or ControlSource.ThrottleThumbX => hand.ThumbX,
            ControlSource.StickThumbY or ControlSource.ThrottleThumbY => hand.ThumbY,
            ControlSource.StickTrackpadX or ControlSource.ThrottleTrackpadX => hand.TrackpadX,
            ControlSource.StickTrackpadY or ControlSource.ThrottleTrackpadY => hand.TrackpadY,
            ControlSource.StickTrigger or ControlSource.ThrottleTrigger => hand.Trigger,
            ControlSource.StickGrip or ControlSource.ThrottleGrip => hand.Grip,
            _ => 0,
        };

        if (NeedsPose(binding.Source))
        {
            domain = binding.Unipolar
                ? Shaping.AngleToUnipolar(raw, binding.MinDegrees, binding.MaxDegrees)
                : Shaping.AngleToBipolar(raw, binding.RangeDegrees);
            return true;
        }

        if (unit)
        {
            raw = Shaping.Clamp(raw, 0, 1);
            domain = binding.Unipolar ? raw : raw * 2 - 1;
            return true;
        }

        raw = Shaping.Clamp(raw, -1, 1);
        domain = binding.Unipolar ? (raw + 1) / 2 : raw;
        return true;
    }

    static bool NeedsPose(ControlSource source) => source is ControlSource.StickPitch
        or ControlSource.StickRoll
        or ControlSource.StickYaw
        or ControlSource.ThrottlePitch
        or ControlSource.ThrottleRoll
        or ControlSource.ThrottleYaw;

    static bool IsThrottle(ControlSource source) => source is ControlSource.ThrottlePitch
        or ControlSource.ThrottleRoll
        or ControlSource.ThrottleYaw
        or ControlSource.ThrottleThumbX
        or ControlSource.ThrottleThumbY
        or ControlSource.ThrottleTrigger
        or ControlSource.ThrottleGrip
        or ControlSource.ThrottleTrackpadX
        or ControlSource.ThrottleTrackpadY;
}
