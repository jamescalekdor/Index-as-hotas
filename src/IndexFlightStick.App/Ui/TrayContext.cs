using System.Diagnostics;
using System.Runtime.InteropServices;

namespace IndexFlightStick;

static class IconFactory
{
    public static (Icon Icon, IntPtr Handle) Make(Color color)
    {
        using var bitmap = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            graphics.Clear(Color.Transparent);
            using var brush = new SolidBrush(color);
            graphics.FillEllipse(brush, 1, 1, 30, 30);
            using var pen = new Pen(Color.White, 3);
            graphics.DrawLine(pen, 16, 24, 16, 9);
            graphics.DrawLine(pen, 9, 16, 23, 16);
            graphics.FillEllipse(Brushes.White, 12, 6, 8, 8);
        }

        var handle = bitmap.GetHicon();
        return (Icon.FromHandle(handle), handle);
    }
}

sealed class TrayContext : ApplicationContext
{
    readonly FeedService _feed;
    readonly ConfigStore _store;
    readonly NotifyIcon _icon;
    readonly System.Windows.Forms.Timer _timer;
    readonly (Icon Icon, IntPtr Handle) _gray;
    readonly (Icon Icon, IntPtr Handle) _amber;
    readonly (Icon Icon, IntPtr Handle) _green;
    SettingsForm? _form;
    ButtonTestForm? _buttons;
    Icon? _shown;
    readonly ToolStripMenuItem _recenter;
    readonly ToolStripMenuItem _reset;
    StickHand _menuHand;

    public TrayContext(FeedService feed, ConfigStore store, bool showNow)
    {
        _feed = feed;
        _store = store;
        _gray = IconFactory.Make(Color.FromArgb(96, 104, 114));
        _amber = IconFactory.Make(Color.FromArgb(196, 122, 24));
        _green = IconFactory.Make(Color.FromArgb(28, 138, 72));

        var menu = new ContextMenuStrip();
        menu.Items.Add("Settings", null, (_, _) => ShowSettings());
        menu.Items.Add("Button test", null, (_, _) => ShowButtons());
        var center = new ToolStripMenuItem("Center");
        _recenter = new ToolStripMenuItem("Recenter");
        _reset = new ToolStripMenuItem("Reset");
        center.DropDownItems.Add(_recenter);
        center.DropDownItems.Add(_reset);
        menu.Items.Add(center);
        FillCenter(store.Load().StickHand);
        menu.Items.Add("Start SteamVR", null, (_, _) => SettingsForm.StartSteamVr());
        menu.Items.Add("Game controllers", null, (_, _) => SettingsForm.OpenGameControllers());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());

        _icon = new NotifyIcon
        {
            Icon = _gray.Icon,
            Visible = true,
            Text = "Index Flight Stick",
            ContextMenuStrip = menu,
        };
        _shown = _gray.Icon;
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                ShowSettings();
        };

        _timer = new System.Windows.Forms.Timer { Interval = 400 };
        _timer.Tick += (_, _) => RefreshIcon();
        _timer.Start();
        if (showNow)
            ShowSettings();
    }

    public void ShowButtons()
    {
        if (_buttons == null || _buttons.IsDisposed)
            _buttons = new ButtonTestForm(_feed, _store);
        if (!_buttons.Visible)
            _buttons.Show();
        _buttons.Activate();
    }

    public void ShowSettings()
    {
        if (_form == null || _form.IsDisposed)
            _form = new SettingsForm(_feed, _store);
        if (!_form.Visible)
            _form.Show();
        _form.Activate();
    }

    void FillCenter(StickHand hand)
    {
        _menuHand = hand;
        Fill(_recenter, CenterMenus.Recenter, hand, prefixReset: false);
        Fill(_reset, CenterMenus.Reset, hand, prefixReset: false);
    }

    void Fill(ToolStripMenuItem menu, CenterCommand[] commands, StickHand hand, bool prefixReset)
    {
        menu.DropDownItems.Clear();
        foreach (var command in commands)
        {
            if (!CenterMenus.Visible(command, hand))
                continue;
            var chosen = command;
            menu.DropDownItems.Add(CenterMenus.Label(chosen, hand, prefixReset), null, (_, _) => _feed.Center(chosen));
        }
    }

    void RefreshIcon()
    {
        var snap = _feed.Snapshot;
        if (snap.StickHand != _menuHand)
            FillCenter(snap.StickHand);
        var next = !snap.SteamVrConnected ? _gray : snap.VJoyReady && snap.Output.StickPresent ? _green : _amber;
        if (!ReferenceEquals(_shown, next.Icon))
        {
            _icon.Icon = next.Icon;
            _shown = next.Icon;
        }

        string text = !snap.SteamVrConnected
            ? "Index Flight Stick — start SteamVR"
            : !snap.VJoyReady
                ? "Index Flight Stick — vJoy not ready"
                : snap.Output.StickPresent
                    ? "Index Flight Stick — stick live"
                    : "Index Flight Stick — waiting for controller";
        if (_icon.Text != text)
            _icon.Text = text.Length > 63 ? text[..63] : text;
    }

    protected override void ExitThreadCore()
    {
        _timer.Stop();
        _form?.Shutdown();
        if (_buttons != null && !_buttons.IsDisposed)
            _buttons.Close();
        _icon.Visible = false;
        _icon.Dispose();
        Destroy(_gray);
        Destroy(_amber);
        Destroy(_green);
        _feed.Stop();
        base.ExitThreadCore();
    }

    static void Destroy((Icon Icon, IntPtr Handle) icon)
    {
        icon.Icon.Dispose();
        DestroyIcon(icon.Handle);
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    static extern bool DestroyIcon(IntPtr handle);
}
