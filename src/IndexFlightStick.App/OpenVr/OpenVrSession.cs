using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Valve.VR;

namespace IndexFlightStick;

sealed class OpenVrSession : IDisposable
{
    readonly NeutralTracker _leftNeutral = new();
    readonly NeutralTracker _rightNeutral = new();
    readonly TrackedDevicePose_t[] _poses = new TrackedDevicePose_t[OpenVR.k_unMaxTrackedDeviceCount];
    HandSample _leftHeld = HandSample.Absent;
    HandSample _rightHeld = HandSample.Absent;
    long _leftTicks;
    long _rightTicks;
    DateTime _nextInit = DateTime.MinValue;
    CVRSystem? _system;
    CVRInput? _input;
    bool _up;
    bool _actionsReady;
    bool _loggedLegacy;
    string _legacySample = "";
    bool _loggedActions;
    bool _loggedActionDetail;
    bool _loggedInactive;
    bool _loggedButtons;
    ulong _legacyPressed;
    DateTime _inactiveSince;
    string _status = "Waiting for SteamVR.";
    ulong _set;
    ulong _leftSource;
    ulong _rightSource;
    ulong _pose;
    ulong _triggerValue;
    ulong _triggerClick;
    ulong _gripValue;
    ulong _gripClick;
    ulong _thumb;
    ulong _thumbClick;
    ulong _pad;
    ulong _padClick;
    ulong _padTouch;
    ulong _a;
    ulong _b;

    public VrFrame Read(AppConfig config, CenterCommand center)
    {
        try
        {
            return ReadCore(config, center);
        }
        catch (Exception ex)
        {
            Log.Write("OpenVR read failed: " + ex.Message);
            Drop();
            _nextInit = DateTime.UtcNow.AddSeconds(2);
            return Disconnected("SteamVR connection failed: " + ex.Message);
        }
    }

    public void Dispose() => Drop();

    VrFrame ReadCore(AppConfig config, CenterCommand center)
    {
        if (!_up && DateTime.UtcNow >= _nextInit)
            TryInit();
        if (!_up || _system == null)
            return Disconnected(_status);

        _system.GetDeviceToAbsoluteTrackingPose(ETrackingUniverseOrigin.TrackingUniverseStanding, 0, _poses);
        int controllers = CountControllers();
        RawHand leftRaw = default;
        RawHand rightRaw = default;
        bool actionsLive = false;
        string path = "tracked pose";

        if (_actionsReady && _input != null)
        {
            // A tray app never has SteamVR input focus. Priority 0 leaves the set inactive
            // (bActive false, axes stuck). The overlay-global band stays active without focus.
            // This vrserver build has no "background" action-set usage; "single" is what it loads.
            var update = _input.UpdateActionState([new VRActiveActionSet_t
            {
                ulActionSet = _set,
                ulRestrictedToDevice = OpenVR.k_ulInvalidInputValueHandle,
                nPriority = OpenVR.k_nActionSetOverlayGlobalPriorityMin,
            }], (uint)Marshal.SizeOf<VRActiveActionSet_t>());
            if (update is EVRInputError.IPCError or EVRInputError.NoSteam)
            {
                Drop();
                _nextInit = DateTime.UtcNow.AddSeconds(1);
                return Disconnected("SteamVR stopped.");
            }

            if (update != EVRInputError.None && !_loggedActionDetail)
            {
                _loggedActionDetail = true;
                Log.Write("UpdateActionState failed: " + update);
            }
            leftRaw = ReadAction(_leftSource, "left");
            rightRaw = ReadAction(_rightSource, "right");
            actionsLive = leftRaw.FromActions || rightRaw.FromActions;
            if (actionsLive)
                path = "SteamVR actions";
        }

        // Orientation always comes from the tracked-device pose. That path already
        // works with one base station. Action data supplies the thumbstick and trigger.
        MergeTracking(ref leftRaw, ref rightRaw);
        if (controllers > 0 && !actionsLive)
        {
            path = "legacy controller state";
            if (_actionsReady)
            {
                if (_inactiveSince == DateTime.MinValue)
                    _inactiveSince = DateTime.UtcNow;
                else if (!_loggedInactive && DateTime.UtcNow - _inactiveSince > TimeSpan.FromSeconds(1))
                {
                    _loggedInactive = true;
                    LogInactive();
                }
            }

            if (!_loggedLegacy && _legacySample.Length > 0)
            {
                _loggedLegacy = true;
                Log.Write("Legacy controller packet: " + _legacySample);
            }
        }
        else
        {
            _inactiveSince = DateTime.MinValue;
            if (actionsLive && !_loggedActions)
            {
                _loggedActions = true;
                Log.Write($"SteamVR actions are live. Left thumb ({leftRaw.ThumbX:0.00},{leftRaw.ThumbY:0.00}) trigger {leftRaw.Trigger:0.00}; right thumb ({rightRaw.ThumbX:0.00},{rightRaw.ThumbY:0.00}) trigger {rightRaw.Trigger:0.00}. Stick thumbstick feeds Rx and Ry. Throttle trigger feeds Dial.");
            }
        }

        bool analogLive = leftRaw.ThumbActive || rightRaw.ThumbActive || leftRaw.TriggerActive || rightRaw.TriggerActive;
        if (!_loggedButtons && controllers > 0 && (analogLive || _inactiveSince != DateTime.MinValue && DateTime.UtcNow - _inactiveSince > TimeSpan.FromSeconds(2)))
        {
            _loggedButtons = true;
            Log.Write($"Button actions: analog {analogLive}; right A {rightRaw.AActive}/{rightRaw.A}, B {rightRaw.BActive}/{rightRaw.B}, triggerClick {rightRaw.TriggerClickActive}/{rightRaw.TriggerClick}, thumb {rightRaw.StickClickActive}/{rightRaw.StickClick}, pull {rightRaw.Trigger:0.00}; left A {leftRaw.AActive}/{leftRaw.A}, B {leftRaw.BActive}/{leftRaw.B}, triggerClick {leftRaw.TriggerClickActive}/{leftRaw.TriggerClick}, pull {leftRaw.Trigger:0.00}. Legacy pressed 0x{_legacyPressed:X}.");
        }

        var left = Stabilize(Finish(leftRaw, _leftNeutral, config, CenterFor(center, isLeft: true)), ref _leftHeld, ref _leftTicks);
        var right = Stabilize(Finish(rightRaw, _rightNeutral, config, CenterFor(center, isLeft: false)), ref _rightHeld, ref _rightTicks);
        string status = controllers == 0
            ? "SteamVR connected. No Index controller yet."
            : $"SteamVR connected. {controllers} controller{(controllers == 1 ? "" : "s")}.";
        return new VrFrame(true, status, path, controllers, left, right);
    }

    void TryInit()
    {
        _nextInit = DateTime.UtcNow.AddSeconds(2);
        var dll = Path.Combine(AppContext.BaseDirectory, "openvr_api.dll");
        if (!File.Exists(dll))
        {
            SetStatus("openvr_api.dll is missing next to IndexFlightStick.exe.");
            return;
        }

        EVRInitError error = EVRInitError.None;
        try
        {
            // Background does not start SteamVR and does not take the headset from a game.
            _system = OpenVR.Init(ref error, EVRApplicationType.VRApplication_Background);
        }
        catch (Exception ex)
        {
            SetStatus("Could not load OpenVR: " + ex.Message);
            return;
        }

        if (error != EVRInitError.None || _system == null)
        {
            string why = error.ToString();
            try
            {
                var text = OpenVR.GetStringForHmdError(error);
                if (!string.IsNullOrWhiteSpace(text))
                    why = text;
            }
            catch
            {
                // The numeric error is enough.
            }

            SetStatus("SteamVR is not running (" + why + "). Start SteamVR. One base station is enough; this app uses the pose SteamVR already computed.");
            return;
        }

        _up = true;
        Log.Write("Connected to SteamVR.");
        try
        {
            _input = OpenVR.Input;
        }
        catch (Exception ex)
        {
            Log.Write("IVRInput unavailable: " + ex.Message);
            _input = null;
        }

        // Registering the process is what makes SteamVR treat the manifest as this app's
        // input. A system.generated process loads the file and still leaves the set inactive.
        RegisterApp();
        _actionsReady = _input != null && LoadManifest();
        SetStatus("SteamVR connected.");
    }

    void RegisterApp()
    {
        try
        {
            var apps = OpenVR.Applications;
            if (apps == null)
                return;
            string exe = Environment.ProcessPath ?? "";
            string dir = Path.Combine(AppContext.BaseDirectory, "assets");
            Directory.CreateDirectory(dir);
            string actions = Path.Combine(dir, "actions.json");
            string manifest = Path.Combine(dir, "app.vrmanifest");
            string body =
                "{\n  \"applications\": [\n    {\n" +
                "      \"app_key\": \"index.flight.stick\",\n" +
                "      \"launch_type\": \"binary\",\n" +
                "      \"binary_path_windows\": " + System.Text.Json.JsonSerializer.Serialize(exe) + ",\n" +
                "      \"is_dashboard_overlay\": false,\n" +
                "      \"action_manifest_path\": " + System.Text.Json.JsonSerializer.Serialize(actions) + "\n" +
                "    }\n  ]\n}\n";
            File.WriteAllText(manifest, body);
            var added = apps.AddApplicationManifest(manifest, true);
            var identified = apps.IdentifyApplication((uint)Environment.ProcessId, "index.flight.stick");
            Log.Write($"SteamVR app key index.flight.stick: manifest {added}, identify {identified}.");
        }
        catch (Exception ex)
        {
            Log.Write("SteamVR app manifest: " + ex.Message);
        }
    }

    bool LoadManifest()
    {
        if (_input == null)
            return false;
        var manifest = Path.Combine(AppContext.BaseDirectory, "assets", "actions.json");
        if (!File.Exists(manifest))
        {
            Log.Write("Missing action manifest: " + manifest);
            return false;
        }

        var manifestError = _input.SetActionManifestPath(manifest);
        if (manifestError != EVRInputError.None)
        {
            Log.Write("SetActionManifestPath failed: " + manifestError);
            return false;
        }

        bool ok = Handle("/actions/flight", ref _set, set: true)
            && Handle("/user/hand/left", ref _leftSource, source: true)
            && Handle("/user/hand/right", ref _rightSource, source: true)
            && Handle("/actions/flight/in/Pose", ref _pose)
            && Handle("/actions/flight/in/TriggerValue", ref _triggerValue)
            && Handle("/actions/flight/in/TriggerClick", ref _triggerClick)
            && Handle("/actions/flight/in/GripValue", ref _gripValue)
            && Handle("/actions/flight/in/GripClick", ref _gripClick)
            && Handle("/actions/flight/in/Thumbstick", ref _thumb)
            && Handle("/actions/flight/in/ThumbstickClick", ref _thumbClick)
            && Handle("/actions/flight/in/Trackpad", ref _pad)
            && Handle("/actions/flight/in/TrackpadClick", ref _padClick)
            && Handle("/actions/flight/in/TrackpadTouch", ref _padTouch)
            && Handle("/actions/flight/in/A", ref _a)
            && Handle("/actions/flight/in/B", ref _b);
        if (ok)
            Log.Write("SteamVR action manifest loaded.");
        return ok;
    }

    bool Handle(string name, ref ulong handle, bool set = false, bool source = false)
    {
        if (_input == null)
            return false;
        var error = set
            ? _input.GetActionSetHandle(name, ref handle)
            : source
                ? _input.GetInputSourceHandle(name, ref handle)
                : _input.GetActionHandle(name, ref handle);
        if (error == EVRInputError.None)
            return true;
        Log.Write($"{name} failed: {error}");
        return false;
    }

    RawHand ReadAction(ulong source, string role)
    {
        if (_input == null)
            return default;
        var pose = default(InputPoseActionData_t);
        var poseError = _input.GetPoseActionDataRelativeToNow(
            _pose,
            ETrackingUniverseOrigin.TrackingUniverseStanding,
            0,
            ref pose,
            (uint)Marshal.SizeOf<InputPoseActionData_t>(),
            source);
        var trigger = Analog(_triggerValue, source);
        var grip = Analog(_gripValue, source);
        var thumb = Analog(_thumb, source);
        var pad = Analog(_pad, source);
        var triggerClick = Digital(_triggerClick, source);
        var gripClick = Digital(_gripClick, source);
        var thumbClick = Digital(_thumbClick, source);
        var padClick = Digital(_padClick, source);
        var padTouch = Digital(_padTouch, source);
        var a = Digital(_a, source);
        var b = Digital(_b, source);
        bool poseActive = poseError == EVRInputError.None && pose.bActive && pose.pose.bDeviceIsConnected;
        bool analog = trigger.Active || grip.Active || thumb.Active || pad.Active;
        bool buttons = triggerClick.Active || thumbClick.Active || padClick.Active || padTouch.Active || a.Active || b.Active;
        if (!poseActive && !analog && !buttons)
            return default;

        return new RawHand
        {
            Present = true,
            FromActions = analog || buttons,
            AnalogFromActions = thumb.Active || trigger.Active,
            PoseValid = poseActive && OrientationOk(pose.pose),
            Quat = poseActive ? QuatFrom(pose.pose.mDeviceToAbsoluteTracking) : StickMath.Quat.Identity,
            Role = role,
            Trigger = trigger.X,
            TriggerActive = trigger.Active,
            TriggerClick = triggerClick.Down,
            TriggerClickActive = triggerClick.Active,
            Grip = grip.X,
            GripClick = gripClick.Down,
            ThumbX = thumb.X,
            ThumbY = thumb.Y,
            ThumbActive = thumb.Active,
            TrackpadX = pad.X,
            TrackpadY = pad.Y,
            PadActive = pad.Active,
            TrackpadTouch = padTouch.Down,
            TrackpadTouchActive = padTouch.Active,
            TrackpadClick = padClick.Down,
            TrackpadClickActive = padClick.Active,
            StickClick = thumbClick.Down,
            StickClickActive = thumbClick.Active,
            A = a.Down,
            AActive = a.Active,
            B = b.Down,
            BActive = b.Active,
        };
    }

    void LogInactive()
    {
        if (_input == null)
            return;
        var data = default(InputAnalogActionData_t);
        var error = _input.GetAnalogActionData(_thumb, ref data, (uint)Marshal.SizeOf<InputAnalogActionData_t>(), OpenVR.k_ulInvalidInputValueHandle);
        bool dashboard = false;
        bool focus = false;
        try
        {
            dashboard = OpenVR.Overlay.IsDashboardVisible();
        }
        catch
        {
            // Overlay interface is optional for a background app.
        }

        try
        {
            focus = _system != null && _system.IsInputAvailable();
        }
        catch
        {
            // Focus is only a hint. The action set is what feeds the axes.
        }

        Log.Write($"Thumbstick action is not active (error {error}, bActive {data.bActive}, x {data.x:0.00}, y {data.y:0.00}). Input focus {focus}. Dashboard visible {dashboard}. Rx, Ry, and Dial stay put until this action set is active.");
    }

    (bool Active, float X, float Y) Analog(ulong action, ulong source)
    {
        if (_input == null)
            return default;
        var data = default(InputAnalogActionData_t);
        var error = _input.GetAnalogActionData(action, ref data, (uint)Marshal.SizeOf<InputAnalogActionData_t>(), source);
        if (error != EVRInputError.None || !data.bActive)
            return default;
        return (true, data.x, data.y);
    }

    (bool Active, bool Down) Digital(ulong action, ulong source)
    {
        if (_input == null)
            return default;
        var data = default(InputDigitalActionData_t);
        var error = _input.GetDigitalActionData(action, ref data, (uint)Marshal.SizeOf<InputDigitalActionData_t>(), source);
        if (error != EVRInputError.None || !data.bActive)
            return default;
        return (true, data.bState);
    }

    void MergeTracking(ref RawHand left, ref RawHand right)
    {
        if (_system == null)
            return;

        for (uint i = 0; i < _poses.Length; i++)
        {
            if (_system.GetTrackedDeviceClass(i) != ETrackedDeviceClass.Controller)
                continue;
            if (!_poses[i].bDeviceIsConnected || !IsIndex(i))
                continue;

            var role = _system.GetControllerRoleForTrackedDeviceIndex(i);
            bool useLeft = role == ETrackedControllerRole.LeftHand
                || (role != ETrackedControllerRole.RightHand && right.Present && !left.Present);
            var tracked = new RawHand
            {
                Present = true,
                Role = useLeft ? "left" : "right",
                PoseValid = OrientationOk(_poses[i]),
                Quat = QuatFrom(_poses[i].mDeviceToAbsoluteTracking),
            };
            // Analog actions stay live while the thumbstick rests, which used to throw away
            // the legacy button packet. Copy that packet every frame and use a button from it
            // only when the matching action is not active.
            ApplyLegacyState(ref tracked, i, buttons: true);
            if (useLeft)
                Combine(ref left, tracked);
            else
                Combine(ref right, tracked);
        }
    }

    static void Combine(ref RawHand slot, RawHand tracked)
    {
        if (!slot.FromActions)
        {
            slot = tracked;
            return;
        }

        slot.Present = true;
        if (string.IsNullOrEmpty(slot.Role))
            slot.Role = tracked.Role;
        if (tracked.PoseValid)
        {
            slot.PoseValid = true;
            slot.Quat = tracked.Quat;
        }

        if (!slot.ThumbActive)
        {
            slot.ThumbX = tracked.ThumbX;
            slot.ThumbY = tracked.ThumbY;
        }

        if (!slot.TriggerActive)
            slot.Trigger = tracked.Trigger;
        if (!slot.PadActive)
        {
            slot.TrackpadX = tracked.TrackpadX;
            slot.TrackpadY = tracked.TrackpadY;
        }

        if (!slot.AActive)
            slot.A = tracked.A;
        if (!slot.BActive)
            slot.B = tracked.B;
        if (!slot.TriggerClickActive)
            slot.TriggerClick = tracked.TriggerClick;
        if (!slot.StickClickActive)
            slot.StickClick = tracked.StickClick;
        if (!slot.TrackpadClickActive)
            slot.TrackpadClick = tracked.TrackpadClick;
        if (!slot.TrackpadTouchActive)
            slot.TrackpadTouch = tracked.TrackpadTouch;
    }

    void ApplyLegacyState(ref RawHand hand, uint device, bool buttons)
    {
        if (_system == null)
            return;
        var state = default(VRControllerState_t);
        bool gotState = _system.GetControllerState(device, ref state, (uint)Marshal.SizeOf<VRControllerState_t>());
        // Idle controllers report no packet. Keep polling; the next touch fills the axes.
        if (!gotState && state.unPacketNum == 0 && state.ulButtonPressed == 0 && state.ulButtonTouched == 0
            && state.rAxis0.x == 0 && state.rAxis0.y == 0 && state.rAxis1.x == 0 && state.rAxis2.x == 0)
            return;

        // Legacy Index state shares axis 0 between the thumbstick and the trackpad.
        // Touch on button 32 means the shared axis is the trackpad. A (button 2) is also the old grip bit.
        bool padTouch = Bit(state.ulButtonTouched, 32);
        bool padPress = Bit(state.ulButtonPressed, 32);
        if (buttons)
        {
            hand.TriggerClick = Bit(state.ulButtonPressed, 33);
            hand.TrackpadTouch = padTouch;
            hand.TrackpadClick = padPress && padTouch;
            hand.StickClick = Bit(state.ulButtonPressed, 35) || (padPress && !padTouch);
            hand.A = Bit(state.ulButtonPressed, 2);
            hand.B = Bit(state.ulButtonPressed, 1);
        }

        bool gotThumb = false;
        bool gotTrigger = false;
        bool gotPad = false;
        for (int axis = 0; axis < 5; axis++)
        {
            var propError = ETrackedPropertyError.TrackedProp_Success;
            int type = _system.GetInt32TrackedDeviceProperty(
                device,
                (ETrackedDeviceProperty)((int)ETrackedDeviceProperty.Prop_Axis0Type_Int32 + axis),
                ref propError);
            if (propError != ETrackedPropertyError.TrackedProp_Success)
                continue;
            var value = AxisValue(state, axis);
            if (type == (int)EVRControllerAxisType.k_eControllerAxis_Joystick)
            {
                hand.ThumbX = value.x;
                hand.ThumbY = value.y;
                gotThumb = true;
            }
            else if (type == (int)EVRControllerAxisType.k_eControllerAxis_Trigger)
            {
                hand.Trigger = value.x;
                gotTrigger = true;
            }
            else if (type == (int)EVRControllerAxisType.k_eControllerAxis_TrackPad)
            {
                hand.TrackpadX = value.x;
                hand.TrackpadY = value.y;
                gotPad = true;
            }
        }

        if (!gotThumb)
        {
            hand.ThumbX = padTouch ? 0 : state.rAxis0.x;
            hand.ThumbY = padTouch ? 0 : state.rAxis0.y;
        }

        if (!gotTrigger)
            hand.Trigger = state.rAxis1.x;
        if (!gotPad && padTouch)
        {
            hand.TrackpadX = state.rAxis0.x;
            hand.TrackpadY = state.rAxis0.y;
        }

        _legacyPressed |= state.ulButtonPressed;
        if (_legacySample.Length == 0)
        {
            _legacySample = $"stick/pad ({state.rAxis0.x:0.00},{state.rAxis0.y:0.00}) trigger {state.rAxis1.x:0.00} axis2 ({state.rAxis2.x:0.00},{state.rAxis2.y:0.00}) pressed 0x{state.ulButtonPressed:X} touched 0x{state.ulButtonTouched:X} types {AxisType(device, 0)}/{AxisType(device, 1)}/{AxisType(device, 2)}";
        }
    }

    int AxisType(uint device, int axis)
    {
        if (_system == null)
            return -1;
        var propError = ETrackedPropertyError.TrackedProp_Success;
        int type = _system.GetInt32TrackedDeviceProperty(
            device,
            (ETrackedDeviceProperty)((int)ETrackedDeviceProperty.Prop_Axis0Type_Int32 + axis),
            ref propError);
        return propError == ETrackedPropertyError.TrackedProp_Success ? type : -1;
    }

    static VRControllerAxis_t AxisValue(VRControllerState_t state, int axis) => axis switch
    {
        0 => state.rAxis0,
        1 => state.rAxis1,
        2 => state.rAxis2,
        3 => state.rAxis3,
        _ => state.rAxis4,
    };

    static bool StickIsRight(RawHand left, RawHand right, AppConfig config)
    {
        bool rightIsStick = config.StickHand != StickHand.Left;
        if (!config.SingleControllerIsStick)
            return rightIsStick;
        bool preferred = rightIsStick ? right.Present : left.Present;
        bool other = rightIsStick ? left.Present : right.Present;
        if (!preferred && other)
            return !rightIsStick;
        return rightIsStick;
    }

    static (CenterKind Kind, PoseAxis Axis) CenterFor(CenterCommand command, bool isLeft)
    {
        if (command == CenterCommand.None || CenterMenus.IsLeft(command) != isLeft)
            return (CenterKind.None, PoseAxis.All);
        return (CenterMenus.IsReset(command) ? CenterKind.Reset : CenterKind.Recenter, CenterMenus.Axis(command));
    }

    int CountControllers()
    {
        if (_system == null)
            return 0;
        _system.GetDeviceToAbsoluteTrackingPose(ETrackingUniverseOrigin.TrackingUniverseStanding, 0, _poses);
        int count = 0;
        for (uint i = 0; i < _poses.Length; i++)
        {
            if (_system.GetTrackedDeviceClass(i) != ETrackedDeviceClass.Controller)
                continue;
            if (_poses[i].bDeviceIsConnected && IsIndex(i))
                count++;
        }

        return count;
    }

    bool IsIndex(uint index)
    {
        if (_system == null)
            return false;
        var buffer = new StringBuilder(128);
        var error = ETrackedPropertyError.TrackedProp_Success;
        _system.GetStringTrackedDeviceProperty(index, ETrackedDeviceProperty.Prop_ControllerType_String, buffer, 128, ref error);
        if (error != ETrackedPropertyError.TrackedProp_Success)
            return true;
        var type = buffer.ToString().ToLowerInvariant();
        if (type.Length == 0)
            return true;
        return type.Contains("knuckles") || type.Contains("index");
    }

    static HandSample Finish(RawHand raw, NeutralTracker tracker, AppConfig config, (CenterKind Kind, PoseAxis Axis) center)
    {
        if (!raw.Present)
        {
            if (center.Kind == CenterKind.Reset)
            {
                if (center.Axis == PoseAxis.All)
                    tracker.ResetToDefault();
                else
                    tracker.ResetAxis(center.Axis);
            }

            tracker.Observe(false, false, StickMath.Quat.Identity);
            return HandSample.Absent;
        }

        var angles = tracker.Observe(true, raw.PoseValid, raw.Quat);
        if (center.Kind == CenterKind.Recenter && raw.PoseValid)
        {
            if (center.Axis == PoseAxis.All)
                tracker.Recenter();
            else
                tracker.RecenterAxis(center.Axis);
            angles = tracker.Observe(true, true, raw.Quat);
        }
        else if (center.Kind == CenterKind.Reset)
        {
            if (center.Axis == PoseAxis.All)
                tracker.ResetToDefault();
            else
                tracker.ResetAxis(center.Axis);
            angles = tracker.Observe(true, raw.PoseValid, raw.Quat);
        }

        double trigger = Shaping.Clamp(raw.Trigger, 0, 1);
        double grip = Shaping.Clamp(raw.Grip, 0, 1);
        return new HandSample
        {
            Present = true,
            PoseValid = raw.PoseValid,
            Role = raw.Role,
            PitchUpDeg = angles.PitchUpDeg,
            YawRightDeg = angles.YawRightDeg,
            RollRightDeg = angles.RollRightDeg,
            ThumbX = Shaping.Clamp(raw.ThumbX, -1, 1),
            ThumbY = Shaping.Clamp(raw.ThumbY, -1, 1),
            Trigger = trigger,
            Grip = grip,
            TrackpadX = Shaping.Clamp(raw.TrackpadX, -1, 1),
            TrackpadY = Shaping.Clamp(raw.TrackpadY, -1, 1),
            TrackpadTouch = raw.TrackpadTouch,
            TriggerClick = raw.TriggerClick,
            TriggerPressed = TriggerButton.Pressed(trigger, raw.TriggerClick),
            GripPressed = raw.GripClick || grip >= config.GripClickThreshold,
            A = raw.A,
            B = raw.B,
            StickClick = raw.StickClick,
            TrackpadClick = raw.TrackpadClick,
        };
    }

    static HandSample Stabilize(HandSample fresh, ref HandSample held, ref long ticks)
    {
        if (!fresh.Present)
        {
            held = HandSample.Absent;
            return fresh;
        }

        if (fresh.PoseValid)
        {
            held = fresh;
            ticks = Stopwatch.GetTimestamp();
            return fresh;
        }

        if (held.Present && held.PoseValid)
        {
            double age = (Stopwatch.GetTimestamp() - ticks) / (double)Stopwatch.Frequency;
            if (age < 0.25)
            {
                return fresh with
                {
                    PoseValid = true,
                    PitchUpDeg = held.PitchUpDeg,
                    YawRightDeg = held.YawRightDeg,
                    RollRightDeg = held.RollRightDeg,
                };
            }
        }

        return fresh;
    }

    static bool OrientationOk(TrackedDevicePose_t pose)
    {
        if (!pose.bDeviceIsConnected)
            return false;
        var m = pose.mDeviceToAbsoluteTracking;
        double c0 = m.m0 * m.m0 + m.m4 * m.m4 + m.m8 * m.m8;
        double c1 = m.m1 * m.m1 + m.m5 * m.m5 + m.m9 * m.m9;
        double c2 = m.m2 * m.m2 + m.m6 * m.m6 + m.m10 * m.m10;
        if (c0 < 0.25 || c1 < 0.25 || c2 < 0.25)
            return false;
        if (pose.bPoseIsValid)
            return true;
        return pose.eTrackingResult is ETrackingResult.Running_OK
            or ETrackingResult.Running_OutOfRange
            or ETrackingResult.Fallback_RotationOnly;
    }

    static StickMath.Quat QuatFrom(HmdMatrix34_t m)
        => StickMath.Quat.FromOpenVr(m.m0, m.m1, m.m2, m.m4, m.m5, m.m6, m.m8, m.m9, m.m10);

    static bool Bit(ulong mask, int id) => (mask & (1UL << id)) != 0;

    void Drop()
    {
        if (!_up && _system == null)
            return;
        try
        {
            OpenVR.Shutdown();
        }
        catch (Exception ex)
        {
            Log.Write("OpenVR shutdown: " + ex.Message);
        }

        _up = false;
        _system = null;
        _input = null;
        _actionsReady = false;
        _loggedLegacy = false;
        _legacySample = "";
        _loggedActions = false;
        _loggedActionDetail = false;
        _loggedInactive = false;
        _loggedButtons = false;
        _legacyPressed = 0;
        _inactiveSince = DateTime.MinValue;
    }

    void SetStatus(string status)
    {
        if (status == _status)
            return;
        _status = status;
        Log.Write(status);
    }

    VrFrame Disconnected(string status)
    {
        SetStatus(status);
        _leftNeutral.Observe(false, false, StickMath.Quat.Identity);
        _rightNeutral.Observe(false, false, StickMath.Quat.Identity);
        return new VrFrame(false, status, "not connected", 0, HandSample.Absent, HandSample.Absent);
    }

    struct RawHand
    {
        public bool Present;
        public bool FromActions;
        public bool AnalogFromActions;
        public bool PoseValid;
        public StickMath.Quat Quat;
        public string Role;
        public float Trigger;
        public float Grip;
        public float ThumbX;
        public float ThumbY;
        public float TrackpadX;
        public float TrackpadY;
        public bool TrackpadTouch;
        public bool TrackpadTouchActive;
        public bool TrackpadClick;
        public bool TrackpadClickActive;
        public bool TriggerClick;
        public bool TriggerClickActive;
        public bool TriggerActive;
        public bool ThumbActive;
        public bool PadActive;
        public bool GripClick;
        public bool StickClick;
        public bool StickClickActive;
        public bool A;
        public bool AActive;
        public bool B;
        public bool BActive;
    }

    enum CenterKind
    {
        None,
        Recenter,
        Reset,
    }
}

sealed record VrFrame(
    bool Connected,
    string Status,
    string Path,
    int Controllers,
    HandSample Left,
    HandSample Right);
