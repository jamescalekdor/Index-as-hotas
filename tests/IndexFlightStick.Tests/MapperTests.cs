using System.Text.Json;
using IndexFlightStick;

namespace IndexFlightStick.Tests;

public class MapperTests
{
    [Fact]
    public void Absent_controllers_center_the_stick_and_hold_throttle_at_the_fallback()
    {
        var config = AppConfig.CreateDefault();
        var output = Mapper.Map(HandSample.Absent, HandSample.Absent, config, new AxisHold());
        Assert.Equal(0.5, output.Axes[(int)VirtualAxis.X], 3);
        Assert.Equal(0.5, output.Axes[(int)VirtualAxis.Y], 3);
        Assert.Equal(0.5, output.Axes[(int)VirtualAxis.Z], 3);
        Assert.Equal(0.5, output.Axes[(int)VirtualAxis.Slider], 3);
        Assert.Equal(0.5, output.Axes[(int)VirtualAxis.Dial], 3);
        Assert.All(output.Buttons, button => Assert.False(button));
        Assert.Equal(-1, output.HatHundredths);
    }

    [Fact]
    public void Full_deflection_reaches_the_ends()
    {
        var stick = Hand(pitch: 55, roll: 55, yaw: -55);
        var output = Mapper.Map(stick, HandSample.Absent, AppConfig.CreateDefault(), new AxisHold());
        Assert.Equal(1, output.Axes[(int)VirtualAxis.X], 3);
        Assert.Equal(1, output.Axes[(int)VirtualAxis.Y], 3);
        Assert.Equal(0, output.Axes[(int)VirtualAxis.Z], 3);

        var shorter = Mapper.Map(Hand(pitch: 35, roll: 35, yaw: -35), HandSample.Absent, AppConfig.CreateDefault(), new AxisHold());
        Assert.True(shorter.Axes[(int)VirtualAxis.Y] < 0.75, "35° stays inside the soft 55° throw");
        Assert.True(shorter.Axes[(int)VirtualAxis.Y] > 0.6, "35° should still move the stick, not sit near center");
        var nudge = Mapper.Map(Hand(pitch: 12), HandSample.Absent, AppConfig.CreateDefault(), new AxisHold());
        Assert.True(nudge.Axes[(int)VirtualAxis.Y] < 0.56, "the first bit of pitch should be a soft start");
        Assert.Equal(0.8, AppConfig.CreateDefault().Axes.First(axis => axis.Axis == VirtualAxis.Y).Curve);
        Assert.Equal(35, AppConfig.CreateDefault().Axes.First(axis => axis.Axis == VirtualAxis.Rz).RangeDegrees);
        Assert.Equal(0, AppConfig.CreateDefault().Axes.First(axis => axis.Axis == VirtualAxis.Rz).Curve);
    }

    [Fact]
    public void Push_throttle_forward_is_full_and_pull_back_is_idle()
    {
        var config = AppConfig.CreateDefault();
        var hold = new AxisHold();
        var full = Mapper.Map(Hand(), Hand(pitch: -25, role: "left"), config, hold);
        var idle = Mapper.Map(Hand(), Hand(pitch: 25, role: "left"), config, hold);
        Assert.Equal(1, full.Axes[(int)VirtualAxis.Slider], 3);
        Assert.Equal(0, idle.Axes[(int)VirtualAxis.Slider], 3);
    }

    [Fact]
    public void Throttle_holds_the_last_value_when_that_controller_drops()
    {
        var config = AppConfig.CreateDefault();
        var hold = new AxisHold();
        Mapper.Map(Hand(), Hand(pitch: -25, role: "left"), config, hold);
        var dropped = Mapper.Map(Hand(), HandSample.Absent, config, hold);
        Assert.Equal(1, dropped.Axes[(int)VirtualAxis.Slider], 3);
        Assert.Equal(0.5, dropped.Axes[(int)VirtualAxis.Rz], 3);

        config.HoldThrottleOnDisconnect = false;
        var released = Mapper.Map(Hand(), HandSample.Absent, config, new AxisHold());
        Assert.Equal(0.5, released.Axes[(int)VirtualAxis.Slider], 3);
    }

    [Fact]
    public void Default_buttons_follow_the_hotas_order()
    {
        var stick = Hand() with { TriggerPressed = true, A = true };
        var throttle = Hand(role: "left") with { GripPressed = true };
        var output = Mapper.Map(stick, throttle, AppConfig.CreateDefault(), new AxisHold());
        Assert.False(output.Buttons[0]);
        Assert.False(output.Buttons[1]);
        Assert.True(output.Buttons[2]);
        Assert.True(output.Buttons[4] == false);
        Assert.True(output.Buttons[5]);
    }

    [Fact]
    public void Stick_trigger_is_wheel_and_throttle_trigger_stays_dial()
    {
        var config = AppConfig.CreateDefault();
        var output = Mapper.Map(
            Hand() with { Trigger = 1, TriggerPressed = true },
            Hand(role: "left") with { Trigger = 0.25, TriggerPressed = true },
            config,
            new AxisHold());
        Assert.Equal(1, output.Axes[(int)VirtualAxis.Wheel], 3);
        Assert.Equal(0.25, output.Axes[(int)VirtualAxis.Dial], 3);
        Assert.False(output.Buttons[0]);
        Assert.True(output.Buttons[4]);
        Assert.Equal(ButtonSource.None, config.Buttons[0].Source);
        Assert.Equal(ButtonSource.ThrottleTrigger, config.Buttons[4].Source);
    }

    [Fact]
    public void One_controller_becomes_the_stick_even_if_it_is_the_other_hand()
    {
        var left = Hand(role: "left", pitch: 10);
        var config = AppConfig.CreateDefault();
        config.StickHand = StickHand.Right;
        var (stick, throttle) = Mapper.Assign(left, HandSample.Absent, config);
        Assert.True(stick.Present);
        Assert.Equal("left", stick.Role);
        Assert.False(throttle.Present);

        config.SingleControllerIsStick = false;
        (stick, throttle) = Mapper.Assign(left, HandSample.Absent, config);
        Assert.False(stick.Present);
        Assert.True(throttle.Present);
    }

    [Fact]
    public void Trackpad_hat_uses_touch()
    {
        var stick = Hand() with { TrackpadX = 0, TrackpadY = 1, TrackpadTouch = true };
        var touched = Mapper.Map(stick, HandSample.Absent, AppConfig.CreateDefault(), new AxisHold());
        Assert.Equal(0, touched.HatHundredths);

        var untouched = Mapper.Map(stick with { TrackpadTouch = false }, HandSample.Absent, AppConfig.CreateDefault(), new AxisHold());
        Assert.Equal(-1, untouched.HatHundredths);
    }

    static HandSample Hand(double pitch = 0, double roll = 0, double yaw = 0, string role = "right") => new()
    {
        Present = true,
        PoseValid = true,
        Role = role,
        PitchUpDeg = pitch,
        RollRightDeg = roll,
        YawRightDeg = yaw,
    };
}

public class ConfigTests
{
    [Fact]
    public void Config_round_trips_and_keeps_the_default_map()
    {
        var path = Path.Combine(Path.GetTempPath(), "index-flight-stick-test-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var store = new ConfigStore(path);
            var config = AppConfig.CreateDefault();
            config.StickHand = StickHand.Left;
            config.Axes[1].Invert = true;
            store.Save(config);

            var loaded = new ConfigStore(path).Load();
            Assert.Equal(StickHand.Left, loaded.StickHand);
            Assert.Equal(OutputState.Count, loaded.Axes.Count);
            Assert.Equal(ControlSource.StickTrigger, loaded.Axes.Single(axis => axis.Axis == VirtualAxis.Wheel).Source);
            Assert.Equal(ControlSource.ThrottleTrigger, loaded.Axes.Single(axis => axis.Axis == VirtualAxis.Dial).Source);
            Assert.Equal(ButtonSource.None, loaded.Buttons[0].Source);
            Assert.True(loaded.Axes[1].Invert);
            Assert.Equal(ControlSource.StickPitch, loaded.Axes[1].Source);
            Assert.Equal(16, loaded.Buttons.Count);
            Assert.False(store.CreatedNew);
            Assert.Equal(4, loaded.FaceButtons.Count);
            Assert.Equal(FaceOutputKind.Joystick, loaded.FaceButtons[0].Output);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void Face_buttons_press_a_joystick_button_or_a_keyboard_key()
    {
        var config = AppConfig.CreateDefault();
        config.FaceButtons =
        [
            new FaceBinding { Hand = FaceHand.Right, Button = FaceButton.A, Output = FaceOutputKind.Joystick, JoystickButton = 12 },
            new FaceBinding { Hand = FaceHand.Right, Button = FaceButton.B, Output = FaceOutputKind.Keyboard, Key = "Space" },
            new FaceBinding { Hand = FaceHand.Left, Button = FaceButton.A, Output = FaceOutputKind.Joystick, JoystickButton = 7 },
            new FaceBinding { Hand = FaceHand.Left, Button = FaceButton.B, Output = FaceOutputKind.Keyboard, Key = "Tab" },
        ];
        var right = new HandSample { Present = true, A = true, B = true };
        var left = HandSample.Absent;
        var output = new OutputState();
        FaceMap.Apply(output, left, right, config.FaceButtons);
        Assert.True(output.Buttons[11]);
        Assert.False(output.Buttons[6]);
        var keys = FaceMap.KeysDown(left, right, config.FaceButtons);
        Assert.Contains("Space", keys);
        Assert.DoesNotContain("Tab", keys);
    }

    [Fact]
    public void Missing_face_map_keeps_the_saved_joystick_buttons()
    {
        var config = AppConfig.CreateDefault();
        config.Buttons.First(button => button.Source == ButtonSource.StickA).Index = 10;
        config.FaceButtons = [];
        config.Normalize();
        var right = config.FaceButtons.Single(face => face.Hand == FaceHand.Right && face.Button == FaceButton.A);
        Assert.Equal(10, right.JoystickButton);
    }

    [Fact]
    public void Missing_face_map_is_written_back_to_the_config_file()
    {
        var path = Path.Combine(Path.GetTempPath(), "index-flight-stick-test-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var config = AppConfig.CreateDefault();
            config.StickHand = StickHand.Left;
            config.FaceButtons = [];
            File.WriteAllText(path, JsonSerializer.Serialize(config, ConfigStore.Options));

            var loaded = new ConfigStore(path).Load();
            Assert.Equal(StickHand.Left, loaded.StickHand);
            Assert.Equal(4, loaded.FaceButtons.Count);
            Assert.Contains("\"faceButtons\"", File.ReadAllText(path));
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void Button_test_shows_a_trigger_pull_and_an_a_key()
    {
        var config = AppConfig.CreateDefault();
        config.FaceButtons =
        [
            new FaceBinding { Hand = FaceHand.Right, Button = FaceButton.A, Output = FaceOutputKind.Keyboard, Key = "Space" },
            new FaceBinding { Hand = FaceHand.Right, Button = FaceButton.B, Output = FaceOutputKind.Joystick, JoystickButton = 4 },
            new FaceBinding { Hand = FaceHand.Left, Button = FaceButton.A, Output = FaceOutputKind.Joystick, JoystickButton = 7 },
            new FaceBinding { Hand = FaceHand.Left, Button = FaceButton.B, Output = FaceOutputKind.Joystick, JoystickButton = 8 },
        ];
        var right = new HandSample { Present = true, Trigger = 0.4, TriggerClick = true, A = true };
        var rows = ButtonWatch.Rows(HandSample.Absent, right, config);
        var pull = rows.Single(row => row.Control == "Right trigger pull");
        var click = rows.Single(row => row.Control == "Right trigger click");
        var a = rows.Single(row => row.Control == "Right A");
        Assert.Equal("0.40", pull.Seen);
        Assert.True(pull.On);
        Assert.Equal("not mapped", pull.Sends);
        Assert.Equal("down", click.Seen);
        Assert.Equal("not mapped", click.Sends);
        Assert.Equal("Space", a.Sends);
        Assert.True(a.On);
        Assert.True(TriggerButton.Pressed(0.4, false));
        Assert.False(TriggerButton.Pressed(0.02, false));
    }
}
