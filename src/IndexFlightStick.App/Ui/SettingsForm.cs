using System.Diagnostics;

namespace IndexFlightStick;

sealed class SettingsForm : Form
{
    readonly FeedService _feed;
    readonly ConfigStore _store;
    readonly System.Windows.Forms.Timer _saveTimer;
    readonly System.Windows.Forms.Timer _liveTimer;
    readonly ComboBox[] _axisSource = new ComboBox[OutputState.Count];
    readonly CheckBox[] _axisInvert = new CheckBox[OutputState.Count];
    readonly NumericUpDown[] _axisDead = new NumericUpDown[OutputState.Count];
    readonly NumericUpDown[] _axisCurve = new NumericUpDown[OutputState.Count];
    readonly CheckBox[] _axisUni = new CheckBox[OutputState.Count];
    readonly NumericUpDown[] _axisRange = new NumericUpDown[OutputState.Count];
    readonly NumericUpDown[] _axisMin = new NumericUpDown[OutputState.Count];
    readonly NumericUpDown[] _axisMax = new NumericUpDown[OutputState.Count];
    readonly ComboBox[] _buttonSource = new ComboBox[16];
    readonly AxisMeter[] _meters = new AxisMeter[OutputState.Count];
    readonly Label[] _meterValue = new Label[OutputState.Count];
    readonly Label[] _lamps = new Label[16];
    readonly ComboBox _stickHand = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    readonly ComboBox _hat = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    readonly CheckBox _single = new() { Text = "A lone controller is always the stick", AutoSize = true };
    readonly CheckBox _autoCenter = new() { Text = "Recenter when a controller connects", AutoSize = true };
    readonly CheckBox _holdThrottle = new() { Text = "Hold the last throttle value if that controller disconnects", AutoSize = true };
    readonly NumericUpDown _fallback = Num(0, 100, 50, 1, 0);
    readonly NumericUpDown _grip = Num(0.05m, 1, 0.70m, 0.05m, 2);
    readonly NumericUpDown _device = Num(1, 16, 1, 1, 0);
    readonly NumericUpDown _poll = Num(20, 250, 125, 5, 0);
    readonly Label _steam = new() { AutoSize = true };
    readonly Label _vjoy = new() { AutoSize = true, MaximumSize = new Size(900, 0) };
    readonly Label _hands = new() { AutoSize = true };
    readonly Label _path = new() { AutoSize = true };
    readonly FlowLayoutPanel _recenterRow = new() { AutoSize = true, WrapContents = true, Dock = DockStyle.Top, MaximumSize = new Size(920, 0) };
    readonly FlowLayoutPanel _resetRow = new() { AutoSize = true, WrapContents = true, Dock = DockStyle.Top, MaximumSize = new Size(920, 0) };
    readonly ComboBox[] _faceOutput = new ComboBox[4];
    readonly NumericUpDown[] _faceButton = new NumericUpDown[4];
    readonly ComboBox[] _faceKey = new ComboBox[4];
    readonly TrackBar[] _poseThrow = new TrackBar[3];
    readonly TrackBar[] _poseCurve = new TrackBar[3];
    readonly Label[] _poseThrowValue = new Label[3];
    readonly Label[] _poseCurveValue = new Label[3];
    static readonly ControlSource[] PoseSources = [ControlSource.StickPitch, ControlSource.StickRoll, ControlSource.StickYaw];
    static readonly string[] PoseNames = ["Pitch", "Roll", "Yaw"];
    bool _loading;
    bool _allowClose;
    bool _writingSliders;

    public SettingsForm(FeedService feed, ConfigStore store)
    {
        _feed = feed;
        _store = store;
        Text = "Index Flight Stick";
        Font = new Font("Segoe UI", 9F);
        BackColor = Color.FromArgb(244, 246, 248);
        ClientSize = new Size(980, 700);
        MinimumSize = new Size(860, 560);
        StartPosition = FormStartPosition.CenterScreen;

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(BuildLive());
        tabs.TabPages.Add(BuildAxes());
        tabs.TabPages.Add(BuildButtons());
        tabs.TabPages.Add(BuildDevice());
        Controls.Add(tabs);

        _saveTimer = new System.Windows.Forms.Timer { Interval = 250 };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            Commit();
        };
        _liveTimer = new System.Windows.Forms.Timer { Interval = 50 };
        _liveTimer.Tick += (_, _) => RefreshLive();
        _liveTimer.Start();

        LoadForm(_store.Load());
        Attach();
        RefreshLive();
    }

    public void Shutdown()
    {
        _allowClose = true;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        _liveTimer.Stop();
        _saveTimer.Stop();
        if (!_loading)
            Commit();
        base.OnFormClosing(e);
    }

    TabPage BuildLive()
    {
        var page = new TabPage("Live") { Padding = new Padding(12), AutoScroll = true };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
        };
        layout.Controls.Add(Bold("Status"));
        layout.Controls.Add(_steam);
        layout.Controls.Add(_vjoy);
        layout.Controls.Add(_hands);
        layout.Controls.Add(_path);
        var utilities = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Dock = DockStyle.Top, MaximumSize = new Size(920, 0) };
        utilities.Controls.Add(ActionButton("Start SteamVR", (_, _) => StartSteamVr()));
        utilities.Controls.Add(ActionButton("Game controllers", (_, _) => OpenGameControllers()));
        layout.Controls.Add(new Label
        {
            AutoSize = true,
            MaximumSize = new Size(900, 0),
            Text = "Recenter uses the pose that hand is holding now. Reset puts that axis back to the pose from when the controller started tracking. Right roll, pitch, and yaw are the stick when the right controller is the stick. Left throttle is the left hand's throttle axis. The same names are under Center on the tray menu.",
        });
        layout.Controls.Add(Bold("Recenter"));
        layout.Controls.Add(_recenterRow);
        layout.Controls.Add(Bold("Reset"));
        layout.Controls.Add(_resetRow);
        layout.Controls.Add(utilities);
        layout.Controls.Add(Bold("Axes"));
        for (var i = 0; i < OutputState.Count; i++)
        {
            var row = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 2, 0, 2) };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 240));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
            row.Controls.Add(new Label { Text = SourceNames.AxisLetter((VirtualAxis)i), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            _meters[i] = new AxisMeter { Width = 230, Anchor = AnchorStyles.Left };
            row.Controls.Add(_meters[i], 1, 0);
            _meterValue[i] = new Label { Text = "0.50", AutoSize = true, Anchor = AnchorStyles.Left };
            row.Controls.Add(_meterValue[i], 2, 0);
            layout.Controls.Add(row);
        }

        layout.Controls.Add(Bold("Buttons"));
        var lamps = new FlowLayoutPanel { AutoSize = true, WrapContents = true, MaximumSize = new Size(920, 0) };
        for (var i = 0; i < 16; i++)
        {
            _lamps[i] = new Label
            {
                AutoSize = false,
                Width = 210,
                Height = 24,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 0, 0),
                Margin = new Padding(0, 0, 8, 6),
                BackColor = Color.FromArgb(230, 232, 236),
                Text = (i + 1).ToString(),
            };
            lamps.Controls.Add(_lamps[i]);
        }

        layout.Controls.Add(lamps);
        page.Controls.Add(layout);
        return page;
    }

    TabPage BuildAxes()
    {
        var page = new TabPage("Axes") { Padding = new Padding(12), AutoScroll = true };
        var intro = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(920, 0),
            Text = "Pitch, roll, and yaw each have their own throw and curve. The grid still edits each axis, including throttle. One-way axes use Min and Max degrees: the default throttle is idle when the controller is tipped back and full when it is pushed forward.",
            Margin = new Padding(0, 0, 0, 8),
        };
        var table = new TableLayoutPanel
        {
            ColumnCount = 9,
            RowCount = OutputState.Count + 1,
            AutoSize = true,
            Dock = DockStyle.Top,
        };
        string[] headers = ["Axis", "Source", "Invert", "Deadzone", "Curve", "One way", "Range°", "Min°", "Max°"];
        for (var column = 0; column < headers.Length; column++)
        {
            table.Controls.Add(Bold(headers[column]), column, 0);
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        }

        for (var i = 0; i < OutputState.Count; i++)
        {
            table.Controls.Add(new Label { Text = SourceNames.AxisLetter((VirtualAxis)i), AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 8, 0) }, 0, i + 1);
            _axisSource[i] = SourceCombo<ControlSource>(SourceNames.Axis);
            _axisInvert[i] = new CheckBox { Anchor = AnchorStyles.Left };
            _axisDead[i] = Num(0, 0.5m, 0, 0.01m, 2);
            _axisCurve[i] = Num(0, 1, 0, 0.05m, 2);
            _axisUni[i] = new CheckBox { Anchor = AnchorStyles.Left };
            _axisRange[i] = Num(5, 90, 35, 1, 0);
            _axisMin[i] = Num(-90, 90, 25, 1, 0);
            _axisMax[i] = Num(-90, 90, -25, 1, 0);
            table.Controls.Add(_axisSource[i], 1, i + 1);
            table.Controls.Add(_axisInvert[i], 2, i + 1);
            table.Controls.Add(_axisDead[i], 3, i + 1);
            table.Controls.Add(_axisCurve[i], 4, i + 1);
            table.Controls.Add(_axisUni[i], 5, i + 1);
            table.Controls.Add(_axisRange[i], 6, i + 1);
            table.Controls.Add(_axisMin[i], 7, i + 1);
            table.Controls.Add(_axisMax[i], 8, i + 1);
        }

        intro.Dock = DockStyle.Top;
        var sliders = BuildStickSliders();
        page.Controls.Add(table);
        page.Controls.Add(sliders);
        page.Controls.Add(intro);
        return page;
    }

    Control BuildStickSliders()
    {
        var panel = new TableLayoutPanel
        {
            ColumnCount = 1,
            AutoSize = true,
            Dock = DockStyle.Top,
            MaximumSize = new Size(920, 0),
            Margin = new Padding(0, 4, 0, 12),
        };
        panel.Controls.Add(Note("Throw is degrees from center to full travel. On each curve slider, left is snappier near center and right is slower near center, then snappier toward the stop. Full travel still reaches the end."));
        for (var pose = 0; pose < 3; pose++)
        {
            _poseThrow[pose] = new TrackBar { Minimum = 5, Maximum = 90, Value = 55, TickFrequency = 5, SmallChange = 1, LargeChange = 5 };
            _poseCurve[pose] = new TrackBar { Minimum = 0, Maximum = 100, Value = 80, TickFrequency = 10, SmallChange = 1, LargeChange = 5 };
            _poseThrowValue[pose] = new Label { AutoSize = true, Text = "55°" };
            _poseCurveValue[pose] = new Label { AutoSize = true, Text = "0.80" };
            panel.Controls.Add(SliderTitle(PoseNames[pose] + " throw", _poseThrowValue[pose]));
            panel.Controls.Add(SliderRow(_poseThrow[pose], "Shorter", "Longer"));
            panel.Controls.Add(SliderTitle(PoseNames[pose] + " curve", _poseCurveValue[pose]));
            panel.Controls.Add(SliderRow(_poseCurve[pose], "Snappier near center", "Slower near center"));
        }

        return panel;
    }

    static Control SliderTitle(string title, Label value)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 8, 0, 0) };
        row.Controls.Add(Bold(title));
        value.Margin = new Padding(8, 8, 0, 4);
        row.Controls.Add(value);
        return row;
    }

    static Control SliderRow(TrackBar slider, string left, string right)
    {
        var row = new TableLayoutPanel
        {
            ColumnCount = 3,
            RowCount = 1,
            AutoSize = false,
            Size = new Size(900, 48),
            Dock = DockStyle.Top,
            Margin = new Padding(0),
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 560));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        row.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        slider.Dock = DockStyle.Fill;
        slider.TickStyle = TickStyle.BottomRight;
        row.Controls.Add(EndLabel(left, ContentAlignment.MiddleLeft), 0, 0);
        row.Controls.Add(slider, 1, 0);
        row.Controls.Add(EndLabel(right, ContentAlignment.MiddleRight), 2, 0);
        return row;
    }

    static Label EndLabel(string text, ContentAlignment align) => new()
    {
        Text = text,
        AutoSize = false,
        Dock = DockStyle.Fill,
        TextAlign = align,
    };

    static Label Note(string text) => new()
    {
        Text = text,
        AutoSize = true,
        MaximumSize = new Size(900, 0),
        ForeColor = Color.FromArgb(70, 78, 88),
        Margin = new Padding(0, 0, 0, 4),
    };

    TabPage BuildButtons()
    {
        var page = new TabPage("Buttons") { Padding = new Padding(12), AutoScroll = true };
        var layout = new TableLayoutPanel { ColumnCount = 4, AutoSize = true, Dock = DockStyle.Top };
        for (var i = 0; i < 16; i++)
        {
            int column = i < 8 ? 0 : 2;
            int row = i % 8;
            layout.Controls.Add(new Label { Text = "Button " + (i + 1), AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 8, 0) }, column, row);
            _buttonSource[i] = SourceCombo<ButtonSource>(SourceNames.Button);
            layout.Controls.Add(_buttonSource[i], column + 1, row);
        }

        var face = new TableLayoutPanel { ColumnCount = 4, AutoSize = true, Dock = DockStyle.Top };
        face.Controls.Add(Bold("Controller"), 0, 0);
        face.Controls.Add(Bold("Sends"), 1, 0);
        face.Controls.Add(Bold("Joystick button"), 2, 0);
        face.Controls.Add(Bold("Keyboard key"), 3, 0);
        string[] faceNames = ["Right A", "Right B", "Left A", "Left B"];
        for (var i = 0; i < 4; i++)
        {
            face.Controls.Add(new Label { Text = faceNames[i], AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 12, 0) }, 0, i + 1);
            _faceOutput[i] = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
            _faceOutput[i].Items.AddRange(["Joystick button", "Keyboard key"]);
            _faceButton[i] = Num(1, 16, i switch { 0 => 3, 1 => 4, 2 => 7, _ => 8 }, 1, 0);
            _faceKey[i] = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
            _faceKey[i].Items.AddRange(KeyboardOutput.Names);
            face.Controls.Add(_faceOutput[i], 1, i + 1);
            face.Controls.Add(_faceButton[i], 2, i + 1);
            face.Controls.Add(_faceKey[i], 3, i + 1);
        }

        var faceNote = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(900, 0),
            Dock = DockStyle.Top,
            Padding = new Padding(0, 8, 0, 8),
            Text = "A and B on each controller can press a vJoy button or a keyboard key. The choice is saved with the rest of the mapping.",
        };
        var hatRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 12, 0, 0) };
        hatRow.Controls.Add(new Label { Text = "Point of view hat", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 8, 0) });
        foreach (var source in Enum.GetValues<PovSource>())
            _hat.Items.Add(new Named<PovSource>(source, SourceNames.Hat(source)));
        hatRow.Controls.Add(_hat);
        page.Controls.Add(hatRow);
        page.Controls.Add(layout);
        page.Controls.Add(face);
        page.Controls.Add(faceNote);
        return page;
    }

    TabPage BuildDevice()
    {
        var page = new TabPage("Device") { Padding = new Padding(12) };
        var options = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            WrapContents = false,
        };
        _stickHand.Items.AddRange(["Right controller is the stick", "Left controller is the stick"]);
        options.Controls.Add(Labeled("Stick hand", _stickHand));
        options.Controls.Add(_single);
        options.Controls.Add(_autoCenter);
        options.Controls.Add(_holdThrottle);
        options.Controls.Add(Labeled("Throttle fallback when that hand is absent (%)", _fallback));
        options.Controls.Add(Labeled("Grip click threshold", _grip));
        options.Controls.Add(Labeled("vJoy device number", _device));
        options.Controls.Add(Labeled("Updates per second", _poll));

        var commands = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Dock = DockStyle.Top, Padding = new Padding(0, 8, 0, 8) };
        commands.Controls.Add(ActionButton("Open vJoy installer", (_, _) => OpenInstaller()));
        commands.Controls.Add(ActionButton("Configure vJoy", (_, _) => OpenVJoyConfig()));
        commands.Controls.Add(ActionButton("Reset to defaults", (_, _) => ResetDefaults()));
        commands.Controls.Add(ActionButton("Open config folder", (_, _) => OpenConfigFolder()));
        options.Controls.Add(commands);

        var help = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            Dock = DockStyle.Fill,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = Color.FromArgb(244, 246, 248),
            Text = HelpText(),
        };
        page.Controls.Add(help);
        page.Controls.Add(options);
        return page;
    }

    void Attach()
    {
        _stickHand.SelectedIndexChanged += (_, _) =>
        {
            FillCenterRows(SelectedHand());
            Touch();
        };
        _hat.SelectedIndexChanged += (_, _) => Touch();
        _single.CheckedChanged += (_, _) => Touch();
        _autoCenter.CheckedChanged += (_, _) => Touch();
        _holdThrottle.CheckedChanged += (_, _) => Touch();
        _fallback.ValueChanged += (_, _) => Touch();
        _grip.ValueChanged += (_, _) => Touch();
        _device.ValueChanged += (_, _) => Touch();
        _poll.ValueChanged += (_, _) => Touch();
        for (var i = 0; i < OutputState.Count; i++)
        {
            _axisSource[i].SelectedIndexChanged += (_, _) =>
            {
                Touch();
                if (!_writingSliders)
                    SyncSlidersFromStick();
            };
            _axisInvert[i].CheckedChanged += (_, _) => Touch();
            _axisDead[i].ValueChanged += (_, _) => Touch();
            _axisCurve[i].ValueChanged += (_, _) =>
            {
                Touch();
                if (!_writingSliders)
                    SyncSlidersFromStick();
            };
            _axisUni[i].CheckedChanged += (_, _) => Touch();
            _axisRange[i].ValueChanged += (_, _) =>
            {
                Touch();
                if (!_writingSliders)
                    SyncSlidersFromStick();
            };
            _axisMin[i].ValueChanged += (_, _) => Touch();
            _axisMax[i].ValueChanged += (_, _) => Touch();
        }

        for (var i = 0; i < 16; i++)
            _buttonSource[i].SelectedIndexChanged += (_, _) => Touch();
        for (var i = 0; i < 4; i++)
        {
            int slot = i;
            _faceOutput[i].SelectedIndexChanged += (_, _) =>
            {
                StyleFace(slot);
                Touch();
            };
            _faceButton[i].ValueChanged += (_, _) => Touch();
            _faceKey[i].SelectedIndexChanged += (_, _) => Touch();
        }

        for (var pose = 0; pose < 3; pose++)
        {
            int slot = pose;
            _poseThrow[slot].ValueChanged += (_, _) => ApplyPoseThrow(slot);
            _poseCurve[slot].ValueChanged += (_, _) => ApplyPoseCurve(slot);
        }
    }

    void ApplyPoseThrow(int pose)
    {
        ShowPoseValue(pose);
        if (_loading || _writingSliders)
            return;
        int index = StickAxisIndex(PoseSources[pose]);
        if (index < 0)
            return;
        decimal range = _poseThrow[pose].Value;
        if (_axisRange[index].Value == range)
            return;
        _writingSliders = true;
        try
        {
            _axisRange[index].Value = range;
        }
        finally
        {
            _writingSliders = false;
        }
    }

    void ApplyPoseCurve(int pose)
    {
        ShowPoseValue(pose);
        if (_loading || _writingSliders)
            return;
        int index = StickAxisIndex(PoseSources[pose]);
        if (index < 0)
            return;
        decimal curve = _poseCurve[pose].Value / 100m;
        if (_axisCurve[index].Value == curve)
            return;
        _writingSliders = true;
        try
        {
            _axisCurve[index].Value = curve;
        }
        finally
        {
            _writingSliders = false;
        }
    }

    void SyncSlidersFromStick()
    {
        _writingSliders = true;
        try
        {
            for (var pose = 0; pose < 3; pose++)
            {
                int index = StickAxisIndex(PoseSources[pose]);
                if (index < 0)
                    continue;
                int range = (int)Math.Clamp(_axisRange[index].Value, _poseThrow[pose].Minimum, _poseThrow[pose].Maximum);
                int curve = (int)Math.Clamp(Math.Round(_axisCurve[index].Value * 100m), _poseCurve[pose].Minimum, _poseCurve[pose].Maximum);
                if (_poseThrow[pose].Value != range)
                    _poseThrow[pose].Value = range;
                if (_poseCurve[pose].Value != curve)
                    _poseCurve[pose].Value = curve;
                ShowPoseValue(pose);
            }
        }
        finally
        {
            _writingSliders = false;
        }
    }

    void ShowPoseValue(int pose)
    {
        SetText(_poseThrowValue[pose], _poseThrow[pose].Value + "°");
        SetText(_poseCurveValue[pose], (_poseCurve[pose].Value / 100m).ToString("0.00"));
    }

    int StickAxisIndex(ControlSource source)
    {
        for (var i = 0; i < OutputState.Count; i++)
        {
            if (Read(_axisSource[i], ControlSource.None) == source)
                return i;
        }

        return -1;
    }

    void LoadForm(AppConfig config)
    {
        _loading = true;
        _stickHand.SelectedIndex = config.StickHand == StickHand.Left ? 1 : 0;
        FillCenterRows(config.StickHand);
        _single.Checked = config.SingleControllerIsStick;
        _autoCenter.Checked = config.AutoRecenterOnConnect;
        _holdThrottle.Checked = config.HoldThrottleOnDisconnect;
        _fallback.Value = (decimal)Math.Clamp(config.ThrottleFallback * 100, 0, 100);
        _grip.Value = (decimal)Math.Clamp(config.GripClickThreshold, 0.05, 1);
        _device.Value = Math.Clamp(config.VJoyDeviceId, 1, 16);
        _poll.Value = Math.Clamp(config.PollHz, 20, 250);
        Select(_hat, config.Hat);

        var axes = config.Axes ?? AppConfig.DefaultAxes();
        for (var i = 0; i < OutputState.Count; i++)
        {
            var binding = axes.FirstOrDefault(axis => axis.Axis == (VirtualAxis)i) ?? new AxisBinding { Axis = (VirtualAxis)i };
            Select(_axisSource[i], binding.Source);
            _axisInvert[i].Checked = binding.Invert;
            _axisDead[i].Value = (decimal)Math.Clamp(binding.Deadzone, 0, 0.5);
            _axisCurve[i].Value = (decimal)Math.Clamp(binding.Curve, 0, 1);
            _axisUni[i].Checked = binding.Unipolar;
            _axisRange[i].Value = (decimal)Math.Clamp(binding.RangeDegrees, 5, 90);
            _axisMin[i].Value = (decimal)Math.Clamp(binding.MinDegrees, -90, 90);
            _axisMax[i].Value = (decimal)Math.Clamp(binding.MaxDegrees, -90, 90);
        }

        SyncSlidersFromStick();

        var buttons = config.Buttons ?? AppConfig.DefaultButtons();
        for (var i = 0; i < 16; i++)
        {
            var binding = buttons.FirstOrDefault(button => button.Index == i + 1);
            Select(_buttonSource[i], binding?.Source ?? ButtonSource.None);
        }

        var faces = config.FaceButtons ?? FaceMap.Infer(config.Buttons, config.StickHand);
        for (var i = 0; i < 4; i++)
        {
            var slot = FaceSlot(i);
            var face = faces.FirstOrDefault(item => item.Hand == slot.Hand && item.Button == slot.Button)
                ?? new FaceBinding { Hand = slot.Hand, Button = slot.Button, JoystickButton = i switch { 0 => 3, 1 => 4, 2 => 7, _ => 8 }, Key = "Space" };
            _faceOutput[i].SelectedIndex = face.Output == FaceOutputKind.Keyboard ? 1 : 0;
            _faceButton[i].Value = Math.Clamp(face.JoystickButton, 1, 16);
            SelectKey(_faceKey[i], face.Key);
            StyleFace(i);
        }

        _loading = false;
    }

    AppConfig ReadForm()
    {
        var config = new AppConfig
        {
            StickHand = _stickHand.SelectedIndex == 1 ? StickHand.Left : StickHand.Right,
            SingleControllerIsStick = _single.Checked,
            AutoRecenterOnConnect = _autoCenter.Checked,
            HoldThrottleOnDisconnect = _holdThrottle.Checked,
            ThrottleFallback = (double)_fallback.Value / 100.0,
            GripClickThreshold = (double)_grip.Value,
            VJoyDeviceId = (int)_device.Value,
            PollHz = (int)_poll.Value,
            Hat = Read(_hat, PovSource.StickTrackpad),
            Axes = new List<AxisBinding>(),
            Buttons = new List<ButtonBinding>(),
            FaceButtons = new List<FaceBinding>(),
        };
        for (var i = 0; i < OutputState.Count; i++)
        {
            config.Axes.Add(new AxisBinding
            {
                Axis = (VirtualAxis)i,
                Source = Read(_axisSource[i], ControlSource.None),
                Invert = _axisInvert[i].Checked,
                Deadzone = (double)_axisDead[i].Value,
                Curve = (double)_axisCurve[i].Value,
                Unipolar = _axisUni[i].Checked,
                RangeDegrees = (double)_axisRange[i].Value,
                MinDegrees = (double)_axisMin[i].Value,
                MaxDegrees = (double)_axisMax[i].Value,
            });
        }

        for (var i = 0; i < 16; i++)
            config.Buttons.Add(new ButtonBinding { Index = i + 1, Source = Read(_buttonSource[i], ButtonSource.None) });
        for (var i = 0; i < 4; i++)
        {
            var slot = FaceSlot(i);
            config.FaceButtons.Add(new FaceBinding
            {
                Hand = slot.Hand,
                Button = slot.Button,
                Output = _faceOutput[i].SelectedIndex == 1 ? FaceOutputKind.Keyboard : FaceOutputKind.Joystick,
                JoystickButton = (int)_faceButton[i].Value,
                Key = _faceKey[i].SelectedItem?.ToString() ?? "Space",
            });
        }

        FaceMap.SyncGrid(config);
        return config.Normalize();
    }

    void FillCenterRows(StickHand hand)
    {
        FillCenterRow(_recenterRow, CenterMenus.Recenter, hand);
        FillCenterRow(_resetRow, CenterMenus.Reset, hand);
    }

    void FillCenterRow(FlowLayoutPanel row, CenterCommand[] commands, StickHand hand)
    {
        row.SuspendLayout();
        row.Controls.Clear();
        foreach (var command in commands)
        {
            if (!CenterMenus.Visible(command, hand))
                continue;
            var chosen = command;
            row.Controls.Add(ActionButton(CenterMenus.Label(chosen, hand, prefixReset: false), (_, _) => _feed.Center(chosen)));
        }

        row.ResumeLayout();
    }

    StickHand SelectedHand() => _stickHand.SelectedIndex == 1 ? StickHand.Left : StickHand.Right;

    static (FaceHand Hand, FaceButton Button) FaceSlot(int index) => index switch
    {
        0 => (FaceHand.Right, FaceButton.A),
        1 => (FaceHand.Right, FaceButton.B),
        2 => (FaceHand.Left, FaceButton.A),
        _ => (FaceHand.Left, FaceButton.B),
    };

    static void SelectKey(ComboBox box, string? key)
    {
        string wanted = string.IsNullOrWhiteSpace(key) ? "Space" : key;
        int index = box.FindStringExact(wanted);
        if (index < 0)
        {
            box.Items.Add(wanted);
            index = box.Items.Count - 1;
        }

        box.SelectedIndex = index;
    }

    void StyleFace(int index)
    {
        bool keyboard = _faceOutput[index].SelectedIndex == 1;
        _faceButton[index].Enabled = !keyboard;
        _faceKey[index].Enabled = keyboard;
    }

    void Touch()
    {
        if (_loading)
            return;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    void Commit()
    {
        try
        {
            var config = ReadForm();
            _store.Save(config);
            _feed.UpdateConfig(config);
            _loading = true;
            var buttons = config.Buttons;
            for (var i = 0; i < 16; i++)
            {
                var binding = buttons.FirstOrDefault(button => button.Index == i + 1);
                Select(_buttonSource[i], binding?.Source ?? ButtonSource.None);
            }

            _loading = false;
        }
        catch (Exception ex)
        {
            _loading = false;
            Log.Write("Could not save settings: " + ex.Message);
        }
    }

    void RefreshLive()
    {
        if (!Visible)
            return;
        var snap = _feed.Snapshot;
        var output = snap.Output;
        SetText(_steam, snap.SteamVr);
        SetText(_vjoy, snap.VJoy);
        string hands = output.StickPresent
            ? $"Stick: {output.StickRole} hand, pitch {output.StickPitch:0}°, roll {output.StickRoll:0}°, yaw {output.StickYaw:0}°"
            : "Stick: not connected";
        hands += output.ThrottlePresent
            ? $"    Throttle: {output.ThrottleRole} hand, pitch {output.ThrottlePitch:0}°"
            : "    Throttle: not connected";
        SetText(_hands, hands);
        SetText(_path, $"Input: {snap.InputPath}. Controllers seen: {snap.Controllers}. Hat: {HatMath.Label(output.HatHundredths)}.");
        for (var i = 0; i < OutputState.Count; i++)
        {
            if (Math.Abs(_meters[i].Value - output.Axes[i]) > 0.001 || _meters[i].Unipolar != output.Unipolar[i])
            {
                _meters[i].Value = output.Axes[i];
                _meters[i].Unipolar = output.Unipolar[i];
                _meters[i].Invalidate();
            }

            SetText(_meterValue[i], output.Axes[i].ToString("0.00"));
        }

        for (var i = 0; i < 16; i++)
        {
            string name = _buttonSource[i].SelectedItem?.ToString() ?? "None";
            SetText(_lamps[i], $"{i + 1}  {name}");
            var color = output.Buttons[i] ? Color.FromArgb(186, 222, 176) : Color.FromArgb(230, 232, 236);
            if (_lamps[i].BackColor != color)
                _lamps[i].BackColor = color;
        }
    }

    void ResetDefaults()
    {
        if (MessageBox.Show(this, "Replace the current mapping with the default HOTAS layout?", "Index Flight Stick", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            return;
        LoadForm(AppConfig.CreateDefault());
        Commit();
    }

    static void OpenConfigFolder()
    {
        Directory.CreateDirectory(Log.DirectoryPath);
        Process.Start(new ProcessStartInfo("explorer.exe", Log.DirectoryPath) { UseShellExecute = true });
    }

    public static void StartSteamVr()
    {
        var exe = AppPaths.FindVrStartup();
        if (exe == null)
        {
            MessageBox.Show("SteamVR's vrstartup.exe was not found. Start SteamVR from the Steam library.", "Index Flight Stick");
            return;
        }

        Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
    }

    public static void OpenGameControllers()
        => Process.Start(new ProcessStartInfo("joy.cpl") { UseShellExecute = true });

    static void OpenInstaller()
    {
        var path = AppPaths.FindInstaller();
        if (path == null)
        {
            MessageBox.Show(
                "The installer is not in the redist folder.\n\nDownload " + AppPaths.InstallerName + " from\n" + AppPaths.InstallerUrl
                + "\n\nSHA-256 " + AppPaths.InstallerSha256,
                "Index Flight Stick");
            return;
        }

        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    static void OpenVJoyConfig()
    {
        var exe = AppPaths.FindVJoyConfig();
        if (exe == null)
        {
            MessageBox.Show("Configure vJoy is not installed yet. Run the vJoy installer first.", "Index Flight Stick");
            return;
        }

        Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
    }

    static string HelpText()
    {
        var installer = AppPaths.FindInstaller() ?? ("redist\\" + AppPaths.InstallerName);
        return
            "Install, once:\r\n" +
            "1. Double-click " + installer + "\r\n" +
            "2. If Windows says it protected your PC, click More info, then Run anyway.\r\n" +
            "3. Click Yes on the permission prompt. That approval is required; the driver cannot be installed silently from this app.\r\n" +
            "4. Click Next, keep the default folder, click Install, then Finish.\r\n" +
            "5. Reboot if the installer asks.\r\n\r\n" +
            "Then open Configure vJoy:\r\n" +
            "6. Select device 1.\r\n" +
            "7. Check X, Y, Z, Rx, Ry, Rz, Slider, Dial, and Wheel.\r\n" +
            "8. Set the button count to 16.\r\n" +
            "9. Set continuous POV hats to 1.\r\n" +
            "10. Click Apply.\r\n\r\n" +
            "Start SteamVR, then launch this app. One base station is enough. The Index does not need a second lighthouse, and this app never talks to the base stations itself.\r\n\r\n" +
            "Settings are saved in " + ConfigStore.DefaultPath + "\r\n" +
            "The log is " + Log.FilePath;
    }

    static ComboBox SourceCombo<T>(Func<T, string> label) where T : struct, Enum
    {
        var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
        foreach (var value in Enum.GetValues<T>())
            box.Items.Add(new Named<T>(value, label(value)));
        return box;
    }

    static void Select<T>(ComboBox box, T value)
    {
        for (var i = 0; i < box.Items.Count; i++)
        {
            if (box.Items[i] is Named<T> named && EqualityComparer<T>.Default.Equals(named.Value, value))
            {
                box.SelectedIndex = i;
                return;
            }
        }

        if (box.Items.Count > 0)
            box.SelectedIndex = 0;
    }

    static T Read<T>(ComboBox box, T fallback) => box.SelectedItem is Named<T> named ? named.Value : fallback;

    static NumericUpDown Num(decimal min, decimal max, decimal value, decimal increment, int places) => new()
    {
        Minimum = min,
        Maximum = max,
        DecimalPlaces = places,
        Increment = increment,
        Value = Math.Clamp(value, min, max),
        Width = 72,
        TextAlign = HorizontalAlignment.Right,
    };

    static Label Bold(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Font = new Font("Segoe UI", 9F, FontStyle.Bold),
        Margin = new Padding(0, 8, 8, 4),
    };

    static FlowLayoutPanel Labeled(string text, Control control)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 4, 0, 0) };
        row.Controls.Add(new Label { Text = text, AutoSize = true, Margin = new Padding(0, 6, 8, 0) });
        row.Controls.Add(control);
        return row;
    }

    static Button ActionButton(string text, EventHandler click)
    {
        var button = new Button { Text = text, AutoSize = true, Margin = new Padding(0, 0, 8, 8), Padding = new Padding(8, 2, 8, 2) };
        button.Click += click;
        return button;
    }

    static void SetText(Label label, string text)
    {
        if (label.Text != text)
            label.Text = text;
    }

    sealed class Named<T>
    {
        public Named(T value, string label)
        {
            Value = value;
            Label = label;
        }

        public T Value { get; }
        public string Label { get; }
        public override string ToString() => Label;
    }
}
