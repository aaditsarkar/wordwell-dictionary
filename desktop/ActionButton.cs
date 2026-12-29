namespace WordwellDesktop;

internal sealed class ActionButton : Button
{
    internal Color ButtonFill = Color.White;
    internal Color ButtonInk = Color.Black;
    internal Color ButtonBorder = Color.Gray;
    internal Color DisabledInk = Color.Gray;
    internal bool BorderVisible = true;
    internal bool LeftAligned;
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
        Color fill = hovered && Enabled ? ControlPaint.Light(ButtonFill, .12f) : ButtonFill;
        e.Graphics.Clear(Parent?.BackColor ?? BackColor);
        Visuals.PaintCard(e.Graphics, ClientRectangle, fill, BorderVisible ? ButtonBorder : fill, 8);
        var textBounds = ClientRectangle;
        if (LeftAligned) { textBounds.X += 12; textBounds.Width -= 12; }
        TextRenderer.DrawText(e.Graphics, Text, Font, textBounds,
            Enabled ? ButtonInk : DisabledInk,
            (LeftAligned ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter) |
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -3, -3));
    }
}
