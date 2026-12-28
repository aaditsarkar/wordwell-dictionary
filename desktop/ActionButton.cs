namespace WordwellDesktop;

internal sealed class ActionButton : Button
{
    internal Color ButtonFill = Color.White;
    internal Color ButtonInk = Color.Black;
    internal Color ButtonBorder = Color.Gray;
    internal Color DisabledInk = Color.Gray;
    internal bool BorderVisible = true;
    private bool hovered;

    public ActionButton()
    {
        FlatStyle = FlatStyle.Flat;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        MouseEnter += (_, _) => { hovered = true; Invalidate(); };
        MouseLeave += (_, _) => { hovered = false; Invalidate(); };
        EnabledChanged += (_, _) => Invalidate();
    }

    internal void TestClick() => OnClick(EventArgs.Empty);

    protected override void OnPaint(PaintEventArgs e)
    {
        Color fill = hovered && Enabled ? ControlPaint.Light(ButtonFill, .08f) : ButtonFill;
        using var brush = new SolidBrush(fill);
        e.Graphics.FillRectangle(brush, ClientRectangle);
        if (BorderVisible)
        {
            using var pen = new Pen(ButtonBorder);
            e.Graphics.DrawRectangle(pen, 0, 0, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
        }
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle,
            Enabled ? ButtonInk : DisabledInk,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -3, -3));
    }
}
