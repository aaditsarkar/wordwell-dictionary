using System.Drawing.Drawing2D;

namespace WordwellDesktop;

// Keeps the content and its themed scrollbar inside a fixed, clipped viewport.
internal sealed class DictionaryViewport : Panel
{
    private readonly FlowLayoutPanel flow;
    private readonly RoundedScrollBar bar = new();
    private int offset, extent;
    private bool updating;
    internal int ScrollOffset => offset;
    internal int MaximumOffset => Math.Max(0, extent - ClientSize.Height);
    internal bool LastItemVisible => flow.Controls.Count > 0 &&
        flow.Controls[flow.Controls.Count - 1].Bottom <= offset + ClientSize.Height;
    internal void TestScrollBarKey(Keys key) => bar.TestKey(key);

    internal DictionaryViewport(FlowLayoutPanel flow)
    {
        this.flow = flow;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        flow.AutoScroll = false;
        flow.Dock = DockStyle.None;
        flow.Margin = Padding.Empty;
        Controls.Add(flow);
        Controls.Add(bar);
        bar.BringToFront();
        bar.AccessibleName = "Scroll dictionary";
        bar.OffsetRequested += ScrollToOffset;
        Resize += (_, _) => RefreshExtent();
    }

    internal void SetPalette(Palette palette, bool sidebar = false)
    {
        BackColor = flow.BackColor = sidebar ? palette.Background : palette.Paper;
        bar.SetPalette(palette, BackColor);
    }

    internal void RefreshExtent()
    {
        if (updating || ClientSize.Width < 30 || ClientSize.Height < 1) return;
        updating = true;
        try
        {
            const int gutter = 20;
            int width = Math.Max(1, ClientSize.Width - gutter);
            flow.Width = width;
            flow.PerformLayout();
            int bottom = 0;
            foreach (Control child in flow.Controls)
            {
                bottom = Math.Max(bottom, child.Bottom + child.Margin.Bottom);
                WireFocus(child);
            }
            extent = Math.Max(ClientSize.Height, bottom + flow.Padding.Bottom);
            offset = Math.Clamp(offset, 0, MaximumOffset);
            flow.SetBounds(0, -offset, width, extent);
            bar.SetBounds(ClientSize.Width - 15, 7, 12, Math.Max(1, ClientSize.Height - 14));
            bar.Visible = MaximumOffset > 0;
            bar.UpdateRange(offset, MaximumOffset, ClientSize.Height);
            bar.BringToFront();
        }
        finally { updating = false; }
    }

    private void WireFocus(Control child)
    {
        if (child.TabStop)
        {
            child.Enter -= RevealFocused;
            child.Enter += RevealFocused;
        }
        foreach (Control nested in child.Controls) WireFocus(nested);
    }

    private void RevealFocused(object? sender, EventArgs e)
    {
        if (sender is not Control child || !IsHandleCreated || !child.IsHandleCreated) return;
        var top = PointToClient(child.PointToScreen(Point.Empty)).Y;
        int bottom = top + child.Height;
        if (top < 0) ScrollToOffset(offset + top - 4);
        else if (bottom > ClientSize.Height) ScrollToOffset(offset + bottom - ClientSize.Height + 4);
    }

    internal void ScrollToOffset(int value)
    {
        int next = Math.Clamp(value, 0, MaximumOffset);
        if (next == offset) return;
        offset = next;
        flow.Top = -offset;
        bar.UpdateRange(offset, MaximumOffset, ClientSize.Height);
        Invalidate(true);
    }
}

internal sealed class RoundedScrollBar : Control
{
    private Color track = Color.Gray, thumb = Color.DarkOrange, active = Color.Orange;
    private int offset, maximum, page, dragStartY, dragStartOffset;
    private bool dragging, hovering;
    internal event Action<int>? OffsetRequested;

    internal RoundedScrollBar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        TabStop = true;
        AccessibleRole = AccessibleRole.ScrollBar;
        Cursor = Cursors.Hand;
    }

    internal void SetPalette(Palette p, Color background)
    {
        BackColor = background;
        track = p.Soft;
        thumb = p.Accent;
        active = p.Highlight;
        Invalidate();
    }

    internal void UpdateRange(int value, int max, int visible)
    {
        offset = value; maximum = max; page = visible;
        Invalidate();
    }

    private RectangleF ThumbBounds
    {
        get
        {
            float height = ClientSize.Height;
            float length = Math.Min(height, Math.Max(24f, height * page / Math.Max(1, page + maximum)));
            float top = maximum == 0 ? 0 : (height - length) * offset / maximum;
            return new RectangleF(2, top, Math.Max(1, ClientSize.Width - 4), length);
        }
    }

    private static GraphicsPath Capsule(RectangleF r)
    {
        var path = new GraphicsPath();
        float d = Math.Min(r.Width, r.Height);
        if (d < 1) return path;
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var trackPath = Capsule(new RectangleF(2, 0, Math.Max(1, Width - 4), Height));
        using var thumbPath = Capsule(ThumbBounds);
        using var trackBrush = new SolidBrush(track);
        using var thumbBrush = new SolidBrush(dragging || hovering || Focused ? active : thumb);
        e.Graphics.FillPath(trackBrush, trackPath);
        e.Graphics.FillPath(thumbBrush, thumbPath);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        var rect = ThumbBounds;
        if (e.Y >= rect.Top && e.Y <= rect.Bottom)
        {
            dragging = true; dragStartY = e.Y; dragStartOffset = offset; Capture = true;
        }
        else OffsetRequested?.Invoke(offset + (e.Y < rect.Top ? -page : page));
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!dragging) return;
        float travel = Height - ThumbBounds.Height;
        if (travel > 0) OffsetRequested?.Invoke(dragStartOffset + (int)Math.Round((e.Y - dragStartY) * maximum / travel));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        dragging = false; Capture = false; Invalidate();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture) { dragging = false; Invalidate(); }
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovering = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovering = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        int? next = e.KeyCode switch {
            Keys.Up => offset - Font.Height * 3, Keys.Down => offset + Font.Height * 3,
            Keys.PageUp => offset - page, Keys.PageDown => offset + page,
            Keys.Home => 0, Keys.End => maximum, _ => null
        };
        if (next.HasValue) { OffsetRequested?.Invoke(next.Value); e.Handled = e.SuppressKeyPress = true; }
        else base.OnKeyDown(e);
    }
    internal void TestKey(Keys key) => OnKeyDown(new KeyEventArgs(key));
}
