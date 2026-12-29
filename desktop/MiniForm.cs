namespace WordwellDesktop;

internal sealed partial class MiniForm : Form, IMessageFilter
{
    private readonly DictionaryStore dictionary;
    private readonly DesktopSettings settings;
    private readonly TableLayoutPanel layout = new();
    private readonly DictionarySearchBox search = new();
    private readonly RoundedPanel searchFrame = new();
    private readonly SearchGlyph searchGlyph = new();
    private readonly ListBox suggestions = new();
    private readonly DictionaryFlowPanel result = new();
    private readonly DictionaryViewport resultViewport;
    private readonly Label brand = new();
    private readonly BrandMark mark = new();
    private readonly ActionButton close = new(), copy = new(), full = new();
    private readonly System.Windows.Forms.Timer preview = new() { Interval = 180 };
    private readonly Panel header = new(), actions = new();
    private IntPtr previous;
    private bool choosing, hiding, dark, suggestionChosen;
    private int wheelRemainder;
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
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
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
        full.Size = new Size(90, 32);
        full.Top = 2;
        close.Top = 2;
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
        search.HandleNavigation = HandleSearchNavigation;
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

        result.FlowDirection = FlowDirection.TopDown;
        result.WrapContents = false;
        result.Padding = new Padding(3, 8, 3, 5);
        resultViewport = new DictionaryViewport(result) { Dock = DockStyle.Fill, Margin = Padding.Empty };
        layout.Controls.Add(resultViewport, 0, 3);
        resultViewport.Resize += (_, _) => ResizeResultLabels();

        actions.Dock = DockStyle.Fill;
        copy.Text = "Copy definition";
        copy.Font = WordwellFonts.Get("Segoe UI", 9);
        copy.Size = new Size(144, 34);
        copy.Top = 6;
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
        Application.AddMessageFilter(this);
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
        Choose("break");
        resultViewport.ScrollToOffset(250);
        Application.DoEvents();
        using var scrolled = new Bitmap(Width, Height);
        using (var graphics = Graphics.FromImage(scrolled))
        {
            var dc = graphics.GetHdc();
            try { if (!Native.PrintWindow(Handle, dc, 2)) throw new InvalidOperationException("Could not capture quick search."); }
            finally { graphics.ReleaseHdc(dc); }
        }
        scrolled.Save(Path.ChangeExtension(file, "scrolled.png"), System.Drawing.Imaging.ImageFormat.Png);
        Hide();
    }

    internal bool TestScrollingAndKeys()
    {
        renderingPreview = true;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(-10000, -10000);
        Show();
        Application.DoEvents();
        Choose("break");
        bool scrollable = resultViewport.MaximumOffset > 0;
        resultViewport.TestScrollBarKey(Keys.End);
        bool end = resultViewport.LastItemVisible;
        resultViewport.TestScrollBarKey(Keys.Home);
        bool buttonsFit = actions.ClientRectangle.Contains(copy.Bounds) &&
            header.ClientRectangle.Contains(full.Bounds) && header.ClientRectangle.Contains(close.Bounds);
        search.Text = "run";
        var matches = dictionary.Suggest("run");
        bool down = search.TestNavigationKey(Keys.Down);
        bool enter = search.TestNavigationKey(Keys.Enter);
        bool chosen = matches.Length > 1 && displayed == matches[1];
        Hide();
        return scrollable && end && buttonsFit && down && enter && chosen;
    }

    internal bool TestLookup()
    {
        search.Text = "eloquent";
        Choose("eloquent");
        return displayed == "eloquent" && result.Controls.Cast<Control>().Any(c => c.Text.Contains("adjective")) && copy.Enabled;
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
        foreach (Control c in new Control[] { layout, header, actions, search, suggestions, close, copy, full })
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
        resultViewport.SetPalette(palette, true);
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

    private void SetSuggestions(string[] words)
    {
        suggestionChosen = false;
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
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private bool HandleSearchNavigation(Keys key)
    {
        if (key == Keys.Escape) { HidePopup(true); return true; }
        if (key == Keys.Enter)
        {
            string query = search.Text.Trim().ToLowerInvariant();
            if (suggestionChosen && suggestions.SelectedItem is string chosen) Choose(chosen);
            else if (dictionary.Contains(query)) Choose(query);
            else if (suggestions.SelectedItem is string word) Choose(word);
            else if (query.Length > 0) { SetSuggestions([]); Display(query); }
            return true;
        }
        if (suggestions.Items.Count > 0 && key is Keys.Down or Keys.Up or Keys.PageDown or Keys.PageUp)
        {
            int step = key is Keys.PageDown or Keys.PageUp ? 5 : 1;
            if (key is Keys.Up or Keys.PageUp) step = -step;
            suggestions.SelectedIndex = Math.Clamp(suggestions.SelectedIndex + step, 0, suggestions.Items.Count - 1);
            suggestionChosen = true;
            return true;
        }
        if (key is Keys.PageDown or Keys.PageUp && resultViewport.MaximumOffset > 0)
        {
            resultViewport.ScrollToOffset(resultViewport.ScrollOffset +
                (key == Keys.PageDown ? 1 : -1) * resultViewport.ClientSize.Height * 4 / 5);
            return true;
        }
        return false;
    }

    public bool PreFilterMessage(ref Message message)
    {
        if (message.Msg != 0x020A || !Visible || !ContainsFocus ||
            !resultViewport.RectangleToScreen(resultViewport.ClientRectangle).Contains(Cursor.Position) ||
            resultViewport.MaximumOffset == 0) return false;
        wheelRemainder += unchecked((short)((long)message.WParam >> 16));
        int notches = wheelRemainder / 120;
        wheelRemainder %= 120;
        int lines = SystemInformation.MouseWheelScrollLines;
        int distance = lines < 0 ? resultViewport.ClientSize.Height * 4 / 5 : lines * Font.Height;
        resultViewport.ScrollToOffset(resultViewport.ScrollOffset - notches * distance);
        return true;
    }

    public void Toggle()
    {
        if (Visible) HidePopup(true);
        else
        {
            previous = Native.GetForegroundWindow();
            ApplyColors();
            if (displayed.Length == 0) ShowHint(); else Display(displayed);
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
        if (disposing) { Application.RemoveMessageFilter(this); preview.Dispose(); }
        base.Dispose(disposing);
    }
}
