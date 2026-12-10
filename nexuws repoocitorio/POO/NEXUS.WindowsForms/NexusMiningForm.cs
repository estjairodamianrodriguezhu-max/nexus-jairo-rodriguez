using System.Drawing.Drawing2D;

namespace NEXUS.WindowsForms;

internal sealed class NexusMiningForm : Form
{
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 20 };
    private readonly System.Diagnostics.Stopwatch clock = new();
    private readonly Label status = new() { Dock = DockStyle.Bottom, Height = 54, TextAlign = ContentAlignment.MiddleCenter };
    private readonly Button action = new() { Dock = DockStyle.Bottom, Height = 50, FlatStyle = FlatStyle.Flat, Text = "Extraer [Espacio]" };
    private int extracted;
    private const int Hits = 3;
    private float Target => extracted switch { 0 => .31f, 1 => .67f, _ => .48f };
    private float CursorPosition
    {
        get
        {
            double cycle = clock.Elapsed.TotalSeconds / (1.14 - .14 * extracted) % 2;
            return (float)(cycle <= 1 ? cycle : 2 - cycle);
        }
    }

    public NexusMiningForm()
    {
        Text = "NEXUS / Extracción de cristales";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(690, 430);
        MinimumSize = new Size(540, 390);
        DoubleBuffered = true;
        KeyPreview = true;
        BackColor = Color.FromArgb(8, 19, 32);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 11);
        action.BackColor = Color.FromArgb(18, 86, 101);
        status.Text = "Pulsa cuando el indicador blanco entre en la zona turquesa.";
        Controls.Add(status);
        Controls.Add(action);
        action.Click += (_, _) => Extract();
        timer.Tick += (_, _) => Invalidate();
        Shown += (_, _) => { action.Focus(); clock.Start(); timer.Start(); };
        FormClosed += (_, _) => timer.Dispose();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void Extract()
    {
        if (extracted == Hits)
        {
            DialogResult = DialogResult.OK;
            return;
        }
        if (Math.Abs(CursorPosition - Target) > .12f)
        {
            status.Text = "Golpe fuera de la veta. Espera a que el indicador vuelva.";
            return;
        }
        extracted++;
        clock.Restart();
        if (extracted == Hits)
        {
            timer.Stop();
            action.Text = "Recoger 3 cristales [Espacio]";
            status.Text = "Veta liberada. Recoge los cristales para llevarlos al inventario.";
        }
        else
        {
            status.Text = $"Extracción {extracted}/{Hits}. La veta se desplazó.";
        }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int x = ClientSize.Width / 2;
        int y = (ClientSize.Height - 104) / 2 - 12;
        using var glow = new SolidBrush(Color.FromArgb(35, 45, 230, 242));
        g.FillEllipse(glow, x - 116, y - 108, 232, 205);
        for (int i = 0; i < Hits; i++)
        {
            int cx = x + (i - 1) * 60;
            int cy = y + (i == 1 ? -18 : 9);
            Point[] gem = [new(cx, cy - 65), new(cx + 31, cy - 10), new(cx + 19, cy + 49),
                new(cx - 16, cy + 53), new(cx - 32, cy - 5)];
            using var stone = new LinearGradientBrush(new Rectangle(cx - 33, cy - 66, 66, 120),
                i < extracted ? Color.LightCyan : Color.Turquoise, Color.FromArgb(24, 65, 103), 38f);
            g.FillPolygon(stone, gem);
            g.DrawPolygon(Pens.PaleTurquoise, gem);
            g.DrawLine(Pens.LightCyan, gem[0], new Point(cx + 3, cy + 12));
            g.DrawLine(Pens.LightCyan, new Point(cx + 3, cy + 12), gem[3]);
        }
        var gauge = new RectangleF(44, ClientSize.Height - 145, ClientSize.Width - 88, 14);
        g.FillRectangle(Brushes.DarkSlateGray, gauge);
        if (extracted < Hits)
        {
            g.FillRectangle(Brushes.Turquoise, gauge.X + gauge.Width * (Target - .12f),
                gauge.Y, gauge.Width * .24f, gauge.Height);
            g.FillRectangle(Brushes.White, gauge.X + gauge.Width * CursorPosition - 2, gauge.Y - 5, 4, 24);
        }
        else
        {
            g.FillRectangle(Brushes.Turquoise, gauge);
        }
    }
}
