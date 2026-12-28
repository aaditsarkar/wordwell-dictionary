namespace WordwellDesktop;

internal sealed class FullForm : Form
{
    private readonly DictionaryStore dictionary;
    private readonly DesktopSettings settings;
    private readonly TableLayoutPanel root = new(), body = new();
    private readonly FlowLayoutPanel toolbar = new(), content = new(), sidebar = new();
    private readonly Panel hero = new(), header = new();
    private readonly Label brand = new(), title = new(), subtitle = new(), footer = new();
    private readonly TextBox search = new();
    private readonly ListBox suggestions = new();
    private readonly ComboBox theme = new();
    private readonly ActionButton dictionaryNav = new(), savedNav = new(), quick = new(), searchButton = new();
    private readonly System.Windows.Forms.Timer resizeTimer = new() { Interval = 160 };
    private Palette colors;
    private string mode = "word", word = "eloquent", letter = "a";
    private int limit = 50, senseLimit = 6;
    private bool changing, initialized;
    private bool renderingPreview;
    private readonly string dayWord;
    public event Action? QuickRequested;

    public FullForm(DictionaryStore dictionary, DesktopSettings settings)
    {
        this.dictionary = dictionary;
        this.settings = settings;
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
        root.Padding = new Padding(22, 14, 22, 8);
        root.ColumnCount = 1;
        root.RowCount = 5;
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 132));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        Controls.Add(root);

        header.Dock = DockStyle.Fill;
        brand.Text = "Wordwell";
        brand.Font = new Font("Georgia", 19, FontStyle.Bold);
        brand.AutoSize = true;
        brand.Location = new Point(0, 5);
        header.Controls.Add(brand);
        toolbar.FlowDirection = FlowDirection.LeftToRight;
        toolbar.WrapContents = false;
        toolbar.AutoSize = true;
        toolbar.Location = new Point(165, 5);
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
        theme.DropDownStyle = ComboBoxStyle.DropDownList;
        theme.Items.AddRange(["System", "Light", "Dark"]);
        theme.Width = 95;
        theme.Top = 7;
        theme.AccessibleName = "Color theme";
        theme.SelectedItem = settings.Theme;
        theme.SelectedIndexChanged += (_, _) => {
            if (theme.SelectedItem is not string value) return;
            settings.Theme = value;
            settings.Save();
            ApplyTheme();
            Render();
        };
        header.Controls.Add(theme);
        header.Resize += (_, _) => theme.Left = header.ClientSize.Width - theme.Width;
        root.Controls.Add(header, 0, 0);

        hero.Dock = DockStyle.Fill;
        title.Text = "A world of words.";
        title.Font = new Font("Georgia", 29, FontStyle.Regular);
        title.AutoSize = true;
        title.Location = new Point(0, 1);
        subtitle.Text = "Discover definitions, explore synonyms, and build your vocabulary.";
        subtitle.Font = new Font("Segoe UI", 10);
        subtitle.AutoSize = true;
        subtitle.Location = new Point(2, 52);
        search.Font = new Font("Segoe UI", 13);
        search.PlaceholderText = "Search for a word…";
        search.AccessibleName = "Search dictionary";
        search.Location = new Point(2, 83);
        search.Width = 430;
        search.Height = 32;
        search.TextChanged += (_, _) => SearchChanged();
        searchButton.Text = "Search";
        searchButton.Size = new Size(85, 33);
        searchButton.Location = new Point(440, 82);
        searchButton.Click += (_, _) => Submit();
        hero.Controls.AddRange([title, subtitle, search, searchButton]);
        hero.Resize += (_, _) => {
            search.Width = Math.Max(160, Math.Min(530, hero.ClientSize.Width - 94));
            searchButton.Left = search.Right + 7;
        };
        root.Controls.Add(hero, 0, 1);
        suggestions.Dock = DockStyle.Fill;
        suggestions.IntegralHeight = false;
        suggestions.Font = new Font("Segoe UI", 11);
        suggestions.AccessibleName = "Suggested words";
        suggestions.MouseClick += (_, _) => { if (suggestions.SelectedItem is string w) ShowWord(w); };
        root.Controls.Add(suggestions, 0, 2);

        body.Dock = DockStyle.Fill;
        body.ColumnCount = 2;
        body.RowCount = 1;
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 69));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        foreach (var flow in new[] { content, sidebar })
        {
            flow.Dock = DockStyle.Fill;
            flow.FlowDirection = FlowDirection.TopDown;
            flow.WrapContents = false;
            flow.AutoScroll = true;
            flow.Padding = new Padding(18);
            flow.Margin = new Padding(0, 0, 12, 0);
        }
        sidebar.Margin = new Padding(0);
        body.Controls.Add(content, 0, 0);
        body.Controls.Add(sidebar, 1, 0);
        root.Controls.Add(body, 0, 3);
        footer.Text = "Wordwell  ·  English definitions from Princeton WordNet";
        footer.Font = new Font("Segoe UI", 9);
        footer.Dock = DockStyle.Fill;
        footer.TextAlign = ContentAlignment.MiddleLeft;
        root.Controls.Add(footer, 0, 4);
        resizeTimer.Tick += (_, _) => { resizeTimer.Stop(); if (initialized) Render(); };
        Resize += (_, _) => { if (initialized) { resizeTimer.Stop(); resizeTimer.Start(); } };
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
    }

    private void ApplyTheme()
    {
        colors = Palette.For(settings.IsDark());
        BackColor = colors.Background;
        ForeColor = colors.Ink;
        foreach (Control c in new Control[] { root, header, hero, body, footer, brand, title, subtitle })
        { c.BackColor = colors.Background; c.ForeColor = colors.Ink; }
        brand.ForeColor = colors.Accent;
        subtitle.ForeColor = footer.ForeColor = colors.Muted;
        foreach (Control c in new Control[] { content, sidebar, search, suggestions, theme })
        { c.BackColor = colors.Paper; c.ForeColor = colors.Ink; }
        foreach (var b in new[] { dictionaryNav, savedNav, quick, searchButton })
            StyleButton(b, b == searchButton);
    }

    private void StyleButton(ActionButton b, bool primary = false)
    {
        b.ButtonFill = primary ? colors.Accent : colors.Soft;
        b.ButtonInk = primary ? colors.Paper : colors.Accent;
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
            Text = text, Font = new Font("Segoe UI", 10), Height = 32,
            Width = width > 0 ? width : Math.Max(70, TextRenderer.MeasureText(text, new Font("Segoe UI", 10)).Width + 18),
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
        AddLabel(flow, text, new Font("Segoe UI", 9, FontStyle.Bold), colors.Muted, width, 6);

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
        Hide();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        BeginInvoke(() => { if (!IsDisposed) { PerformLayout(); Render(); } });
    }

    private void SearchChanged()
    {
        if (changing) return;
        var matches = dictionary.Suggest(search.Text.Trim().ToLowerInvariant());
        suggestions.Items.Clear();
        suggestions.Items.AddRange(matches);
        if (matches.Length == 0) { HideSuggestions(); return; }
        suggestions.SelectedIndex = 0;
        root.RowStyles[2].Height = Math.Min(5, matches.Length) * 23 + 5;
    }

    private void HideSuggestions()
    {
        root.RowStyles[2].Height = 0;
        suggestions.Items.Clear();
    }

    private void Submit()
    {
        var query = search.Text.Trim().ToLowerInvariant();
        if (dictionary.Contains(query)) ShowWord(query);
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
        if (keyData == Keys.Enter && search.Focused) { Submit(); return true; }
        if (keyData == Keys.Escape && root.RowStyles[2].Height > 0) { HideSuggestions(); return true; }
        if ((keyData == Keys.Down || keyData == Keys.Up) && search.Focused && suggestions.Items.Count > 0)
        {
            suggestions.SelectedIndex = Math.Clamp(suggestions.SelectedIndex + (keyData == Keys.Down ? 1 : -1), 0, suggestions.Items.Count - 1);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void Render()
    {
        if (!initialized) return;
        ClearFlow(content);
        ClearFlow(sidebar);
        savedNav.Text = "Saved (" + settings.Saved.Count + ")";
        if (mode == "word") RenderWord();
        else if (mode == "saved")
        {
            LabelSmall(content, "YOUR COLLECTION", ContentWidth);
            AddLabel(content, "Saved words", new Font("Georgia", 26), colors.Ink, ContentWidth);
            if (settings.Saved.Count == 0)
                AddLabel(content, "Save words from their dictionary entries to find them here.", new Font("Segoe UI", 11), colors.Muted, ContentWidth);
            else RenderList(settings.Saved, false);
        }
        else if (mode == "browse")
        {
            var list = dictionary.Words.Where(w => w[0] == letter[0]).ToList();
            LabelSmall(content, "BROWSE DICTIONARY", ContentWidth);
            AddLabel(content, letter.ToUpperInvariant(), new Font("Georgia", 26), colors.Ink, ContentWidth);
            AddLabel(content, list.Count.ToString("N0") + " entries", new Font("Segoe UI", 10), colors.Muted, ContentWidth);
            RenderList(list.Take(limit), true);
            if (list.Count > limit) AddButton(content, "Show more", () => { limit += 50; Render(); });
        }
        else
        {
            LabelSmall(content, "SEARCH RESULTS", ContentWidth);
            AddLabel(content, "No exact match", new Font("Georgia", 26), colors.Ink, ContentWidth);
            AddLabel(content, "Try another spelling.", new Font("Segoe UI", 11), colors.Muted, ContentWidth);
        }
        RenderSidebar();
    }

    private void RenderWord()
    {
        var senses = dictionary.Lookup(word);
        if (senses.Length == 0) return;
        LabelSmall(content, "DICTIONARY ENTRY", ContentWidth);
        string heading = char.ToUpperInvariant(word[0]) + word[1..];
        AddLabel(content, heading, new Font("Georgia", 30), colors.Ink, ContentWidth, 8);
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = colors.Paper, Margin = new Padding(0, 0, 0, 10) };
        content.Controls.Add(actions);
        bool saved = settings.Saved.Contains(word);
        AddButton(actions, saved ? "★ Saved" : "☆ Save word", () => {
            if (settings.Saved.Contains(word)) settings.Saved.Remove(word); else settings.Saved.Insert(0, word);
            if (!settings.Save()) MessageBox.Show("Could not save your words to this device.", "Wordwell");
            Render();
        });
        AddButton(actions, "Listen", () => Speak(word));
        AddButton(actions, "Copy", () => Copy(word + " — " + senses[0].Definition));
        for (int i = 0; i < Math.Min(senses.Length, senseLimit); i++)
        {
            var s = senses[i];
            AddLabel(content, s.Part + " · " + (i + 1), new Font("Georgia", 13, FontStyle.Italic), colors.Accent, ContentWidth, 3);
            AddLabel(content, s.Definition, new Font("Segoe UI", 12), colors.Ink, ContentWidth, 5);
            foreach (var example in s.Examples.Take(2))
                AddLabel(content, "“" + example + "”", new Font("Georgia", 11, FontStyle.Italic), colors.Muted, ContentWidth, 6);
            AddLabel(content, " ", new Font("Segoe UI", 3), colors.Muted, ContentWidth, 2);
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
            b.Margin = new Padding(0, 0, 0, 3);
        }
    }

    private void RenderSidebar()
    {
        int width = SideWidth;
        LabelSmall(sidebar, "WORD OF THE DAY", width);
        AddLabel(sidebar, char.ToUpperInvariant(dayWord[0]) + dayWord[1..], new Font("Georgia", 21), colors.Accent, width);
        var day = dictionary.Lookup(dayWord);
        if (day.Length > 0) AddLabel(sidebar, day[0].Definition, new Font("Segoe UI", 10), colors.Ink, width);
        AddButton(sidebar, "Explore word →", () => ShowWord(dayWord));
        AddLabel(sidebar, " ", new Font("Segoe UI", 5), colors.Muted, width, 3);
        LabelSmall(sidebar, "EXPLORE", width);
        AddLabel(sidebar, "Browse A–Z", new Font("Georgia", 19), colors.Ink, width);
        var grid = new TableLayoutPanel {
            Width = width, Height = 140, ColumnCount = 7, RowCount = 4,
            Margin = new Padding(0), BackColor = colors.Paper
        };
        for (int i = 0; i < 7; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 7));
        for (int i = 0; i < 4; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
        foreach (char c in "abcdefghijklmnopqrstuvwxyz")
        {
            var b = new ActionButton { Text = char.ToUpperInvariant(c).ToString(), Dock = DockStyle.Fill, Margin = new Padding(2), Font = new Font("Segoe UI", 9) };
            StyleButton(b);
            b.Click += (_, _) => { letter = c.ToString(); mode = "browse"; limit = 50; HideSuggestions(); Render(); };
            int n = c - 'a';
            grid.Controls.Add(b, n % 7, n / 7);
        }
        sidebar.Controls.Add(grid);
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
        if (disposing) resizeTimer.Dispose();
        base.Dispose(disposing);
    }
}
