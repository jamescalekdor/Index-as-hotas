using System.Diagnostics;

namespace IndexFlightStick;

sealed class FeedSnapshot
{
    public string SteamVr { get; init; } = "Starting";
    public string VJoy { get; init; } = "Starting";
    public bool SteamVrConnected { get; init; }
    public bool VJoyReady { get; init; }
    public string InputPath { get; init; } = "";
    public int Controllers { get; init; }
    public StickHand StickHand { get; init; }
    public HandSample Left { get; init; } = HandSample.Absent;
    public HandSample Right { get; init; } = HandSample.Absent;
    public OutputState Output { get; init; } = new();
}

public enum CenterCommand
{
    None = 0,
    RecenterLeftAll,
    RecenterLeftRoll,
    RecenterLeftPitch,
    RecenterLeftYaw,
    RecenterRightAll,
    RecenterRightRoll,
    RecenterRightPitch,
    RecenterRightYaw,
    ResetLeftAll,
    ResetLeftRoll,
    ResetLeftPitch,
    ResetLeftYaw,
    ResetRightAll,
    ResetRightRoll,
    ResetRightPitch,
    ResetRightYaw,
}

static class CenterMenus
{
    public static readonly CenterCommand[] Recenter =
    [
        CenterCommand.RecenterRightAll,
        CenterCommand.RecenterRightRoll,
        CenterCommand.RecenterRightPitch,
        CenterCommand.RecenterRightYaw,
        CenterCommand.RecenterLeftAll,
        CenterCommand.RecenterLeftRoll,
        CenterCommand.RecenterLeftPitch,
        CenterCommand.RecenterLeftYaw,
    ];

    public static readonly CenterCommand[] Reset =
    [
        CenterCommand.ResetRightAll,
        CenterCommand.ResetRightRoll,
        CenterCommand.ResetRightPitch,
        CenterCommand.ResetRightYaw,
        CenterCommand.ResetLeftAll,
        CenterCommand.ResetLeftRoll,
        CenterCommand.ResetLeftPitch,
        CenterCommand.ResetLeftYaw,
    ];

    public static bool Visible(CenterCommand command, StickHand stickHand)
    {
        var axis = Axis(command);
        if (axis == PoseAxis.All)
            return true;
        bool left = IsLeft(command);
        bool stick = left ? stickHand == StickHand.Left : stickHand != StickHand.Left;
        if (!stick)
            return axis == PoseAxis.Pitch;
        return axis is PoseAxis.Roll or PoseAxis.Pitch or PoseAxis.Yaw;
    }

    public static string Label(CenterCommand command, StickHand stickHand, bool prefixReset)
    {
        bool left = IsLeft(command);
        bool stick = left ? stickHand == StickHand.Left : stickHand != StickHand.Left;
        string hand = left ? "Left" : "Right";
        string axis = Axis(command) switch
        {
            PoseAxis.Roll => "roll",
            PoseAxis.Pitch => stick ? "pitch" : "throttle",
            PoseAxis.Yaw => "yaw",
            _ => "all",
        };
        string name = hand + " " + axis;
        return prefixReset && IsReset(command) ? "Reset " + name : name;
    }

    public static bool IsLeft(CenterCommand command) => command is CenterCommand.RecenterLeftAll
        or CenterCommand.RecenterLeftRoll
        or CenterCommand.RecenterLeftPitch
        or CenterCommand.RecenterLeftYaw
        or CenterCommand.ResetLeftAll
        or CenterCommand.ResetLeftRoll
        or CenterCommand.ResetLeftPitch
        or CenterCommand.ResetLeftYaw;

    public static bool IsReset(CenterCommand command) => command is CenterCommand.ResetLeftAll
        or CenterCommand.ResetLeftRoll
        or CenterCommand.ResetLeftPitch
        or CenterCommand.ResetLeftYaw
        or CenterCommand.ResetRightAll
        or CenterCommand.ResetRightRoll
        or CenterCommand.ResetRightPitch
        or CenterCommand.ResetRightYaw;

    public static PoseAxis Axis(CenterCommand command) => command switch
    {
        CenterCommand.RecenterLeftRoll or CenterCommand.RecenterRightRoll
            or CenterCommand.ResetLeftRoll or CenterCommand.ResetRightRoll => PoseAxis.Roll,
        CenterCommand.RecenterLeftPitch or CenterCommand.RecenterRightPitch
            or CenterCommand.ResetLeftPitch or CenterCommand.ResetRightPitch => PoseAxis.Pitch,
        CenterCommand.RecenterLeftYaw or CenterCommand.RecenterRightYaw
            or CenterCommand.ResetLeftYaw or CenterCommand.ResetRightYaw => PoseAxis.Yaw,
        _ => PoseAxis.All,
    };
}

sealed class FeedService : IDisposable
{
    AppConfig _config;
    FeedSnapshot _snapshot = new();
    Thread? _thread;
    int _running;
    int _center;
    int _resetHold;

    public FeedService(AppConfig config)
    {
        _config = config;
    }

    public FeedSnapshot Snapshot => Volatile.Read(ref _snapshot);

    public void UpdateConfig(AppConfig config)
    {
        Volatile.Write(ref _config, config);
        Interlocked.Exchange(ref _resetHold, 1);
    }

    public void Center(CenterCommand command)
    {
        if (command == CenterCommand.None)
            return;
        Interlocked.Exchange(ref _center, (int)command);
    }

    public void Start()
    {
        if (Interlocked.Exchange(ref _running, 1) == 1)
            return;
        _thread = new Thread(Loop) { IsBackground = true, Name = "IndexFlightStick" };
        _thread.Start();
    }

    public void Stop()
    {
        if (Interlocked.Exchange(ref _running, 0) == 0)
            return;
        _thread?.Join(TimeSpan.FromSeconds(2));
    }

    public void Dispose() => Stop();

    void Loop()
    {
        var vr = new OpenVrSession();
        var joy = new VJoyDevice();
        var hold = new AxisHold();
        var keys = new KeyboardOutput();
        var previousLeft = false;
        var previousRight = false;
        try
        {
            long next = Stopwatch.GetTimestamp();
            while (Volatile.Read(ref _running) == 1)
            {
                var config = Volatile.Read(ref _config);
                if (Interlocked.Exchange(ref _resetHold, 0) == 1)
                    hold.Clear();
                var center = (CenterCommand)Interlocked.Exchange(ref _center, 0);
                try
                {
                    var frame = vr.Read(config, center);
                    if (frame.Left.Present != previousLeft || frame.Right.Present != previousRight)
                    {
                        Log.Write($"Controllers: left {(frame.Left.Present ? "on" : "off")}, right {(frame.Right.Present ? "on" : "off")}.");
                        previousLeft = frame.Left.Present;
                        previousRight = frame.Right.Present;
                    }

                    var (stick, throttle) = Mapper.Assign(frame.Left, frame.Right, config);
                    var output = Mapper.Map(stick, throttle, config, hold);
                    FaceMap.Apply(output, frame.Left, frame.Right, config.FaceButtons);
                    keys.Update(FaceMap.KeysDown(frame.Left, frame.Right, config.FaceButtons));
                    joy.Ensure(config.VJoyDeviceId);
                    if (joy.Ready)
                        joy.Submit(output);
                    Volatile.Write(ref _snapshot, new FeedSnapshot
                    {
                        SteamVr = frame.Status,
                        VJoy = joy.Status,
                        SteamVrConnected = frame.Connected,
                        VJoyReady = joy.Ready,
                        InputPath = frame.Path,
                        Controllers = frame.Controllers,
                        StickHand = config.StickHand,
                        Left = frame.Left,
                        Right = frame.Right,
                        Output = output,
                    });
                }
                catch (Exception ex)
                {
                    Log.Write("Feed tick failed: " + ex.Message);
                }

                int hz = Math.Clamp(config.PollHz, 20, 250);
                next += Stopwatch.Frequency / hz;
                long remain = next - Stopwatch.GetTimestamp();
                if (remain > 0)
                {
                    int ms = (int)(remain * 1000 / Stopwatch.Frequency);
                    if (ms > 0)
                        Thread.Sleep(ms);
                }
                else
                {
                    next = Stopwatch.GetTimestamp();
                }
            }
        }
        finally
        {
            keys.ReleaseAll();
            joy.Dispose();
            vr.Dispose();
            Log.Write("Stopped.");
        }
    }
}
