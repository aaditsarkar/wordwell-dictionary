using System.Drawing.Drawing2D;

namespace WordwellDesktop;

// Fonts used by the dictionary are shared across rendered entries.
internal static class WordwellFonts
{
    private static readonly Dictionary<(string Family, float Size, FontStyle Style), Font> Cache = new();
    internal static Font Get(string family, float size, FontStyle style = FontStyle.Regular)
    {
        var key = (family, size, style);
        if (!Cache.TryGetValue(key, out var font)) Cache[key] = font = new Font(family, size, style);
        return font;
    }
}

internal static class Visuals
{
    internal static GraphicsPath Round(Rectangle r, int radius)
    {
        var path = new GraphicsPath();
        int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 1) { path.AddRectangle(r); return path; }
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
    internal static void PaintCard(Graphics g, Rectangle bounds, Color fill, Color border, int radius)
    {
        if (bounds.Width < 2 || bounds.Height < 2) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        bounds.Width--; bounds.Height--;
        using var path = Round(bounds, radius);
        using var brush = new SolidBrush(fill);
        using var pen = new Pen(border);
        g.FillPath(brush, path);
        g.DrawPath(pen, path);
    }
}

internal sealed class RoundedPanel : Panel
{
    internal Color BorderColor = Color.Gray;
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? BackColor);
        Visuals.PaintCard(e.Graphics, ClientRectangle, BackColor, BorderColor, 11);
    }
}

internal sealed class CardFlowPanel : FlowLayoutPanel
{
    internal Color BorderColor = Color.Gray;
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? BackColor);
        Visuals.PaintCard(e.Graphics, ClientRectangle, BackColor, BorderColor, 15);
    }
}

internal sealed class DictionaryFlowPanel : FlowLayoutPanel
{
    internal DictionaryFlowPanel()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    }

    internal void ScrollToOffset(int offset)
    {
        int maximum = Math.Max(0, VerticalScroll.Maximum - VerticalScroll.LargeChange + 1);
        AutoScrollPosition = new Point(0, Math.Clamp(offset, 0, maximum));
    }

    internal int ScrollOffset => -AutoScrollPosition.Y;
}

internal sealed class DictionarySearchBox : TextBox
{
    internal Func<Keys, bool>? HandleNavigation;
    internal bool TestNavigationKey(Keys key)
    {
        var message = Message.Create(Handle, 0x0100, (IntPtr)(int)key, IntPtr.Zero);
        return PreProcessMessage(ref message);
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is Keys.Up or Keys.Down or Keys.Enter or Keys.Escape or Keys.PageUp or Keys.PageDown)
            if (HandleNavigation?.Invoke(keyData) == true) return true;
        return base.ProcessCmdKey(ref msg, keyData);
    }
}

internal sealed class BrandMark : Control
{
    public BrandMark() { Size = new Size(32, 32); TabStop = false; }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var shape = Visuals.Round(new Rectangle(0, 0, Width - 1, Height - 1), 9);
        using var orange = new SolidBrush(ColorTranslator.FromHtml("#D9541E"));
        g.FillPath(orange, shape);
        g.ScaleTransform(Width / 40f, Height / 40f);
        using var pen = new Pen(Color.FromArgb(17,17,17), 2f) { LineJoin = LineJoin.Round };
        using var book = new GraphicsPath();
        book.AddBezier(8, 12, 13, 11, 17, 12, 20, 15);
        book.AddBezier(20, 15, 23, 12, 27, 11, 32, 12);
        book.AddLine(32, 12, 32, 27);
        book.AddBezier(32, 27, 27, 26, 23, 27, 20, 30);
        book.AddBezier(20, 30, 17, 27, 13, 26, 8, 27);
        book.CloseFigure();
        g.DrawPath(pen, book);
        g.DrawLine(pen, 20, 15, 20, 30);
    }
}

internal sealed class SearchGlyph : Control
{
    public SearchGlyph() { Width = 23; TabStop = false; }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(ForeColor, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        int y = (Height - 16) / 2;
        g.DrawEllipse(pen, 2, y + 1, 11, 11);
        g.DrawLine(pen, 12, y + 11, 17, y + 16);
    }
}

internal sealed class PaletteMenuColors(Palette palette) : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground => palette.Paper;
    public override Color ImageMarginGradientBegin => palette.Paper;
    public override Color ImageMarginGradientMiddle => palette.Paper;
    public override Color ImageMarginGradientEnd => palette.Paper;
    public override Color MenuItemSelected => palette.Soft;
    public override Color MenuItemBorder => palette.Highlight;
    public override Color MenuBorder => palette.Line;
}
