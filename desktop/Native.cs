using System.Runtime.InteropServices;

namespace WordwellDesktop;

internal static class Native
{
    internal const int WmHotkey = 0x0312;
    internal const uint Alt = 0x0001, Control = 0x0002, Shift = 0x0004, Win = 0x0008, NoRepeat = 0x4000;
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")]
    internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")]
    internal static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    internal static void SetRedraw(IntPtr hwnd, bool enabled) =>
        SendMessage(hwnd, 0x000B, enabled ? (IntPtr)1 : IntPtr.Zero, IntPtr.Zero);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    internal static void SetCaptionTheme(IntPtr hwnd, bool dark)
    {
        try
        {
            int immersive = dark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, 20, ref immersive, sizeof(int));
            static int ColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);
            int caption = ColorRef(ColorTranslator.FromHtml(dark ? "#111111" : "#F3EEE3"));
            int text = ColorRef(ColorTranslator.FromHtml(dark ? "#F3EEE3" : "#111111"));
            DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));
            DwmSetWindowAttribute(hwnd, 36, ref text, sizeof(int));
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }
}

internal sealed class HotkeyWindow : NativeWindow, IDisposable
{
    public event Action? Pressed;
    private bool registered;
    public int LastError { get; private set; }
    public HotkeyWindow() => CreateHandle(new CreateParams { Caption = "Wordwell Hotkey" });
    public bool Register(bool windowsKey) => Register(new HotkeySpec(Native.Alt | (windowsKey ? Native.Win : Native.Control), Keys.W));
    public bool Register(HotkeySpec spec)
    {
        Unregister();
        registered = Native.RegisterHotKey(Handle, 1,
            spec.Modifiers | Native.NoRepeat, (uint)spec.Key);
        LastError = registered ? 0 : Marshal.GetLastWin32Error();
        return registered;
    }
    public void Unregister()
    {
        if (registered) Native.UnregisterHotKey(Handle, 1);
        registered = false;
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Native.WmHotkey && m.WParam.ToInt32() == 1) Pressed?.Invoke();
        else base.WndProc(ref m);
    }
    public void Dispose() { Unregister(); DestroyHandle(); }
}
