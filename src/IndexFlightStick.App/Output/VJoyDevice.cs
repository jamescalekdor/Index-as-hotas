using System.Reflection;
using System.Runtime.InteropServices;

namespace IndexFlightStick;

sealed class VJoyDevice : IDisposable
{
    const uint HidX = 0x30;
    const uint HidY = 0x31;
    const uint HidZ = 0x32;
    const uint HidRx = 0x33;
    const uint HidRy = 0x34;
    const uint HidRz = 0x35;
    const uint HidSl0 = 0x36;
    const uint HidSl1 = 0x37;
    const uint HidWhl = 0x38;

    readonly bool[] _axisPresent = new bool[OutputState.Count];
    readonly int[] _axisMax = new int[OutputState.Count];
    int _buttons;
    int _hats;
    uint _owned;
    bool _acquired;
    string? _dll;
    string _gap = "";

    public string Status { get; private set; } = "vJoy has not been checked yet.";
    public bool Ready { get; private set; }

    public void Ensure(int deviceId)
    {
        deviceId = Math.Clamp(deviceId, 1, 16);
        if (_dll == null && !TryLoad())
            return;
        if (_acquired && _owned == (uint)deviceId)
            return;

        Release();
        try
        {
            if (!VJoyNative.Enabled())
            {
                SetReady(false, "vJoy driver is not installed. In Settings, use Open vJoy installer. Windows will ask you to approve it once; that approval cannot be skipped.");
                return;
            }

            var stat = VJoyNative.Status((uint)deviceId);
            if (stat == VJoyNative.StatMissing)
            {
                SetReady(false, $"vJoy device {deviceId} does not exist. Open Configure vJoy, select device {deviceId}, enable it, then Apply.");
                return;
            }

            if (stat == VJoyNative.StatBusy)
            {
                SetReady(false, $"vJoy device {deviceId} is in use by another program.");
                return;
            }

            if (stat != VJoyNative.StatFree && stat != VJoyNative.StatOwn)
            {
                SetReady(false, $"vJoy device {deviceId} is not available (status {stat}).");
                return;
            }

            if (stat == VJoyNative.StatFree && !VJoyNative.Acquire((uint)deviceId))
            {
                SetReady(false, $"Could not acquire vJoy device {deviceId}.");
                return;
            }

            _owned = (uint)deviceId;
            _acquired = true;
            VJoyNative.Reset(_owned);
            CacheCaps();
            var match = "";
            if (VJoyNative.Match(out var dllVer, out var drvVer) == false)
                match = $" Interface DLL {dllVer:X} does not match driver {drvVer:X}.";
            SetReady(_gap.Length == 0, _gap.Length == 0
                ? $"vJoy device {deviceId} ready.{match}"
                : $"vJoy device {deviceId} is missing controls. {_gap}{match}");
        }
        catch (Exception ex)
        {
            SetReady(false, "vJoy call failed: " + ex.Message);
        }
    }

    void SetReady(bool ready, string status)
    {
        Ready = ready;
        if (status == Status)
            return;
        Status = status;
        Log.Write(status);
    }

    public void Submit(OutputState output)
    {
        if (!_acquired)
            return;
        try
        {
            for (var i = 0; i < OutputState.Count; i++)
            {
                if (!_axisPresent[i])
                    continue;
                int max = _axisMax[i] < 2 ? 32768 : _axisMax[i];
                double unit = Shaping.Clamp(output.Axes[i], 0, 1);
                int value = 1 + (int)Math.Round(unit * (max - 1));
                VJoyNative.SetAxis(Math.Clamp(value, 1, max), _owned, Hid(i));
            }

            int buttons = Math.Min(output.Buttons.Length, _buttons);
            for (var i = 0; i < buttons; i++)
                VJoyNative.SetButton(output.Buttons[i], _owned, (byte)(i + 1));

            if (_hats > 0)
            {
                uint pov = output.HatHundredths < 0 ? uint.MaxValue : (uint)output.HatHundredths;
                VJoyNative.SetPov(pov, _owned, 1);
            }
        }
        catch (Exception ex)
        {
            Log.Write("vJoy update failed: " + ex.Message);
        }
    }

    public void Dispose() => Release();

    void CacheCaps()
    {
        var missing = new List<string>();
        for (var i = 0; i < OutputState.Count; i++)
        {
            uint hid = Hid(i);
            _axisPresent[i] = VJoyNative.AxisExists(_owned, hid);
            _axisMax[i] = 32768;
            if (_axisPresent[i] && VJoyNative.AxisMax(_owned, hid, out var max) && max > 1)
                _axisMax[i] = max;
            if (!_axisPresent[i])
                missing.Add(SourceNames.AxisLetter((VirtualAxis)i));
        }

        _buttons = VJoyNative.ButtonCount(_owned);
        _hats = VJoyNative.HatCount(_owned);
        var parts = new List<string>();
        if (missing.Count > 0)
            parts.Add("Enable axes: " + string.Join(", ", missing) + ".");
        if (_buttons < 16)
            parts.Add($"Buttons are {_buttons}; set them to 16.");
        if (_hats < 1)
            parts.Add("Continuous POV hats are 0; set them to 1.");
        _gap = string.Join(" ", parts);
    }

    bool TryLoad()
    {
        var installed = AppPaths.FindInstalledVJoyDll();
        var beside = Path.Combine(AppContext.BaseDirectory, "vJoyInterface.dll");
        var path = installed ?? (File.Exists(beside) ? beside : null);
        if (path == null)
        {
            Status = "vJoyInterface.dll was not found and the driver is not installed.";
            return false;
        }

        try
        {
            VJoyNative.Bind(path);
            _dll = path;
            Log.Write("Loaded " + path);
            return true;
        }
        catch (Exception ex)
        {
            Status = "Could not load vJoyInterface.dll: " + ex.Message;
            Log.Write(Status);
            return false;
        }
    }

    void Release()
    {
        if (!_acquired)
            return;
        try
        {
            VJoyNative.Release(_owned);
        }
        catch (Exception ex)
        {
            Log.Write("vJoy release failed: " + ex.Message);
        }

        _acquired = false;
        Ready = false;
    }

    static uint Hid(int index) => index switch
    {
        0 => HidX,
        1 => HidY,
        2 => HidZ,
        3 => HidRx,
        4 => HidRy,
        5 => HidRz,
        6 => HidSl0,
        7 => HidSl1,
        _ => HidWhl,
    };

    static class VJoyNative
    {
        public const int StatOwn = 0;
        public const int StatFree = 1;
        public const int StatBusy = 2;
        public const int StatMissing = 3;

        static string? _path;
        static bool _bound;

        public static void Bind(string path)
        {
            _path = path;
            if (_bound)
                return;
            NativeLibrary.SetDllImportResolver(typeof(VJoyNative).Assembly, Resolve);
            _bound = true;
        }

        static IntPtr Resolve(string name, Assembly assembly, DllImportSearchPath? search)
        {
            if (_path != null && name.Contains("vJoyInterface", StringComparison.OrdinalIgnoreCase))
                return NativeLibrary.Load(_path);
            return IntPtr.Zero;
        }

        [DllImport("vJoyInterface.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "vJoyEnabled")]
        public static extern bool Enabled();

        [DllImport("vJoyInterface.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "GetVJDStatus")]
        public static extern int Status(uint id);

        [DllImport("vJoyInterface.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "AcquireVJD")]
        public static extern bool Acquire(uint id);

        [DllImport("vJoyInterface.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "RelinquishVJD")]
        public static extern void Release(uint id);

        [DllImport("vJoyInterface.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "ResetVJD")]
        public static extern bool Reset(uint id);

        [DllImport("vJoyInterface.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "GetVJDAxisExist")]
        public static extern bool AxisExists(uint id, uint axis);

        [DllImport("vJoyInterface.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "GetVJDAxisMax")]
        public static extern bool AxisMax(uint id, uint axis, out int max);

        [DllImport("vJoyInterface.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "GetVJDButtonNumber")]
        public static extern int ButtonCount(uint id);

        [DllImport("vJoyInterface.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "GetVJDContPovNumber")]
        public static extern int HatCount(uint id);

        [DllImport("vJoyInterface.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "SetAxis")]
        public static extern bool SetAxis(int value, uint id, uint axis);

        [DllImport("vJoyInterface.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "SetBtn")]
        public static extern bool SetButton(bool down, uint id, byte button);

        [DllImport("vJoyInterface.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "SetContPov")]
        public static extern bool SetPov(uint value, uint id, byte hat);

        [DllImport("vJoyInterface.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "DriverMatch")]
        public static extern bool Match(out ushort dllVer, out ushort drvVer);
    }
}
