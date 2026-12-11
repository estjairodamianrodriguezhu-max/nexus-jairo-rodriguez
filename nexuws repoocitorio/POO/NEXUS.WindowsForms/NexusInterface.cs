using System.Drawing.Drawing2D;

namespace NEXUS.WindowsForms;

internal static class GamePalette
{
    public static readonly Color Background = Color.FromArgb(8, 12, 28);
    public static readonly Color Panel = Color.FromArgb(17, 28, 53);
    public static readonly Color Edge = Color.FromArgb(62, 92, 139);
    public static readonly Color Mint = Color.FromArgb(106, 250, 225);
    public static readonly Color Violet = Color.FromArgb(183, 148, 255);

    public static GraphicsPath Plate(Rectangle area, int cut)
    {
        var path = new GraphicsPath();
        path.AddPolygon(new Point[] { new(area.Left, area.Top), new(area.Right - cut, area.Top),
            new(area.Right, area.Top + cut), new(area.Right, area.Bottom), new(area.Left + cut, area.Bottom),
            new(area.Left, area.Bottom - cut) });
        return path;
    }
}

internal sealed class NexusCommandButton : Button
{
    private readonly bool primary;
    private bool hovering;
    private bool pressed;
    private bool selected;

    public bool Selected
    {
        get => selected;
        set { if (selected != value) { selected = value; Invalidate(); } }
    }

    public NexusCommandButton(string title, bool primary)
    {
        this.primary = primary;
        Text = title;
        Font = new Font("Segoe UI Semibold", 10);
        FlatStyle = FlatStyle.Flat;
        ForeColor = Color.White;
        BackColor = Color.FromArgb(15, 23, 47);
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        MouseEnter += (_, _) => { hovering = true; Invalidate(); };
        MouseLeave += (_, _) => { hovering = false; pressed = false; Invalidate(); };
        MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } };
        MouseUp += (_, _) => { pressed = false; Invalidate(); };
        GotFocus += (_, _) => Invalidate();
        LostFocus += (_, _) => { pressed = false; Invalidate(); };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 26 || Height < 20) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? BackColor);
        var rect = new Rectangle(2, 4, Width - 5, Height - 9);
        Color leading = !Enabled ? GamePalette.Panel : primary ? GamePalette.Mint :
            hovering || Selected ? Color.FromArgb(52, 61, 116) : Color.FromArgb(26, 37, 69);
        Color trailing = !Enabled ? GamePalette.Background : primary ? Color.FromArgb(102, 175, 243) : Color.FromArgb(19, 26, 57);
        if (pressed && Enabled) leading = ControlPaint.Dark(leading, .12f);
        using var path = GamePalette.Plate(rect, 13);
        using var fill = new LinearGradientBrush(rect, leading, trailing, 12f);
        using var edge = new Pen(hovering || Focused ? Color.White : Selected ? GamePalette.Mint : GamePalette.Edge);
        g.FillPath(fill, path);
        g.DrawPath(edge, path);
        using var mark = new SolidBrush(primary ? Color.FromArgb(24, 57, 98) : Selected ? GamePalette.Mint : GamePalette.Violet);
        g.FillRectangle(mark, rect.Left + 9, rect.Top + 10, 3, Math.Max(3, rect.Height - 20));
        int labelInset = Width < 68 ? 13 : 23;
        var textBounds = new Rectangle(rect.X + labelInset, rect.Y, rect.Width - labelInset - 5, rect.Height);
        TextRenderer.DrawText(g, Text, Font, textBounds,
            !Enabled ? Color.FromArgb(151, 171, 194) : primary ? GamePalette.Background : Color.White,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }
}
