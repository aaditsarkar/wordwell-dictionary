namespace WordwellDesktop;

internal sealed class FullForm : Form, IMessageFilter
{
    private readonly DictionaryStore dictionary;
    private readonly DesktopSettings settings;
    private readonly Icon? ownedIcon;
    private readonly TableLayoutPanel root = new(), body = new();
    private readonly FlowLayoutPanel toolbar = new(), sidebar = new();
    private readonly DictionaryFlowPanel content = new();
    private readonly DictionaryViewport contentViewport, sidebarViewport;
    private readonly RoundedPanel contentCard = new();
    private readonly Panel hero = new(), header = new();
    private readonly RoundedPanel searchFrame = new();
    private readonly SearchGlyph searchGlyph = new();
    private readonly BrandMark mark = new();
    private readonly Label brand = new(), title = new(), titleAccent = new(), subtitle = new(), footer = new();
    private readonly Panel titleLine = new();
    private readonly DictionarySearchBox search = new();
    private readonly ListBox suggestions = new();
    private readonly ContextMenuStrip themeMenu = new();
    private readonly ActionButton dictionaryNav = new(), savedNav = new(), quick = new(), searchButton = new(), theme = new();
    private readonly System.Windows.Forms.Timer resizeTimer = new() { Interval = 160 };
    private Palette colors;
    private string mode = "word", word = "eloquent", letter = "a";
    private int limit = 50, senseLimit = 6;
    private bool changing, initialized;
    private bool suggestionChosen;
    private string renderedView = "";
    private int wheelRemainder;
    private bool renderingPreview;
    private (Palette Colors, int Width)? sidebarStamp;
    private readonly string dayWord;
    public event Action? QuickRequested;

    public FullForm(DictionaryStore dictionary, DesktopSettings settings, Icon? icon = null)
    {
        this.dictionary = dictionary;
        this.settings = settings;
        ownedIcon = icon == null ? Program.LoadIcon() : null;
        Icon = icon ?? ownedIcon;
        colors = Palette.For(settings.IsDark());
        string[] days = ["serendipity","eloquent","resilient","luminous","mellifluous","verdant","ephemeral",
            "benevolent","lucid","tranquil","sublime","vivid","harmony","fortitude","candid","radiant",
            "nimble","solace","whimsical","prudent","eloquence","diligent","reverie","kindred","empathy"];
        dayWord = days[(int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 86400 % days.Length)];
        Text = "Wordwell · English Dictionary";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1060, 740);
        MinimumSize = new Size(760, 520);
        KeyPreview = true;

        root.Dock = DockStyle.Fill;
        root.Padding = new Padding(26, 16, 26, 8);
        root.ColumnCount = 1;
        root.RowCount = 5;
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 146));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        Controls.Add(root);

        header.Dock = DockStyle.Fill;
        brand.Text = "Wordwell";
        brand.Font = WordwellFonts.Get("Segoe UI", 19, FontStyle.Bold);
        brand.AutoSize = true;
        brand.Location = new Point(43, 1);
        mark.Location = new Point(0, 5);
        header.Controls.Add(mark);
        header.Controls.Add(brand);
        toolbar.FlowDirection = FlowDirection.LeftToRight;
        toolbar.WrapContents = false;
        toolbar.AutoSize = true;
        toolbar.Location = new Point(218, 5);
        foreach (var b in new[] { dictionaryNav, savedNav, quick })
        {
            b.Size = new Size(100, 34);
            b.Margin = new Padding(3, 0, 5, 0);
            toolbar.Controls.Add(b);
        }
        dictionaryNav.Text = "Dictionary";
        savedNav.Text = "Saved";
        quick.Text = "Quick search";
        quick.Width = 104;
        dictionaryNav.Click += (_, _) => ShowWord(word);
        savedNav.Click += (_, _) => { mode = "saved"; HideSuggestions(); Render(); };
        quick.Click += (_, _) => QuickRequested?.Invoke();
        header.Controls.Add(toolbar);
        theme.Size = new Size(122, 34);
        theme.Top = 5;
        theme.AccessibleName = "Color theme";
        theme.Click += (_, _) => themeMenu.Show(theme, new Point(0, theme.Height));
        foreach (string option in new[] { "System", "Light", "Dark" })
        {
            var item = new ToolStripMenuItem(option);
            item.Click += (_, _) => {
                string previousTheme = settings.Theme;
                settings.Theme = option;
                if (!settings.Save())
                {
                    settings.Theme = previousTheme;
                    MessageBox.Show("Could not save the theme preference.", "Wordwell");
                    return;
                }
                ApplyTheme();
                Render();
            };
            themeMenu.Items.Add(item);
        }
        header.Controls.Add(theme);
        header.Resize += (_, _) => theme.Left = header.ClientSize.Width - theme.Width;
        root.Controls.Add(header, 0, 0);

        hero.Dock = DockStyle.Fill;
        title.Text = "A world of";
        title.Font = WordwellFonts.Get("Segoe UI", 30, FontStyle.Bold);
        title.AutoSize = true;
        title.Location = new Point(0, 1);
        titleAccent.Text = "words.";
        titleAccent.Font = WordwellFonts.Get("Georgia", 32, FontStyle.Italic);
        titleAccent.AutoSize = true;
        titleAccent.Location = new Point(TextRenderer.MeasureText(title.Text, title.Font).Width + 8, 0);
        titleLine.Size = new Size(TextRenderer.MeasureText(titleAccent.Text, titleAccent.Font).Width - 7, 3);
        titleLine.Location = new Point(titleAccent.Left + 2, 53);
        subtitle.Text = "Discover definitions, explore synonyms, and build your vocabulary.";
        subtitle.Font = WordwellFonts.Get("Segoe UI", 10);
        subtitle.AutoSize = true;
        subtitle.Location = new Point(2, 58);
        search.Font = WordwellFonts.Get("Segoe UI", 13);
        search.PlaceholderText = "Search for a word…";
        search.AccessibleName = "Search dictionary";
        search.BorderStyle = BorderStyle.None;
        search.Dock = DockStyle.Fill;
        searchFrame.Location = new Point(2, 89);
        searchFrame.Size = new Size(430, 38);
        searchFrame.Padding = new Padding(12, 8, 12, 5);
        searchFrame.Controls.Add(search);
        searchGlyph.Dock = DockStyle.Left;
        searchFrame.Controls.Add(searchGlyph);
        search.TextChanged += (_, _) => SearchChanged();
        search.HandleNavigation = HandleSearchNavigation;
        search.Enter += (_, _) => { searchFrame.BorderColor = colors.Highlight; searchFrame.Invalidate(); };
        search.Leave += (_, _) => { searchFrame.BorderColor = colors.Line; searchFrame.Invalidate(); };
        searchButton.Text = "Search";
        searchButton.Size = new Size(85, 33);
        searchButton.Location = new Point(440, 89);
        searchButton.Height = 38;
        searchButton.Click += (_, _) => Submit();
        hero.Controls.AddRange([title, titleAccent, titleLine, subtitle, searchFrame, searchButton]);
        hero.Resize += (_, _) => {
            searchFrame.Width = Math.Max(160, Math.Min(530, hero.ClientSize.Width - 94));
            searchButton.Left = searchFrame.Right + 8;
        };
        root.Controls.Add(hero, 0, 1);
        suggestions.Dock = DockStyle.None;
        suggestions.IntegralHeight = false;
        suggestions.Font = WordwellFonts.Get("Segoe UI", 11);
        suggestions.BorderStyle = BorderStyle.None;
        suggestions.DrawMode = DrawMode.OwnerDrawFixed;
        suggestions.ItemHeight = 28;
        suggestions.TabStop = false;
        suggestions.Visible = false;
        suggestions.DrawItem += (_, e) => {
            if (e.Index < 0) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using var fill = new SolidBrush(selected ? colors.Highlight : colors.Paper);
            e.Graphics.FillRectangle(fill, e.Bounds);
            TextRenderer.DrawText(e.Graphics, suggestions.Items[e.Index]?.ToString(), suggestions.Font,
                new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height),
                selected ? Color.FromArgb(17,17,17) : colors.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        };
        suggestions.AccessibleName = "Suggested words";
        suggestions.MouseClick += (_, _) => {
            if (suggestions.SelectedItem is string w) { ShowWord(w); search.Focus(); }
        };
        void HideWhenFocusLeaves()
        {
            if (!IsHandleCreated) return;
            BeginInvoke(() => {
                if (!search.Focused && !suggestions.Focused && !searchButton.Focused) HideSuggestions();
            });
        }
        search.Leave += (_, _) => HideWhenFocusLeaves();
        suggestions.Leave += (_, _) => HideWhenFocusLeaves();
        Controls.Add(suggestions);
        suggestions.BringToFront();
        Deactivate += (_, _) => HideSuggestions();
        content.MouseDown += (_, _) => HideSuggestions();
        sidebar.MouseDown += (_, _) => HideSuggestions();

        body.Dock = DockStyle.Fill;
        body.ColumnCount = 2;
        body.RowCount = 1;
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 69));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        foreach (var flow in new FlowLayoutPanel[] { content, sidebar })
        {
            flow.FlowDirection = FlowDirection.TopDown;
            flow.WrapContents = false;
            flow.AutoScroll = false;
            flow.Padding = new Padding(22);
            flow.Margin = new Padding(0, 0, 12, 0);
        }
        contentCard.Dock = DockStyle.Fill;
        contentCard.Padding = new Padding(8);
        contentCard.Margin = new Padding(0, 0, 12, 0);
        content.Margin = Padding.Empty;
        contentViewport = new DictionaryViewport(content) { Dock = DockStyle.Fill };
        sidebarViewport = new DictionaryViewport(sidebar) { Dock = DockStyle.Fill, Margin = Padding.Empty };
        contentCard.Controls.Add(contentViewport);
        body.Controls.Add(contentCard, 0, 0);
        body.Controls.Add(sidebarViewport, 1, 0);
        root.Controls.Add(body, 0, 3);
        footer.Text = "Wordwell  ·  English definitions from Princeton WordNet";
        footer.Font = WordwellFonts.Get("Segoe UI", 9);
        footer.Dock = DockStyle.Fill;
        footer.TextAlign = ContentAlignment.MiddleLeft;
        root.Controls.Add(footer, 0, 4);
        resizeTimer.Tick += (_, _) => { resizeTimer.Stop(); if (initialized) Render(); };
        Resize += (_, _) => { if (initialized) { HideSuggestions(); resizeTimer.Stop(); resizeTimer.Start(); } };
        FormClosing += (_, e) => {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
        };
        Activated += (_, _) => {
            var next = Palette.For(settings.IsDark());
            if (next != colors) { ApplyTheme(); Render(); }
        };
        initialized = true;
        ApplyTheme();
        Render();
        Application.AddMessageFilter(this);
    }

    private void ApplyTheme()
    {
        colors = Palette.For(settings.IsDark());
        BackColor = colors.Background;
        ForeColor = colors.Ink;
        foreach (Control c in new Control[] { root, header, hero, body, footer, brand, title, titleAccent, subtitle })
        { c.BackColor = colors.Background; c.ForeColor = colors.Ink; }
        brand.ForeColor = colors.Ink;
        titleAccent.ForeColor = colors.Accent;
        titleLine.BackColor = colors.Highlight;
        subtitle.ForeColor = footer.ForeColor = colors.Muted;
        foreach (Control c in new Control[] { search, suggestions })
        { c.BackColor = colors.Paper; c.ForeColor = colors.Ink; }
        content.BackColor = colors.Paper;
        contentCard.BackColor = colors.Paper;
        contentCard.BorderColor = Visuals.Mix(colors.Line, colors.Muted, .35f);
        contentViewport.SetPalette(colors);
        sidebarViewport.SetPalette(colors, true);
        searchFrame.BackColor = colors.Paper;
        searchFrame.BorderColor = colors.Line;
        searchGlyph.BackColor = colors.Paper;
        searchGlyph.ForeColor = colors.Accent;
        mark.BackColor = colors.Background;
        mark.Invalidate();
        content.Invalidate();
        searchFrame.Invalidate();
        theme.Text = "Theme · " + settings.Theme + " ▾";
        themeMenu.BackColor = colors.Paper;
        themeMenu.ForeColor = colors.Ink;
        themeMenu.Renderer = new ToolStripProfessionalRenderer(new PaletteMenuColors(colors));
        foreach (ToolStripItem item in themeMenu.Items)
        {
            item.ForeColor = colors.Ink;
            if (item is ToolStripMenuItem m) m.Checked = m.Text == settings.Theme;
        }
        if (IsHandleCreated) Native.SetCaptionTheme(Handle, settings.IsDark());
        foreach (var b in new[] { dictionaryNav, savedNav, quick, searchButton, theme })
            StyleButton(b, b == searchButton);
    }

    private void StyleButton(ActionButton b, bool primary = false)
    {
        b.ButtonFill = primary ? colors.Highlight : colors.Soft;
        b.ButtonInk = primary ? Color.FromArgb(17,17,17) : colors.Ink;
        b.DisabledInk = colors.Muted;
        b.ButtonBorder = colors.Line;
        b.Invalidate();
    }

    private static void ClearFlow(FlowLayoutPanel flow)
    {
        while (flow.Controls.Count > 0) flow.Controls[0].Dispose();
    }

    private Label AddLabel(FlowLayoutPanel flow, string text, Font font, Color color, int width, int bottom = 8)
    {
        var label = new Label {
            Text = text, Font = font, ForeColor = color, BackColor = flow.BackColor,
            AutoSize = true, MaximumSize = new Size(Math.Max(100, width), 0),
            Margin = new Padding(0, 0, 0, bottom)
        };
        flow.Controls.Add(label);
        return label;
    }

    private ActionButton AddButton(FlowLayoutPanel flow, string text, Action action, int width = 0)
    {
        var b = new ActionButton {
            Text = text, Font = WordwellFonts.Get("Segoe UI", 10), Height = 32,
            Width = width > 0 ? width : Math.Max(70, TextRenderer.MeasureText(text, WordwellFonts.Get("Segoe UI", 10)).Width + 18),
            Margin = new Padding(0, 0, 6, 6)
        };
        StyleButton(b);
        b.Click += (_, _) => action();
        flow.Controls.Add(b);
        return b;
    }

    private int ContentWidth => Math.Max(180, content.ClientSize.Width - content.Padding.Horizontal - 20);
    private int SideWidth => Math.Max(130, sidebar.ClientSize.Width - sidebar.Padding.Horizontal - 20);
    private void LabelSmall(FlowLayoutPanel flow, string text, int width) =>
        AddLabel(flow, text, WordwellFonts.Get("Segoe UI", 9, FontStyle.Bold), colors.Muted, width, 6);

    public void ShowWord(string value)
    {
        value = value.Trim().ToLowerInvariant();
        if (!dictionary.Contains(value)) return;
        word = value;
        mode = "word";
        senseLimit = 6;
        changing = true;
        search.Text = value;
        search.SelectionStart = search.TextLength;
        changing = false;
        HideSuggestions();
        renderedView = "";
        Render();
    }

    public void OpenQuery(string value)
    {
        if (dictionary.Contains(value)) ShowWord(value);
        else if (!string.IsNullOrWhiteSpace(value))
        {
            changing = true;
            search.Text = value;
            search.SelectionStart = search.TextLength;
            changing = false;
            SearchChanged();
        }
    }

    internal bool TestCurrent(string expected) =>
        mode == "word" && word == expected && content.Controls.Count > 4;

    internal bool TestScrollingAndKeys()
    {
        renderingPreview = true;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(-10000, -10000);
        ShowInTaskbar = false;
        Show();
        Application.DoEvents();
        ShowWord("break");
        senseLimit = int.MaxValue;
        Render();
        Application.DoEvents();
        bool scrollable = contentViewport.MaximumOffset > 0;
        bool wheelWorks = RouteWheel(-120, contentViewport.PointToScreen(new Point(20, 20))) &&
            contentViewport.ScrollOffset > 0;
        contentViewport.TestScrollBarKey(Keys.Home);
        contentViewport.TestScrollBarKey(Keys.End);
        bool endVisible = contentViewport.ScrollOffset == contentViewport.MaximumOffset && contentViewport.LastItemVisible;
        contentViewport.TestScrollBarKey(Keys.Home);
        contentViewport.ScrollToOffset(300);
        Application.DoEvents();
        int before = contentViewport.ScrollOffset;
        Render();
        Application.DoEvents();
        bool preserved = before > 0 && contentViewport.ScrollOffset == before;
        ShowWord("niche");
        bool reset = contentViewport.ScrollOffset == 0;
        search.Text = "run";
        var matches = dictionary.Suggest("run");
        bool down = search.TestNavigationKey(Keys.Down);
        bool enter = search.TestNavigationKey(Keys.Enter);
        bool chosen = matches.Length > 1 && TestCurrent(matches[1]);
        Hide();
        return scrollable && wheelWorks && endVisible && preserved && reset && down && enter && chosen;
    }

    internal void RenderLongPreview(string file, bool store = false)
    {
        renderingPreview = true;
        if (store) ClientSize = new Size(1366, 768);
        StartPosition = FormStartPosition.Manual;
        Location = new Point(-10000, -10000);
        ShowInTaskbar = false;
        Show();
        Application.DoEvents();
        ShowWord(store && settings.Theme == "Light" ? "eloquent" : "run");
        senseLimit = int.MaxValue;
        Render();
        Application.DoEvents();
        void Capture(string target)
        {
            using var bitmap = new Bitmap(Width, Height);
            using var graphics = Graphics.FromImage(bitmap);
            var dc = graphics.GetHdc();
            try { if (!Native.PrintWindow(Handle, dc, 2)) throw new InvalidOperationException("Could not capture the entry."); }
            finally { graphics.ReleaseHdc(dc); }
            bitmap.Save(target, System.Drawing.Imaging.ImageFormat.Png);
        }
        Capture(file);
        contentViewport.ScrollToOffset(700);
        Application.DoEvents();
        Capture(Path.ChangeExtension(file, "scrolled.png"));
        Hide();
    }

    internal bool TestNavigation()
    {
        mode = "saved";
        Render();
        bool saved = content.Controls.Count > 1;
        mode = "browse"; letter = "b"; limit = 50;
        Render();
        bool browse = content.Controls.Count > 3;
        ShowWord("eloquent");
        return saved && browse && TestCurrent("eloquent");
    }

    protected override bool ShowWithoutActivation => renderingPreview || base.ShowWithoutActivation;

    internal void RenderPreview(string file)
    {
        renderingPreview = true;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(-10000, -10000);
        ShowInTaskbar = false;
        Show();
        Application.DoEvents();
        PerformLayout();
        Render();
        Application.DoEvents();
        using var bitmap = new Bitmap(Width, Height);
        DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
        bitmap.Save(file, System.Drawing.Imaging.ImageFormat.Png);
        search.Text = "wim";
        Application.DoEvents();
        if (!suggestions.Visible || suggestions.Items.Count == 0 ||
            Controls.GetChildIndex(suggestions) >= Controls.GetChildIndex(root) ||
            suggestions.Width != searchFrame.Width)
            throw new InvalidOperationException("Suggestion overlay is not visible above the app content.");
        using var overlay = new Bitmap(Width, Height);
        using (var graphics = Graphics.FromImage(overlay))
        {
            var dc = graphics.GetHdc();
            try { if (!Native.PrintWindow(Handle, dc, 2)) throw new InvalidOperationException("Could not capture the search overlay."); }
            finally { graphics.ReleaseHdc(dc); }
        }
        overlay.Save(Path.ChangeExtension(file, "suggestions.png"), System.Drawing.Imaging.ImageFormat.Png);
        Hide();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Native.SetCaptionTheme(Handle, settings.IsDark());
        BeginInvoke(() => { if (!IsDisposed) { PerformLayout(); Render(); } });
    }

    private void SearchChanged()
    {
        if (changing) return;
        suggestionChosen = false;
        var matches = dictionary.Suggest(search.Text.Trim().ToLowerInvariant());
        suggestions.Items.Clear();
        suggestions.Items.AddRange(matches.Take(5).ToArray());
        if (matches.Length == 0) { HideSuggestions(); return; }
        suggestions.SelectedIndex = 0;
        if (!IsHandleCreated) return;
        var origin = PointToClient(searchFrame.PointToScreen(new Point(0, searchFrame.Height + 3)));
        suggestions.Bounds = new Rectangle(origin, new Size(searchFrame.Width, suggestions.Items.Count * suggestions.ItemHeight + 2));
        suggestions.Visible = true;
        suggestions.BringToFront();
    }

    private void HideSuggestions()
    {
        suggestions.Visible = false;
        suggestions.Items.Clear();
        suggestionChosen = false;
    }

    private void Submit()
    {
        var query = search.Text.Trim().ToLowerInvariant();
        if (suggestionChosen && suggestions.SelectedItem is string chosen) ShowWord(chosen);
        else if (dictionary.Contains(query)) ShowWord(query);
        else if (suggestions.SelectedItem is string selected) ShowWord(selected);
        else if (query.Length > 0)
        {
            mode = "missing";
            HideSuggestions();
            Render();
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.L)) { search.Focus(); search.SelectAll(); return true; }
        if (keyData == Keys.Escape && suggestions.Visible) { HideSuggestions(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private bool HandleSearchNavigation(Keys key)
    {
        if (key == Keys.Enter) { Submit(); return true; }
        if (key == Keys.Escape && suggestions.Visible) { HideSuggestions(); return true; }
        if (suggestions.Visible && suggestions.Items.Count > 0 &&
            key is Keys.Down or Keys.Up or Keys.PageDown or Keys.PageUp)
        {
            int step = key is Keys.PageDown or Keys.PageUp ? 5 : 1;
            if (key is Keys.Up or Keys.PageUp) step = -step;
            suggestions.SelectedIndex = Math.Clamp(suggestions.SelectedIndex + step, 0, suggestions.Items.Count - 1);
            suggestionChosen = true;
            return true;
        }
        if (key is Keys.PageDown or Keys.PageUp && contentViewport.MaximumOffset > 0)
        {
            contentViewport.ScrollToOffset(contentViewport.ScrollOffset + (key == Keys.PageDown ? 1 : -1) * contentViewport.ClientSize.Height * 4 / 5);
            return true;
        }
        return false;
    }

    public bool PreFilterMessage(ref Message message)
    {
        const int mouseWheel = 0x020A;
        if (message.Msg != mouseWheel || !Visible || !ContainsFocus) return false;
        int delta = unchecked((short)((long)message.WParam >> 16));
        return RouteWheel(delta, Cursor.Position);
    }

    private bool RouteWheel(int delta, Point position)
    {
        DictionaryViewport? target =
            contentViewport.RectangleToScreen(contentViewport.ClientRectangle).Contains(position) ? contentViewport :
            sidebarViewport.RectangleToScreen(sidebarViewport.ClientRectangle).Contains(position) ? sidebarViewport : null;
        if (target == null || target.MaximumOffset == 0) return false;
        wheelRemainder += delta;
        int notches = wheelRemainder / 120;
        wheelRemainder %= 120;
        int lines = SystemInformation.MouseWheelScrollLines;
        if (notches != 0 && lines != 0)
        {
            int distance = lines < 0 ? target.ClientSize.Height * 4 / 5 : lines * Font.Height;
            target.ScrollToOffset(target.ScrollOffset - notches * distance);
        }
        return true;
    }

    private void Render()
    {
        if (!initialized) return;
        string nextView = mode + ":" + (mode == "word" ? word : mode == "browse" ? letter : "");
        int offset = renderedView == nextView ? contentViewport.ScrollOffset : 0;
        renderedView = nextView;
        contentViewport.ScrollToOffset(0);
        content.SuspendLayout();
        sidebar.SuspendLayout();
        try { RenderCore(); }
        finally
        {
            content.ResumeLayout(true);
            sidebar.ResumeLayout(true);
            content.PerformLayout();
            contentViewport.RefreshExtent();
            sidebarViewport.RefreshExtent();
            contentViewport.ScrollToOffset(offset);
            content.Invalidate(true);
            sidebar.Invalidate(true);
        }
    }

    private void RenderCore()
    {
        ClearFlow(content);
        savedNav.Text = "Saved (" + settings.Saved.Count + ")";
        dictionaryNav.ButtonBorder = mode == "saved" ? colors.Line : colors.Highlight;
        savedNav.ButtonBorder = mode == "saved" ? colors.Highlight : colors.Line;
        dictionaryNav.Invalidate();
        savedNav.Invalidate();
        if (mode == "word") RenderWord();
        else if (mode == "saved")
        {
            LabelSmall(content, "YOUR COLLECTION", ContentWidth);
            AddLabel(content, "Saved words", WordwellFonts.Get("Georgia", 26), colors.Ink, ContentWidth);
            if (settings.Saved.Count == 0)
                AddLabel(content, "Save words from their dictionary entries to find them here.", WordwellFonts.Get("Segoe UI", 11), colors.Muted, ContentWidth);
            else RenderList(settings.Saved, false);
        }
        else if (mode == "browse")
        {
            var list = dictionary.Words.Where(w => w[0] == letter[0]).ToList();
            LabelSmall(content, "BROWSE DICTIONARY", ContentWidth);
            AddLabel(content, letter.ToUpperInvariant(), WordwellFonts.Get("Georgia", 26), colors.Ink, ContentWidth);
            AddLabel(content, list.Count.ToString("N0") + " entries", WordwellFonts.Get("Segoe UI", 10), colors.Muted, ContentWidth);
            RenderList(list.Take(limit), true);
            if (list.Count > limit) AddButton(content, "Show more", () => { limit += 50; Render(); });
        }
        else
        {
            LabelSmall(content, "SEARCH RESULTS", ContentWidth);
            AddLabel(content, "No exact match", WordwellFonts.Get("Georgia", 26), colors.Ink, ContentWidth);
            AddLabel(content, "Try another spelling.", WordwellFonts.Get("Segoe UI", 11), colors.Muted, ContentWidth);
        }
        var stamp = (colors, SideWidth);
        if (sidebarStamp != stamp)
        {
            ClearFlow(sidebar);
            RenderSidebar();
            sidebarStamp = stamp;
        }
    }

    private void RenderWord()
    {
        var senses = dictionary.Lookup(word);
        if (senses.Length == 0) return;
        LabelSmall(content, "DICTIONARY ENTRY", ContentWidth);
        string heading = char.ToUpperInvariant(word[0]) + word[1..];
        AddLabel(content, heading, WordwellFonts.Get("Georgia", 30), colors.Ink, ContentWidth, 8);
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = colors.Paper, Margin = new Padding(0, 0, 0, 10) };
        content.Controls.Add(actions);
        bool saved = settings.Saved.Contains(word);
        AddButton(actions, saved ? "★ Saved" : "☆ Save word", () => {
            var previous = new List<string>(settings.Saved);
            if (settings.Saved.Contains(word)) settings.Saved.Remove(word); else settings.Saved.Insert(0, word);
            if (!settings.Save())
            {
                settings.Saved = previous;
                MessageBox.Show("Could not save your words to this device.", "Wordwell");
            }
            Render();
        });
        AddButton(actions, "Listen", () => Speak(word));
        AddButton(actions, "Copy", () => Copy(word + " — " + senses[0].Definition));
        for (int i = 0; i < Math.Min(senses.Length, senseLimit); i++)
        {
            var s = senses[i];
            AddLabel(content, s.Part + " · " + (i + 1), WordwellFonts.Get("Georgia", 13, FontStyle.Italic), colors.Accent, ContentWidth, 3);
            AddLabel(content, s.Definition, WordwellFonts.Get("Segoe UI", 12), colors.Ink, ContentWidth, 5);
            foreach (var example in s.Examples.Take(2))
                AddLabel(content, "“" + example + "”", WordwellFonts.Get("Georgia", 11, FontStyle.Italic), colors.Muted, ContentWidth, 6);
            AddLabel(content, " ", WordwellFonts.Get("Segoe UI", 3), colors.Muted, ContentWidth, 2);
        }
        if (senses.Length > senseLimit) AddButton(content, "Show all " + senses.Length + " meanings", () => { senseLimit = senses.Length; Render(); });
        var related = senses.SelectMany(s => s.Synonyms).Distinct().Where(dictionary.Contains).Take(14).ToArray();
        if (related.Length > 0)
        {
            LabelSmall(content, "RELATED WORDS", ContentWidth);
            var chips = new FlowLayoutPanel { AutoSize = true, MaximumSize = new Size(ContentWidth, 0), WrapContents = true, BackColor = colors.Paper };
            content.Controls.Add(chips);
            foreach (string r in related) AddButton(chips, r, () => ShowWord(r));
        }
    }

    private void RenderList(IEnumerable<string> list, bool browsing)
    {
        foreach (string w in list)
        {
            var b = AddButton(content, w + "  →", () => ShowWord(w), ContentWidth);
            b.Height = 30;
            b.LeftAligned = true;
            b.Margin = new Padding(0, 0, 0, 3);
        }
    }

    private void RenderSidebar()
    {
        int width = SideWidth;
        CardFlowPanel MakeCard(Color background)
        {
            int cardWidth = width + 18;
            var card = new CardFlowPanel {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(cardWidth, 0), MaximumSize = new Size(cardWidth, 0),
                FlowDirection = FlowDirection.TopDown, WrapContents = false,
                Padding = new Padding(15), Margin = new Padding(0, 0, 0, 14),
                BackColor = background, BorderColor = colors.Line
            };
            sidebar.Controls.Add(card);
            return card;
        }
        int inner = width - 12;
        var dayCard = MakeCard(colors.Day);
        dayCard.BorderColor = colors.Highlight;
        var cream = ColorTranslator.FromHtml("#F3EEE3");
        AddLabel(dayCard, "WORD OF THE DAY", WordwellFonts.Get("Segoe UI", 9, FontStyle.Bold), ColorTranslator.FromHtml("#f18a5e"), inner, 6);
        AddLabel(dayCard, char.ToUpperInvariant(dayWord[0]) + dayWord[1..], WordwellFonts.Get("Georgia", 21), cream, inner);
        var day = dictionary.Lookup(dayWord);
        if (day.Length > 0) AddLabel(dayCard, day[0].Definition, WordwellFonts.Get("Segoe UI", 10), cream, inner);
        var explore = AddButton(dayCard, "Explore word →", () => ShowWord(dayWord));
        explore.ButtonFill = colors.Highlight;
        explore.ButtonInk = Color.FromArgb(17,17,17);
        explore.ButtonBorder = colors.Highlight;
        var browseCard = MakeCard(colors.Paper);
        LabelSmall(browseCard, "EXPLORE", inner);
        AddLabel(browseCard, "Browse A–Z", WordwellFonts.Get("Georgia", 19), colors.Ink, inner);
        var grid = new TableLayoutPanel {
            Width = inner, Height = 140, ColumnCount = 7, RowCount = 4,
            Margin = new Padding(0), BackColor = colors.Paper
        };
        for (int i = 0; i < 7; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 7));
        for (int i = 0; i < 4; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
        foreach (char c in "abcdefghijklmnopqrstuvwxyz")
        {
            var b = new ActionButton { Text = char.ToUpperInvariant(c).ToString(), Dock = DockStyle.Fill, Margin = new Padding(2), Font = WordwellFonts.Get("Segoe UI", 9) };
            StyleButton(b);
            b.Click += (_, _) => { letter = c.ToString(); mode = "browse"; limit = 50; HideSuggestions(); Render(); };
            int n = c - 'a';
            grid.Controls.Add(b, n % 7, n / 7);
        }
        browseCard.Controls.Add(grid);
    }

    private static void Copy(string text)
    {
        try { Clipboard.SetText(text); }
        catch { MessageBox.Show("Could not copy to the clipboard.", "Wordwell"); }
    }

    private static void Speak(string text)
    {
        Task.Run(() => {
            object? voice = null;
            try {
                var type = Type.GetTypeFromProgID("SAPI.SpVoice");
                if (type == null) return;
                voice = Activator.CreateInstance(type);
                if (voice != null) type.InvokeMember("Speak", System.Reflection.BindingFlags.InvokeMethod, null, voice, [text]);
            } catch { }
            finally { if (voice != null && System.Runtime.InteropServices.Marshal.IsComObject(voice))
                System.Runtime.InteropServices.Marshal.ReleaseComObject(voice); }
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { Application.RemoveMessageFilter(this); resizeTimer.Dispose(); themeMenu.Dispose(); ownedIcon?.Dispose(); }
        base.Dispose(disposing);
    }
}
