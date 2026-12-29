using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Microsoft.Win32;

namespace WordwellDesktop;

internal static class Program
{
    #if STORE_PACKAGE
    private const string ActivationEvent = @"Local\WordwellStoreActivate";
    internal static EventWaitHandle? ActivationSignal { get; private set; }
    #endif
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args.Length == 2 && args[0] is "--store-preview" or "--store-preview-dark")
        {
            try
            {
                using var full = new FullForm(new DictionaryStore(), new DesktopSettings { Theme = args[0] == "--store-preview-dark" ? "Dark" : "Light" });
                full.RenderLongPreview(args[1], true);
            }
            catch (Exception ex) { File.WriteAllText(args[1] + ".error.txt", ex.ToString()); Environment.ExitCode = 1; }
            return;
        }
        if (args.Length == 2 && args[0] == "--layout-preview")
        {
            try
            {
                using var full = new FullForm(new DictionaryStore(), new DesktopSettings { Theme = "Dark" });
                full.RenderLongPreview(args[1]);
            }
            catch (Exception ex) { File.WriteAllText(args[1] + ".error.txt", ex.ToString()); Environment.ExitCode = 1; }
            return;
        }
        if (args.Length == 2 && args[0] == "--render-test")
        {
            try
            {
                var dictionary = new DictionaryStore();
                var settings = new DesktopSettings { Theme = "Dark" };
                using var full = new FullForm(dictionary, settings);
                full.RenderPreview(args[1]);
                using var mini = new MiniForm(dictionary, settings);
                mini.RenderPreview(Path.ChangeExtension(args[1], "mini.png"));
            }
            catch (Exception ex) { File.WriteAllText(args[1] + ".error.txt", ex.ToString()); Environment.ExitCode = 1; }
            return;
        }
        if (args.Length == 2 && args[0] == "--self-test")
        {
            try
            {
                var dictionary = new DictionaryStore();
                bool lookup = dictionary.Contains("eloquent") && dictionary.Lookup("eloquent").Length > 0;
                bool suggest = dictionary.Suggest("resilien").Contains("resilient");
                using var hotkey = new HotkeyWindow();
                bool dispatched = false;
                hotkey.Pressed += () => dispatched = true;
                bool registered = hotkey.Register(HotkeySpec.Default);
                int windowsError = hotkey.LastError;
                Native.SendMessage(hotkey.Handle, Native.WmHotkey, (IntPtr)1, IntPtr.Zero);
                bool fallback = hotkey.Register(HotkeySpec.Backup);
                int fallbackError = hotkey.LastError;
                using var form = new MiniForm(dictionary);
                _ = form.Handle;
                bool preview = form.TestLookup();
                bool expandEvent = form.TestExpand();
                bool miniScrollingAndKeys = form.TestScrollingAndKeys();
                using var full = new FullForm(dictionary, new DesktopSettings());
                _ = full.Handle;
                full.OpenQuery("resilient");
                bool expanded = full.TestCurrent("resilient");
                bool navigation = full.TestNavigation();
                bool scrollingAndKeys = full.TestScrollingAndKeys();
                bool shortcutRoundTrip = HotkeySpec.Parse(HotkeySpec.Default.Serialize()) == HotkeySpec.Default &&
                    HotkeySpec.Parse("0:87") == null;
                using var picker = new ShortcutDialog(HotkeySpec.Default, true);
                bool pickerDefault = picker.Choice == HotkeySpec.Default;
                File.WriteAllText(args[1], JsonSerializer.Serialize(new { lookup, suggest, registered, windowsError, fallback, fallbackError, dispatched, preview, expandEvent, miniScrollingAndKeys, expanded, navigation, scrollingAndKeys, shortcutRoundTrip, pickerDefault }));
                if (!(lookup && suggest && dispatched && preview && expandEvent && miniScrollingAndKeys && expanded && navigation && scrollingAndKeys && shortcutRoundTrip && pickerDefault))
                    Environment.ExitCode = 1;
            }
            catch (Exception ex) { File.WriteAllText(args[1], ex.ToString()); Environment.ExitCode = 1; }
            return;
        }
        using var mutex = new Mutex(true, @"Local\WordwellDesktop", out bool first);
        if (!first)
        {
            #if STORE_PACKAGE
            if (EventWaitHandle.TryOpenExisting(ActivationEvent, out var signal))
            {
                using (signal) signal.Set();
                return;
            }
            #endif
            MessageBox.Show("Wordwell is already running in the system tray.", "Wordwell");
            return;
        }
        #if STORE_PACKAGE
        using var activation = new EventWaitHandle(false, EventResetMode.AutoReset, ActivationEvent);
        ActivationSignal = activation;
        #endif
        try { using var context = new WordwellContext(); Application.Run(context); }
        catch (Exception ex) { MessageBox.Show("Wordwell could not start.\n" + ex.Message, "Wordwell", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    internal static Icon LoadIcon()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Wordwell.Icon.ico")!;
        using var icon = new Icon(stream);
        return (Icon)icon.Clone();
    }
}

internal sealed class WordwellContext : ApplicationContext
{
    #if STORE_PACKAGE
    private readonly System.Windows.Forms.Timer activationTimer = new() { Interval = 250 };
    #endif
    private const string SettingsKey = @"Software\Wordwell\Desktop";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private readonly HotkeyWindow hotkey = new();
    private readonly MiniForm form;
    private readonly DictionaryStore dictionary;
    private readonly DesktopSettings settings;
    private FullForm? fullForm;
    private readonly NotifyIcon tray;
    private readonly ToolStripMenuItem shortcut;
    private readonly ToolStripMenuItem startup;
    private readonly Icon icon;
    private HotkeySpec selectedShortcut = HotkeySpec.Default;

    public WordwellContext()
    {
        icon = Program.LoadIcon();
        dictionary = new DictionaryStore();
        settings = DesktopSettings.Load();
        form = new MiniForm(dictionary, settings) { Icon = icon };
        form.ExpandRequested += OpenFull;
        using (var key = Registry.CurrentUser.OpenSubKey(SettingsKey))
            selectedShortcut = HotkeySpec.Parse(key?.GetValue("Hotkey") as string) ?? HotkeySpec.Default;
        bool registered = hotkey.Register(selectedShortcut);
        bool usedFallback = false;
        if (!registered && selectedShortcut != HotkeySpec.Backup)
        {
            var requested = selectedShortcut;
            selectedShortcut = HotkeySpec.Backup;
            registered = hotkey.Register(selectedShortcut);
            usedFallback = registered;
            if (!registered) selectedShortcut = requested;
        }
        hotkey.Pressed += () => form.Toggle();
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open Wordwell", null, (_, _) => OpenFull(""));
        menu.Items.Add("Open quick search", null, (_, _) => form.Toggle());
        shortcut = new ToolStripMenuItem("Change keyboard shortcut…", null, (_, _) => ChangeShortcut());
        menu.Items.Add(shortcut);
        #if STORE_PACKAGE
        startup = new ToolStripMenuItem("Start with Windows") { CheckOnClick = false, Enabled = false };
        menu.Opening += async (_, _) => await RefreshStoreStartup();
        startup.Click += async (_, _) => await SetStoreStartup(!startup.Checked);
        #else
        startup = new ToolStripMenuItem("Start with Windows") { Checked = IsStartupEnabled(), CheckOnClick = false };
        startup.Click += (_, _) => SetStartup(!startup.Checked);
        #endif
        menu.Items.Add(startup);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit Wordwell", null, (_, _) => ExitThread());
        tray = new NotifyIcon { Icon = icon, Text = "Wordwell", ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += (_, _) => OpenFull("");
        UpdateShortcut(registered);
        tray.ShowBalloonTip(5000, "Wordwell quick search",
            usedFallback ? "Your shortcut is in use. Press " + ShortcutText + " instead." :
            registered ? "Press " + ShortcutText + " to look up a word." : "Shortcut unavailable. Choose a shortcut from the tray menu.",
            ToolTipIcon.Info);
        #if STORE_PACKAGE
        activationTimer.Tick += (_, _) => {
            if (Program.ActivationSignal?.WaitOne(0) == true) OpenFull("");
        };
        activationTimer.Start();
        OpenFull("");
        #endif
    }

    private string ShortcutText => selectedShortcut.Display;
    private void OpenFull(string query)
    {
        if (fullForm == null || fullForm.IsDisposed)
        {
            fullForm = new FullForm(dictionary, settings, icon);
            fullForm.QuickRequested += () => form.Toggle();
        }
        fullForm.Show();
        if (fullForm.WindowState == FormWindowState.Minimized) fullForm.WindowState = FormWindowState.Normal;
        fullForm.OpenQuery(query);
        fullForm.Activate();
    }
    private void UpdateShortcut(bool registered)
    {
        shortcut.Text = registered ? "Change shortcut · " + ShortcutText : "Set keyboard shortcut…";
        tray.Text = registered ? "Wordwell · " + ShortcutText : "Wordwell · No shortcut";
        form.SetShortcut(registered ? ShortcutText : "Set shortcut in tray");
    }
    private void ChangeShortcut()
    {
        using var dialog = new ShortcutDialog(selectedShortcut, settings.IsDark());
        while (dialog.ShowDialog() == DialogResult.OK)
        {
            var choice = dialog.Choice;
            if (!hotkey.Register(choice))
            {
                UpdateShortcut(hotkey.Register(selectedShortcut));
                MessageBox.Show("That shortcut is in use by Windows or another app. Choose another combination.", "Wordwell");
                continue;
            }
            selectedShortcut = choice;
            try { using var key = Registry.CurrentUser.CreateSubKey(SettingsKey); key.SetValue("Hotkey", choice.Serialize()); }
            catch (Exception ex) { MessageBox.Show("Could not save the shortcut preference.\n" + ex.Message, "Wordwell"); }
            UpdateShortcut(true);
            return;
        }
    }
    #if STORE_PACKAGE
    private async Task RefreshStoreStartup()
    {
        try
        {
            var task = await Windows.ApplicationModel.StartupTask.GetAsync("WordwellStartup");
            startup.Checked = task.State is Windows.ApplicationModel.StartupTaskState.Enabled
                or Windows.ApplicationModel.StartupTaskState.EnabledByPolicy;
            startup.Enabled = task.State is Windows.ApplicationModel.StartupTaskState.Enabled
                or Windows.ApplicationModel.StartupTaskState.Disabled;
        }
        catch { startup.Enabled = false; }
    }

    private async Task SetStoreStartup(bool enabled)
    {
        try
        {
            var task = await Windows.ApplicationModel.StartupTask.GetAsync("WordwellStartup");
            if (enabled) await task.RequestEnableAsync();
            else task.Disable();
            await RefreshStoreStartup();
            if (startup.Checked != enabled)
                MessageBox.Show("Manage Wordwell in Windows Settings > Apps > Startup.", "Wordwell");
        }
        catch (Exception ex) { MessageBox.Show("Could not change startup settings.\n" + ex.Message, "Wordwell"); }
    }
    #else
    private static bool IsStartupEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue("Wordwell") is string value &&
            string.Equals(value.Trim('"'), Environment.ProcessPath, StringComparison.OrdinalIgnoreCase);
    }
    private void SetStartup(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled) key.SetValue("Wordwell", "\"" + Environment.ProcessPath + "\"");
            else key.DeleteValue("Wordwell", false);
            startup.Checked = enabled;
        }
        catch (Exception ex) { MessageBox.Show("Could not change startup settings.\n" + ex.Message, "Wordwell"); }
    }
    #endif
    protected override void ExitThreadCore()
    {
        #if STORE_PACKAGE
        activationTimer.Stop();
        activationTimer.Dispose();
        #endif
        hotkey.Dispose();
        tray.Visible = false;
        tray.ContextMenuStrip?.Dispose();
        tray.Dispose();
        fullForm?.Dispose();
        form.Dispose();
        icon.Dispose();
        base.ExitThreadCore();
    }
}
