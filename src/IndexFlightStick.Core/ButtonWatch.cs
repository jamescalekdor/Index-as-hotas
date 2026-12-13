namespace IndexFlightStick;

public static class ButtonWatch
{
    public sealed record Row(string Control, string Seen, string Sends, bool On);

    public static IReadOnlyList<Row> Rows(HandSample? left, HandSample? right, AppConfig config)
    {
        left ??= HandSample.Absent;
        right ??= HandSample.Absent;
        var rows = new List<Row>();
        Hand(rows, "Right", right, FaceHand.Right, config);
        Hand(rows, "Left", left, FaceHand.Left, config);
        return rows;
    }

    static void Hand(List<Row> rows, string name, HandSample hand, FaceHand face, AppConfig config)
    {
        bool stick = face == FaceHand.Right ? config.StickHand != StickHand.Left : config.StickHand == StickHand.Left;
        var trigger = stick ? ButtonSource.StickTrigger : ButtonSource.ThrottleTrigger;
        var thumb = stick ? ButtonSource.StickStickClick : ButtonSource.ThrottleStickClick;
        var pad = stick ? ButtonSource.StickTrackpadClick : ButtonSource.ThrottleTrackpadClick;
        string triggerSends = JoystickDestination(config, trigger);

        rows.Add(new Row(
            name + " trigger pull",
            hand.Present ? hand.Trigger.ToString("0.00") : "absent",
            triggerSends,
            hand.Present && hand.Trigger >= TriggerButton.Pull));
        rows.Add(new Row(
            name + " trigger click",
            Mark(hand.Present, hand.TriggerClick),
            triggerSends,
            hand.Present && hand.TriggerClick));
        rows.Add(FaceRow(name + " A", hand, hand.A, face, FaceButton.A, config));
        rows.Add(FaceRow(name + " B", hand, hand.B, face, FaceButton.B, config));
        rows.Add(new Row(
            name + " thumb click",
            Mark(hand.Present, hand.StickClick),
            JoystickDestination(config, thumb),
            hand.Present && hand.StickClick));
        rows.Add(new Row(
            name + " trackpad click",
            Mark(hand.Present, hand.TrackpadClick),
            JoystickDestination(config, pad),
            hand.Present && hand.TrackpadClick));
    }

    static Row FaceRow(string control, HandSample hand, bool down, FaceHand face, FaceButton button, AppConfig config)
    {
        var binding = config.FaceButtons?.FirstOrDefault(item => item.Hand == face && item.Button == button);
        string sends = binding == null
            ? "not mapped"
            : binding.Output == FaceOutputKind.Keyboard
                ? binding.Key
                : "vJoy button " + Math.Clamp(binding.JoystickButton, 1, 16);
        return new Row(control, Mark(hand.Present, down), sends, hand.Present && down);
    }

    static string JoystickDestination(AppConfig config, ButtonSource source)
    {
        var hit = config.Buttons?.FirstOrDefault(button => button.Source == source);
        return hit is { Index: >= 1 and <= 16 } ? "vJoy button " + hit.Index : "not mapped";
    }

    static string Mark(bool present, bool down)
    {
        if (!present)
            return "absent";
        return down ? "down" : "up";
    }
}
