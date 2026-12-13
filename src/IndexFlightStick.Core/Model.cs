namespace IndexFlightStick;

public enum StickHand
{
    Right,
    Left,
}

public enum VirtualAxis
{
    X,
    Y,
    Z,
    Rx,
    Ry,
    Rz,
    Slider,
    Dial,
    Wheel,
}

public enum ControlSource
{
    None,
    StickPitch,
    StickRoll,
    StickYaw,
    StickThumbX,
    StickThumbY,
    StickTrigger,
    StickGrip,
    StickTrackpadX,
    StickTrackpadY,
    ThrottlePitch,
    ThrottleRoll,
    ThrottleYaw,
    ThrottleThumbX,
    ThrottleThumbY,
    ThrottleTrigger,
    ThrottleGrip,
    ThrottleTrackpadX,
    ThrottleTrackpadY,
    Constant,
}

public enum ButtonSource
{
    None,
    StickTrigger,
    StickGrip,
    StickA,
    StickB,
    StickStickClick,
    StickTrackpadClick,
    StickTrackpadTouch,
    ThrottleTrigger,
    ThrottleGrip,
    ThrottleA,
    ThrottleB,
    ThrottleStickClick,
    ThrottleTrackpadClick,
    ThrottleTrackpadTouch,
}

public enum PovSource
{
    None,
    StickTrackpad,
    StickThumbstick,
    ThrottleTrackpad,
    ThrottleThumbstick,
}

public static class SourceNames
{
    public static string Axis(ControlSource source) => source switch
    {
        ControlSource.None => "None",
        ControlSource.StickPitch => "Stick pitch",
        ControlSource.StickRoll => "Stick roll",
        ControlSource.StickYaw => "Stick yaw",
        ControlSource.StickThumbX => "Stick thumb X",
        ControlSource.StickThumbY => "Stick thumb Y",
        ControlSource.StickTrigger => "Stick trigger",
        ControlSource.StickGrip => "Stick grip",
        ControlSource.StickTrackpadX => "Stick trackpad X",
        ControlSource.StickTrackpadY => "Stick trackpad Y",
        ControlSource.ThrottlePitch => "Throttle pitch",
        ControlSource.ThrottleRoll => "Throttle roll",
        ControlSource.ThrottleYaw => "Throttle yaw",
        ControlSource.ThrottleThumbX => "Throttle thumb X",
        ControlSource.ThrottleThumbY => "Throttle thumb Y",
        ControlSource.ThrottleTrigger => "Throttle trigger",
        ControlSource.ThrottleGrip => "Throttle grip",
        ControlSource.ThrottleTrackpadX => "Throttle trackpad X",
        ControlSource.ThrottleTrackpadY => "Throttle trackpad Y",
        ControlSource.Constant => "Constant",
        _ => source.ToString(),
    };

    public static string Button(ButtonSource source) => source switch
    {
        ButtonSource.None => "None",
        ButtonSource.StickTrigger => "Stick trigger",
        ButtonSource.StickGrip => "Stick grip",
        ButtonSource.StickA => "Stick A",
        ButtonSource.StickB => "Stick B",
        ButtonSource.StickStickClick => "Stick thumb click",
        ButtonSource.StickTrackpadClick => "Stick trackpad click",
        ButtonSource.StickTrackpadTouch => "Stick trackpad touch",
        ButtonSource.ThrottleTrigger => "Throttle trigger",
        ButtonSource.ThrottleGrip => "Throttle grip",
        ButtonSource.ThrottleA => "Throttle A",
        ButtonSource.ThrottleB => "Throttle B",
        ButtonSource.ThrottleStickClick => "Throttle thumb click",
        ButtonSource.ThrottleTrackpadClick => "Throttle trackpad click",
        ButtonSource.ThrottleTrackpadTouch => "Throttle trackpad touch",
        _ => source.ToString(),
    };

    public static string Hat(PovSource source) => source switch
    {
        PovSource.None => "None",
        PovSource.StickTrackpad => "Stick trackpad",
        PovSource.StickThumbstick => "Stick thumbstick",
        PovSource.ThrottleTrackpad => "Throttle trackpad",
        PovSource.ThrottleThumbstick => "Throttle thumbstick",
        _ => source.ToString(),
    };

    public static string AxisLetter(VirtualAxis axis) => axis switch
    {
        VirtualAxis.X => "X",
        VirtualAxis.Y => "Y",
        VirtualAxis.Z => "Z",
        VirtualAxis.Rx => "Rx",
        VirtualAxis.Ry => "Ry",
        VirtualAxis.Rz => "Rz",
        VirtualAxis.Slider => "Slider",
        VirtualAxis.Dial => "Dial",
        VirtualAxis.Wheel => "Wheel",
        _ => axis.ToString(),
    };
}

public sealed record HandSample
{
    public static HandSample Absent { get; } = new();

    public bool Present { get; init; }
    public bool PoseValid { get; init; }
    public string Role { get; init; } = "";
    public double PitchUpDeg { get; init; }
    public double YawRightDeg { get; init; }
    public double RollRightDeg { get; init; }
    public double ThumbX { get; init; }
    public double ThumbY { get; init; }
    public double Trigger { get; init; }
    public double Grip { get; init; }
    public double TrackpadX { get; init; }
    public double TrackpadY { get; init; }
    public bool TrackpadTouch { get; init; }
    public bool TriggerClick { get; init; }
    public bool TriggerPressed { get; init; }
    public bool GripPressed { get; init; }
    public bool A { get; init; }
    public bool B { get; init; }
    public bool StickClick { get; init; }
    public bool TrackpadClick { get; init; }
}

public sealed class AxisBinding
{
    public VirtualAxis Axis { get; set; }
    public ControlSource Source { get; set; }
    public bool Invert { get; set; }
    public double Deadzone { get; set; }
    public double Curve { get; set; }
    public bool Unipolar { get; set; }
    public double RangeDegrees { get; set; } = 35;
    public double MinDegrees { get; set; } = 25;
    public double MaxDegrees { get; set; } = -25;
    public double Constant { get; set; } = 0.5;
}

public sealed class ButtonBinding
{
    public int Index { get; set; }
    public ButtonSource Source { get; set; }
}

public enum FaceHand
{
    Right,
    Left,
}

public enum FaceButton
{
    A,
    B,
}

public enum FaceOutputKind
{
    Joystick,
    Keyboard,
}

public sealed class FaceBinding
{
    public FaceHand Hand { get; set; }
    public FaceButton Button { get; set; }
    public FaceOutputKind Output { get; set; }
    public int JoystickButton { get; set; } = 1;
    public string Key { get; set; } = "Space";
}

public static class FaceMap
{
    public static ButtonSource Source(FaceHand hand, FaceButton button, StickHand stickHand)
    {
        bool stick = hand == FaceHand.Right ? stickHand != StickHand.Left : stickHand == StickHand.Left;
        return (stick, button) switch
        {
            (true, FaceButton.A) => ButtonSource.StickA,
            (true, FaceButton.B) => ButtonSource.StickB,
            (false, FaceButton.A) => ButtonSource.ThrottleA,
            _ => ButtonSource.ThrottleB,
        };
    }

    public static List<FaceBinding> Infer(IReadOnlyList<ButtonBinding>? buttons, StickHand stickHand)
    {
        int Find(ButtonSource source, int fallback)
        {
            var hit = buttons?.FirstOrDefault(button => button.Source == source);
            return hit is { Index: >= 1 and <= 16 } ? hit.Index : fallback;
        }

        FaceBinding Make(FaceHand hand, FaceButton button, int fallback, string key) => new()
        {
            Hand = hand,
            Button = button,
            Output = FaceOutputKind.Joystick,
            JoystickButton = Find(Source(hand, button, stickHand), fallback),
            Key = key,
        };

        return
        [
            Make(FaceHand.Right, FaceButton.A, 3, "Space"),
            Make(FaceHand.Right, FaceButton.B, 4, "LeftControl"),
            Make(FaceHand.Left, FaceButton.A, 7, "LeftShift"),
            Make(FaceHand.Left, FaceButton.B, 8, "Tab"),
        ];
    }

    public static void SyncGrid(AppConfig config)
    {
        var faces = config.FaceButtons ?? Infer(config.Buttons, config.StickHand);
        var owned = new HashSet<ButtonSource>(faces.Select(face => Source(face.Hand, face.Button, config.StickHand)));
        config.Buttons ??= AppConfig.DefaultButtons();
        foreach (var button in config.Buttons)
        {
            if (owned.Contains(button.Source))
                button.Source = ButtonSource.None;
        }

        foreach (var face in faces.Where(face => face.Output == FaceOutputKind.Joystick))
        {
            int index = Math.Clamp(face.JoystickButton, 1, 16);
            var slot = config.Buttons.FirstOrDefault(button => button.Index == index);
            if (slot == null)
            {
                slot = new ButtonBinding { Index = index };
                config.Buttons.Add(slot);
            }

            slot.Source = Source(face.Hand, face.Button, config.StickHand);
        }
    }

    public static void Apply(OutputState output, HandSample left, HandSample right, IEnumerable<FaceBinding>? faces)
    {
        if (faces == null)
            return;
        foreach (var face in faces)
        {
            if (face.Output != FaceOutputKind.Joystick || face.JoystickButton is < 1 or > 16)
                continue;
            if (Down(face, left, right))
                output.Buttons[face.JoystickButton - 1] = true;
        }
    }

    public static List<string> KeysDown(HandSample left, HandSample right, IEnumerable<FaceBinding>? faces)
    {
        var keys = new List<string>();
        if (faces == null)
            return keys;
        foreach (var face in faces)
        {
            if (face.Output != FaceOutputKind.Keyboard || string.IsNullOrWhiteSpace(face.Key))
                continue;
            if (Down(face, left, right))
                keys.Add(face.Key);
        }

        return keys;
    }

    static bool Down(FaceBinding face, HandSample left, HandSample right)
    {
        var hand = face.Hand == FaceHand.Left ? left : right;
        return face.Button == FaceButton.A ? hand.A : hand.B;
    }
}

public sealed class AppConfig
{
    public int Version { get; set; } = 1;
    public int VJoyDeviceId { get; set; } = 1;
    public StickHand StickHand { get; set; } = StickHand.Right;
    public bool SingleControllerIsStick { get; set; } = true;
    public bool AutoRecenterOnConnect { get; set; } = true;
    public bool HoldThrottleOnDisconnect { get; set; } = true;
    public double ThrottleFallback { get; set; } = 0.5;
    public double GripClickThreshold { get; set; } = 0.7;
    public int PollHz { get; set; } = 125;
    public PovSource Hat { get; set; } = PovSource.StickTrackpad;
    public List<AxisBinding> Axes { get; set; } = DefaultAxes();
    public List<ButtonBinding> Buttons { get; set; } = DefaultButtons();
    public List<FaceBinding> FaceButtons { get; set; } = [];

    public static AppConfig CreateDefault()
    {
        var buttons = DefaultButtons();
        return new()
        {
            Axes = DefaultAxes(),
            Buttons = buttons,
            FaceButtons = FaceMap.Infer(buttons, StickHand.Right),
        };
    }

    public static List<AxisBinding> DefaultAxes() =>
    [
        new() { Axis = VirtualAxis.X, Source = ControlSource.StickRoll, Deadzone = 0.04, Curve = 0.8, RangeDegrees = 55 },
        new() { Axis = VirtualAxis.Y, Source = ControlSource.StickPitch, Deadzone = 0.04, Curve = 0.8, RangeDegrees = 55 },
        new() { Axis = VirtualAxis.Z, Source = ControlSource.StickYaw, Deadzone = 0.05, Curve = 0.8, RangeDegrees = 55 },
        new() { Axis = VirtualAxis.Rx, Source = ControlSource.StickThumbX, Deadzone = 0.12 },
        new() { Axis = VirtualAxis.Ry, Source = ControlSource.StickThumbY, Deadzone = 0.12 },
        new() { Axis = VirtualAxis.Rz, Source = ControlSource.ThrottleRoll, Deadzone = 0.05, RangeDegrees = 35 },
        new() { Axis = VirtualAxis.Slider, Source = ControlSource.ThrottlePitch, Unipolar = true, MinDegrees = 25, MaxDegrees = -25 },
        new() { Axis = VirtualAxis.Dial, Source = ControlSource.ThrottleTrigger, Unipolar = true },
        new() { Axis = VirtualAxis.Wheel, Source = ControlSource.StickTrigger, Unipolar = true },
    ];

    public static List<ButtonBinding> DefaultButtons()
    {
        ButtonSource[] sources =
        [
            ButtonSource.None,
            ButtonSource.StickGrip,
            ButtonSource.StickA,
            ButtonSource.StickB,
            ButtonSource.ThrottleTrigger,
            ButtonSource.ThrottleGrip,
            ButtonSource.ThrottleA,
            ButtonSource.ThrottleB,
            ButtonSource.StickStickClick,
            ButtonSource.StickTrackpadClick,
            ButtonSource.ThrottleStickClick,
            ButtonSource.ThrottleTrackpadClick,
            ButtonSource.None,
            ButtonSource.None,
            ButtonSource.None,
            ButtonSource.None,
        ];
        return sources.Select((source, index) => new ButtonBinding { Index = index + 1, Source = source }).ToList();
    }

    public AppConfig Normalize()
    {
        if (Axes == null || Axes.Count == 0)
            Axes = DefaultAxes();
        if (Buttons == null || Buttons.Count == 0)
            Buttons = DefaultButtons();
        if (FaceButtons == null || FaceButtons.Count == 0)
            FaceButtons = FaceMap.Infer(Buttons, StickHand);
        foreach (var face in FaceButtons)
        {
            if (face.JoystickButton < 1 || face.JoystickButton > 16)
                face.JoystickButton = 1;
            if (string.IsNullOrWhiteSpace(face.Key))
                face.Key = "Space";
        }
        if (VJoyDeviceId < 1 || VJoyDeviceId > 16)
            VJoyDeviceId = 1;
        if (PollHz < 20 || PollHz > 250)
            PollHz = 125;
        if (GripClickThreshold <= 0 || GripClickThreshold > 1)
            GripClickThreshold = 0.7;
        ThrottleFallback = Shaping.Clamp(ThrottleFallback, 0, 1);
        Version = 1;
        return this;
    }
}

public sealed class OutputState
{
    public const int Count = 9;
    public double[] Axes { get; } = new double[Count];
    public bool[] Unipolar { get; } = new bool[Count];
    public bool[] Buttons { get; } = new bool[16];
    public int HatHundredths { get; set; } = -1;
    public bool StickPresent { get; set; }
    public bool ThrottlePresent { get; set; }
    public string StickRole { get; set; } = "";
    public string ThrottleRole { get; set; } = "";
    public double StickPitch { get; set; }
    public double StickRoll { get; set; }
    public double StickYaw { get; set; }
    public double ThrottlePitch { get; set; }
}

public sealed class AxisHold
{
    readonly double?[] _last = new double?[OutputState.Count];

    public void Clear() => Array.Clear(_last);

    public double Unipolar(int index, bool available, double value, bool hold, double fallback)
    {
        if (available)
        {
            _last[index] = value;
            return value;
        }

        if (hold && _last[index] is double kept)
            return kept;
        return fallback;
    }
}
