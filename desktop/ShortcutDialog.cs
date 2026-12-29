namespace WordwellDesktop;

internal sealed record HotkeySpec(uint Modifiers, Keys Key)
{
    internal static HotkeySpec Default => new(Native.Control, Keys.W);
    internal static HotkeySpec Backup => new(Native.Control | Native.Alt, Keys.W);
    internal static Keys[] KeysAvailable => Enumerable.Range((int)Keys.A, 26)
        .Concat(Enumerable.Range((int)Keys.D0, 10))
        .Concat(Enumerable.Range((int)Keys.F1, 11)).Select(n => (Keys)n).ToArray();
    internal bool Valid => (Modifiers & (Native.Control | Native.Alt | Native.Win)) != 0 &&
        (Modifiers & ~(Native.Control | Native.Alt | Native.Shift | Native.Win)) == 0 && KeysAvailable.Contains(Key);
    internal string Display => string.Join(" + ", new[] {
        (Modifiers & Native.Control) != 0 ? "Ctrl" : "",
        (Modifiers & Native.Alt) != 0 ? "Alt" : "",
        (Modifiers & Native.Shift) != 0 ? "Shift" : "",
        (Modifiers & Native.Win) != 0 ? "Win" : "",
        Key is >= Keys.D0 and <= Keys.D9 ? ((int)Key - (int)Keys.D0).ToString() : Key.ToString()
    }.Where(s => s.Length > 0));
    internal string Serialize() => Modifiers + ":" + (int)Key;
    internal static HotkeySpec? Parse(string? value)
    {
        var parts = value?.Split(':');
        if (parts?.Length != 2 || !uint.TryParse(parts[0], out var mods) || !int.TryParse(parts[1], out var key)) return null;
        var spec = new HotkeySpec(mods, (Keys)key);
        return spec.Valid ? spec : null;
    }
}

internal sealed class ShortcutDialog : Form
{
    private readonly CheckBox ctrl = new() { Text = "Ctrl" }, alt = new() { Text = "Alt" },
        shift = new() { Text = "Shift" }, win = new() { Text = "Win" };
    private readonly ComboBox key = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Label preview = new(), warning = new();
    private readonly ActionButton save = new(), reset = new(), cancel = new();
    internal HotkeySpec Choice => new(
        (ctrl.Checked ? Native.Control : 0) | (alt.Checked ? Native.Alt : 0) |
        (shift.Checked ? Native.Shift : 0) | (win.Checked ? Native.Win : 0),
        key.SelectedItem is Keys k ? k : Keys.None);

    internal ShortcutDialog(HotkeySpec current, bool dark)
    {
        var p = Palette.For(dark);
        Text = "Wordwell keyboard shortcut";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(420, 245);
        BackColor = p.Background;
        ForeColor = p.Ink;
        Native.SetCaptionTheme(Handle, dark);
        var heading = new Label { Text = "Choose your shortcut", Font = new Font("Segoe UI", 17, FontStyle.Bold),
            AutoSize = true, Location = new Point(20, 14) };
        Controls.Add(heading);
        var mods = new FlowLayoutPanel { Location = new Point(20, 55), Size = new Size(375, 34), BackColor = p.Background };
        foreach (var box in new[] { ctrl, alt, shift, win })
        {
            box.AutoSize = true;
            box.Margin = new Padding(0, 5, 15, 0);
            box.CheckedChanged += (_, _) => RefreshPreview();
            mods.Controls.Add(box);
        }
        Controls.Add(mods);
        key.Location = new Point(20, 94);
        key.Width = 115;
        key.Items.AddRange(HotkeySpec.KeysAvailable.Cast<object>().ToArray());
        key.SelectedIndexChanged += (_, _) => RefreshPreview();
        Controls.Add(key);
        preview.AutoSize = true;
        preview.Location = new Point(150, 96);
        preview.ForeColor = p.Accent;
        Controls.Add(preview);
        warning.Location = new Point(20, 130);
        warning.Size = new Size(380, 53);
        warning.ForeColor = p.Muted;
        warning.Text = "Global shortcuts can override other apps. Ctrl + W commonly closes tabs and windows.";
        Controls.Add(warning);
        void Style(ActionButton b, string text, int x, int width, bool primary = false)
        {
            b.Text = text; b.Location = new Point(x, 194); b.Size = new Size(width, 34);
            b.ButtonFill = primary ? p.Highlight : p.Soft;
            b.ButtonInk = primary ? Color.FromArgb(17,17,17) : p.Ink;
            b.DisabledInk = p.Muted; b.ButtonBorder = p.Line;
            Controls.Add(b);
        }
        Style(reset, "Default", 20, 80);
        Style(cancel, "Cancel", 222, 80);
        Style(save, "Save", 310, 90, true);
        reset.Click += (_, _) => SetChoice(HotkeySpec.Default);
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        save.Click += (_, _) => { if (Choice.Valid) { DialogResult = DialogResult.OK; Close(); } };
        AcceptButton = save; CancelButton = cancel;
        SetChoice(current);
    }
    private void SetChoice(HotkeySpec spec)
    {
        ctrl.Checked = (spec.Modifiers & Native.Control) != 0;
        alt.Checked = (spec.Modifiers & Native.Alt) != 0;
        shift.Checked = (spec.Modifiers & Native.Shift) != 0;
        win.Checked = (spec.Modifiers & Native.Win) != 0;
        key.SelectedItem = spec.Key;
        RefreshPreview();
    }
    private void RefreshPreview()
    {
        preview.Text = Choice.Valid ? Choice.Display : "Choose a modifier";
        save.Enabled = Choice.Valid;
    }
}
