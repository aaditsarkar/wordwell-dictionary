namespace WordwellDesktop;

internal sealed class MiniForm : Form
{
    private readonly DictionaryStore dictionary;
    private readonly DesktopSettings settings;
    private readonly TableLayoutPanel layout = new();
    private readonly TextBox search = new();
    private readonly RoundedPanel searchFrame = new();
    private readonly SearchGlyph searchGlyph = new();
    private readonly ListBox suggestions = new();
    private readonly RichTextBox result = new();
    private readonly Label brand = new();
    private readonly BrandMark mark = new();
    private readonly ActionButton close = new(), copy = new(), full = new();
    private readonly System.Windows.Forms.Timer preview = new() { Interval = 180 };
    private readonly Panel header = new(), actions = new();
    private IntPtr previous;
    private bool choosing, hiding, dark;
    private bool renderingPreview;
    private string displayed = "", shortcut = "Ctrl + W";
    public event Action<string>? ExpandRequested;

    public MiniForm(DictionaryStore dictionary, DesktopSettings? settings = null)
    {
        this.dictionary = dictionary;
        this.settings = settings ?? DesktopSettings.Load();
        Text = "Wordwell quick search";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(460, 390);
        Padding = new Padding(19);
        KeyPreview = true;

        layout.Dock = DockStyle.Fill;
        layout.ColumnCount = 1;
        layout.RowCount = 5;
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        Controls.Add(layout);

        header.Dock = DockStyle.Fill;
        brand.Text = "Wordwell";
        brand.Font = WordwellFonts.Get("Segoe UI", 17, FontStyle.Bold);
        brand.AutoSize = true;
        brand.Location = new Point(42, 0);
        mark.Location = new Point(0, 2);
        header.Controls.Add(mark);
        header.Controls.Add(brand);
        close.Text = "×";
        close.Font = WordwellFonts.Get("Segoe UI", 15);
        close.Size = new Size(30, 29);
        close.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        close.Location = new Point(400, 0);
        close.AccessibleName = "Close quick search";
        close.Click += (_, _) => HidePopup(true);
        header.Controls.Add(close);
        full.Text = "Expand ↗";
        full.Font = WordwellFonts.Get("Segoe UI", 9);
        full.Size = new Size(78, 28);
        full.AccessibleName = "Expand to full Wordwell app";
        full.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        full.Location = new Point(310, 0);
        full.Click += (_, _) => {
            string query = search.Text.Trim().ToLowerInvariant();
            HidePopup(false);
            ExpandRequested?.Invoke(query);
        };
        header.Controls.Add(full);
        header.Resize += (_, _) => {
            close.Left = header.ClientSize.Width - close.Width;
            full.Left = close.Left - full.Width - 7;
        };
        layout.Controls.Add(header, 0, 0);

        search.Dock = DockStyle.Fill;
        search.Font = WordwellFonts.Get("Segoe UI", 13);
        search.BorderStyle = BorderStyle.None;
        search.PlaceholderText = "Search a word…";
        search.AccessibleName = "Search dictionary";
        search.TextChanged += (_, _) => SearchChanged();
        searchFrame.Dock = DockStyle.Fill;
        searchFrame.Margin = new Padding(0, 3, 0, 4);
        searchFrame.Padding = new Padding(11, 6, 11, 4);
        searchFrame.Controls.Add(search);
        searchGlyph.Dock = DockStyle.Left;
        searchFrame.Controls.Add(searchGlyph);
        search.Enter += (_, _) => { searchFrame.BorderColor = Palette.For(dark).Highlight; searchFrame.Invalidate(); };
        search.Leave += (_, _) => { searchFrame.BorderColor = Palette.For(dark).Line; searchFrame.Invalidate(); };
        layout.Controls.Add(searchFrame, 0, 1);

        suggestions.Dock = DockStyle.Fill;
        suggestions.BorderStyle = BorderStyle.FixedSingle;
        suggestions.Font = WordwellFonts.Get("Segoe UI", 11);
        suggestions.DrawMode = DrawMode.OwnerDrawFixed;
        suggestions.ItemHeight = 26;
        suggestions.DrawItem += (_, e) => {
            if (e.Index < 0) return;
            var p = Palette.For(dark);
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using var fill = new SolidBrush(selected ? p.Highlight : p.Paper);
            e.Graphics.FillRectangle(fill, e.Bounds);
            TextRenderer.DrawText(e.Graphics, suggestions.Items[e.Index]?.ToString(), suggestions.Font,
                new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height),
                selected ? Color.FromArgb(17,17,17) : p.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        };
        suggestions.IntegralHeight = false;
        suggestions.AccessibleName = "Suggested words";
        suggestions.MouseClick += (_, _) => { if (suggestions.SelectedItem is string word) Choose(word); };
        layout.Controls.Add(suggestions, 0, 2);

        result.Dock = DockStyle.Fill;
        result.BorderStyle = BorderStyle.None;
        result.ReadOnly = true;
        result.DetectUrls = false;
        result.Font = WordwellFonts.Get("Segoe UI", 11);
        result.TabStop = false;
        layout.Controls.Add(result, 0, 3);

        actions.Dock = DockStyle.Fill;
        copy.Text = "Copy definition";
        copy.Font = WordwellFonts.Get("Segoe UI", 9);
        copy.Size = new Size(112, 29);
        copy.Top = 5;
        actions.Controls.Add(copy);
        copy.Left = 0;
        copy.Click += (_, _) => CopyDefinition();
        layout.Controls.Add(actions, 0, 4);
        preview.Tick += (_, _) => {
            preview.Stop();
            string word = search.Text.Trim().ToLowerInvariant();
            if (dictionary.Contains(word)) Display(word);
        };
        Deactivate += (_, _) => {
            if (Visible && !hiding && IsHandleCreated)
                BeginInvoke(() => { if (Visible && !ContainsFocus && !hiding) HidePopup(false); });
        };
        ApplyColors();
        ShowHint();
    }

    public void SetShortcut(string text) { shortcut = text; if (displayed.Length == 0) ShowHint(); }

    protected override bool ShowWithoutActivation => renderingPreview || base.ShowWithoutActivation;

    internal void RenderPreview(string file)
    {
        renderingPreview = true;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(-10000, -10000);
        Show();
        Application.DoEvents();
        using var bitmap = new Bitmap(Width, Height);
        DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
        bitmap.Save(file, System.Drawing.Imaging.ImageFormat.Png);
        Hide();
    }

    internal bool TestLookup()
    {
        search.Text = "eloquent";
        Choose("eloquent");
        return displayed == "eloquent" && result.Text.Contains("adjective") && copy.Enabled;
    }

    internal bool TestExpand()
    {
        string? opened = null;
        void Capture(string query) => opened = query;
        ExpandRequested += Capture;
        full.TestClick();
        ExpandRequested -= Capture;
        return opened == "eloquent";
    }

    private void ApplyColors()
    {
        dark = settings.IsDark();
        var palette = Palette.For(dark);
        Color bg = palette.Background, fg = palette.Ink, accent = palette.Accent;
        BackColor = bg;
        ForeColor = fg;
        brand.ForeColor = fg;
        mark.BackColor = bg;
        mark.Invalidate();
        foreach (Control c in new Control[] { layout, header, actions, search, suggestions, result, close, copy, full })
        {
            c.BackColor = bg;
            c.ForeColor = fg;
        }
        searchFrame.BackColor = palette.Paper;
        searchFrame.BorderColor = palette.Line;
        search.BackColor = palette.Paper;
        searchGlyph.BackColor = palette.Paper;
        searchGlyph.ForeColor = accent;
        searchFrame.Invalidate();
        foreach (Button b in new[] { close, copy, full })
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = palette.Line;
        }
        foreach (var b in new[] { close, copy, full })
        {
            b.ButtonFill = bg;
            b.ButtonInk = fg;
            b.DisabledInk = palette.Muted;
            b.ButtonBorder = palette.Line;
            b.Invalidate();
        }
        full.ButtonFill = palette.Highlight;
        full.ButtonInk = Color.FromArgb(17, 17, 17);
        full.ButtonBorder = palette.Highlight;
        copy.ButtonFill = palette.Soft;
        close.BorderVisible = false;
        Invalidate();
    }

    private void ShowHint()
    {
        result.Clear();
        result.SelectionColor = ForeColor;
        result.SelectionFont = WordwellFonts.Get("Georgia", 17);
        result.AppendText("\nQuick dictionary\n");
        result.SelectionFont = WordwellFonts.Get("Segoe UI", 11);
        result.SelectionColor = Palette.For(dark).Muted;
        result.AppendText("\nType a word to see definitions and related words.\n\nEnter selects a result · Esc closes search\n\n" + shortcut);
        copy.Enabled = false;
        copy.Visible = false;
        full.Enabled = true;
    }

    private void SetSuggestions(string[] words)
    {
        suggestions.BeginUpdate();
        suggestions.Items.Clear();
        suggestions.Items.AddRange(words.Take(5).ToArray());
        if (words.Length > 0) suggestions.SelectedIndex = 0;
        suggestions.EndUpdate();
        layout.RowStyles[2].Height = words.Length > 0 ? Math.Min(5, words.Length) * suggestions.ItemHeight + 5 : 0;
    }

    private void SearchChanged()
    {
        if (choosing) return;
        preview.Stop();
        string query = search.Text.Trim().ToLowerInvariant();
        SetSuggestions(dictionary.Suggest(query));
        displayed = "";
        ShowHint();
        if (query.Length > 0) preview.Start();
    }

    private void Choose(string word)
    {
        choosing = true;
        search.Text = word;
        search.SelectionStart = search.TextLength;
        choosing = false;
        preview.Stop();
        SetSuggestions([]);
        Display(word);
        search.Focus();
    }

    private void Display(string word)
    {
        var senses = dictionary.Lookup(word);
        displayed = senses.Length > 0 ? word : "";
        result.Clear();
        result.SelectionColor = ForeColor;
        result.SelectionFont = WordwellFonts.Get("Georgia", 20, FontStyle.Regular);
        result.AppendText(word + "\n");
        if (senses.Length == 0)
        {
            result.SelectionFont = WordwellFonts.Get("Segoe UI", 11);
            result.AppendText("No exact match. Try another spelling.");
        }
        else
        {
            for (int i = 0; i < Math.Min(senses.Length, 4); i++)
            {
                var s = senses[i];
                result.SelectionColor = Palette.For(dark).Accent;
                result.SelectionFont = WordwellFonts.Get("Georgia", 11, FontStyle.Italic);
                result.AppendText("\n" + s.Part + " · " + (i + 1) + "\n");
                result.SelectionColor = ForeColor;
                result.SelectionFont = WordwellFonts.Get("Segoe UI", 11);
                result.AppendText(s.Definition + "\n");
                if (s.Examples.Length > 0)
                {
                    result.SelectionFont = WordwellFonts.Get("Georgia", 10, FontStyle.Italic);
                    result.AppendText("“" + s.Examples[0] + "”\n");
                }
            }
            var related = senses.SelectMany(s => s.Synonyms).Distinct().Take(6).ToArray();
            if (related.Length > 0)
            {
                result.SelectionFont = WordwellFonts.Get("Segoe UI", 10);
                result.AppendText("\nRelated: " + string.Join(", ", related));
            }
        }
        result.SelectionStart = 0;
        result.ScrollToCaret();
        copy.Enabled = displayed.Length > 0;
        copy.Visible = displayed.Length > 0;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Width < 3 || Height < 3) return;
        using var path = Visuals.Round(new Rectangle(0, 0, Width, Height), 17);
        Region = new Region(path);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var bounds = ClientRectangle;
        if (bounds.Width < 3 || bounds.Height < 3) return;
        bounds.Width--; bounds.Height--;
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var path = Visuals.Round(bounds, 17);
        using var pen = new Pen(Palette.For(dark).Line);
        e.Graphics.DrawPath(pen, path);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { HidePopup(true); return true; }
        if (keyData == Keys.Enter)
        {
            string query = search.Text.Trim().ToLowerInvariant();
            if (dictionary.Contains(query)) Choose(query);
            else if (suggestions.SelectedItem is string word) Choose(word);
            else if (query.Length > 0) { SetSuggestions([]); Display(query); }
            return true;
        }
        if ((keyData == Keys.Down || keyData == Keys.Up) && suggestions.Items.Count > 0)
        {
            int delta = keyData == Keys.Down ? 1 : -1;
            suggestions.SelectedIndex = Math.Clamp(suggestions.SelectedIndex + delta, 0, suggestions.Items.Count - 1);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    public void Toggle()
    {
        if (Visible) HidePopup(true);
        else
        {
            previous = Native.GetForegroundWindow();
            ApplyColors();
            if (displayed.Length == 0) ShowHint();
            var screen = previous != IntPtr.Zero ? Screen.FromHandle(previous) : Screen.FromPoint(Cursor.Position);
            var area = screen.WorkingArea;
            Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + Math.Max(12, (area.Height - Height) / 3));
            Show();
            Native.SetForegroundWindow(Handle);
            Activate();
            search.Focus();
            search.SelectAll();
        }
    }

    private void HidePopup(bool restore)
    {
        if (hiding) return;
        hiding = true;
        preview.Stop();
        SetSuggestions([]);
        Hide();
        if (restore && previous != IntPtr.Zero && Native.IsWindow(previous)) Native.SetForegroundWindow(previous);
        hiding = false;
    }

    private void CopyDefinition()
    {
        if (displayed.Length == 0) return;
        try
        {
            var s = dictionary.Lookup(displayed)[0];
            Clipboard.SetText(displayed + " (" + s.Part + ") — " + s.Definition);
            copy.Text = "Copied";
            var timer = new System.Windows.Forms.Timer { Interval = 1500 };
            timer.Tick += (_, _) => { copy.Text = "Copy definition"; timer.Dispose(); };
            timer.Start();
        }
        catch { copy.Text = "Copy failed"; }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) preview.Dispose();
        base.Dispose(disposing);
    }
}
