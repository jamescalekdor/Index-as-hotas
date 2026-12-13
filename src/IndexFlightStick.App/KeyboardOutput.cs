using System.Runtime.InteropServices;

namespace IndexFlightStick;

sealed class KeyboardOutput
{
    readonly HashSet<string> _held = new(StringComparer.OrdinalIgnoreCase);

    public static readonly string[] Names =
    [
        "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M",
        "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z",
        "0", "1", "2", "3", "4", "5", "6", "7", "8", "9",
        "Space", "Enter", "Tab", "Escape",
        "LeftShift", "RightShift", "LeftControl", "RightControl", "LeftAlt", "RightAlt",
        "Up", "Down", "Left", "Right",
        "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12",
    ];

    public void Update(IReadOnlyList<string> down)
    {
        var want = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in down)
        {
            if (VirtualKey(key) != 0)
                want.Add(key);
        }

        foreach (var key in _held.ToArray())
        {
            if (want.Contains(key))
                continue;
            Tap(key, up: true);
            _held.Remove(key);
        }

        foreach (var key in want)
        {
            if (!_held.Add(key))
                continue;
            Tap(key, up: false);
        }
    }

    public void ReleaseAll()
    {
        foreach (var key in _held)
            Tap(key, up: true);
        _held.Clear();
    }

    static void Tap(string name, bool up)
    {
        ushort vk = VirtualKey(name);
        if (vk == 0)
            return;
        var input = new INPUT
        {
            type = 1,
            u = new INPUTUNION
            {
                ki = new KEYBDINPUT
                {
                    wVk = vk,
                    dwFlags = up ? 0x0002u : 0,
                },
            },
        };
        if (SendInput(1, [input], Marshal.SizeOf<INPUT>()) == 0)
            Log.Write("Keyboard press failed for " + name + ".");
    }

    public static ushort VirtualKey(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return 0;
        if (name.Length == 1)
        {
            char c = char.ToUpperInvariant(name[0]);
            if (c is >= 'A' and <= 'Z')
                return (ushort)c;
            if (c is >= '0' and <= '9')
                return (ushort)c;
        }

        return name.ToUpperInvariant() switch
        {
            "SPACE" => 0x20,
            "ENTER" => 0x0D,
            "TAB" => 0x09,
            "ESCAPE" => 0x1B,
            "LEFTSHIFT" => 0xA0,
            "RIGHTSHIFT" => 0xA1,
            "LEFTCONTROL" => 0xA2,
            "RIGHTCONTROL" => 0xA3,
            "LEFTALT" => 0xA4,
            "RIGHTALT" => 0xA5,
            "UP" => 0x26,
            "DOWN" => 0x28,
            "LEFT" => 0x25,
            "RIGHT" => 0x27,
            "F1" => 0x70,
            "F2" => 0x71,
            "F3" => 0x72,
            "F4" => 0x73,
            "F5" => 0x74,
            "F6" => 0x75,
            "F7" => 0x76,
            "F8" => 0x77,
            "F9" => 0x78,
            "F10" => 0x79,
            "F11" => 0x7A,
            "F12" => 0x7B,
            _ => 0,
        };
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern uint SendInput(uint count, INPUT[] inputs, int size);

    [StructLayout(LayoutKind.Sequential)]
    struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public nint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public nint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Explicit)]
    struct INPUTUNION
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct INPUT
    {
        public uint type;
        public INPUTUNION u;
    }
}
