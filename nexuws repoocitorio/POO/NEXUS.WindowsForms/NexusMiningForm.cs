using System.Drawing.Drawing2D;

namespace NEXUS.WindowsForms;

internal sealed class NexusMiningForm : Form
{
    private enum Stage { Scan, Cut, Stabilize, Complete }

    private readonly System.Windows.Forms.Timer timer = new() { Interval = 30 };
    private readonly System.Diagnostics.Stopwatch clock = new();
    private readonly Label heading = new() { Dock = DockStyle.Top, Height = 64, TextAlign = ContentAlignment.MiddleCenter };
    private readonly Label status = new() { Dock = DockStyle.Bottom, Height = 50, TextAlign = ContentAlignment.MiddleCenter };
    private readonly FlowLayoutPanel inputs = new() { Dock = DockStyle.Bottom, Height = 65, Padding = new Padding(12), WrapContents = false };
    private readonly TrackBar tuner = new() { Width = 310, Minimum = 20, Maximum = 90, Value = 38, TickFrequency = 10 };
    private readonly Action<GameCue> sfx;
    private readonly int frequency;
    private readonly int[] sequence;
    private Stage stage;
    private int cuts, entered, mistakes;
    private double revealUntil;

    public int Bonus => mistakes == 0 ? 2 : mistakes <= 2 ? 1 : 0;
    private float Target => cuts == 0 ? frequency / 100f : 1f - frequency / 137f;
    private float CursorPosition
    {
        get
        {
            double cycle = clock.Elapsed.TotalSeconds / (cuts == 0 ? 1.42 : 1.13) % 2;
            return (float)(cycle <= 1 ? cycle : 2 - cycle);
        }
    }

    public NexusMiningForm(int seed, Action<GameCue> sfx)
    {
        this.sfx = sfx;
        var rng = new Random(seed);
        frequency = rng.Next(32, 82);
        sequence = Enumerable.Range(0, 4).Select(_ => rng.Next(1, 5)).ToArray();
        Text = "NEXUS / Laboratorio de extracción";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(770, 475);
        MinimumSize = new Size(700, 445);
        DoubleBuffered = true;
        BackColor = Color.FromArgb(10, 17, 38);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 11);
        heading.Font = new Font("Segoe UI", 20, FontStyle.Bold);
        heading.ForeColor = Color.Aquamarine;
        tuner.BackColor = GamePalette.Panel;
        tuner.ValueChanged += (_, _) => Invalidate();
        Controls.Add(status);
        Controls.Add(inputs);
        Controls.Add(heading);
        SetStage(Stage.Scan);
        timer.Tick += (_, _) =>
        {
            if (stage is Stage.Cut or Stage.Stabilize) Invalidate();
        };
        Shown += (_, _) => { clock.Start(); timer.Start(); tuner.Focus(); };
        Disposed += (_, _) => { timer.Dispose(); tuner.Dispose(); };
    }

    private void SetStage(Stage next)
    {
        stage = next;
        while (inputs.Controls.Count > 0)
        {
            if (inputs.Controls[0] == tuner) inputs.Controls.RemoveAt(0);
            else inputs.Controls[0].Dispose();
        }

        switch (stage)
        {
            case Stage.Scan:
                heading.Text = "01   /   ESCÁNER DE RESONANCIA";
                status.Text = "Mueve el dial hasta alinear la frecuencia con la señal. Luego confirma el escaneo.";
                inputs.Controls.Add(tuner);
                AddAction("Confirmar", Scan, 150);
                break;
            case Stage.Cut:
                heading.Text = "02   /   CORTE DE PRECISIÓN";
                status.Text = "Pulsa Espacio cuando el indicador blanco cruce la zona turquesa. Completa dos cortes.";
                AddAction("Cortar [Espacio]", Cut, 190);
                break;
            case Stage.Stabilize:
                heading.Text = "03   /   ESTABILIZADOR DE CRISTAL";
                status.Text = "Memoriza la secuencia y reprodúcela con 1–4. Puedes volver a verla.";
                for (int i = 1; i <= 4; i++)
                {
                    int key = i;
                    AddAction(i.ToString(), () => Stabilize(key), 56);
                }
                AddAction("Ver secuencia", Reveal, 150);
                revealUntil = 4;
                break;
            case Stage.Complete:
                heading.Text = "EXTRACCIÓN COMPLETADA";
                status.Text = $"Cristal recuperado · Bonificación de precisión: +{Bonus}.";
                AddAction("Recoger cristales", () => DialogResult = DialogResult.OK, 195);
                break;
        }

        clock.Restart();
        Invalidate();
    }

    private void AddAction(string text, Action action, int width)
    {
        var button = new NexusCommandButton(text, false) { Width = width, Height = 40 };
        button.Click += (_, _) => action();
        inputs.Controls.Add(button);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Close(); return true; }
        if (stage == Stage.Cut && keyData == Keys.Space) { Cut(); return true; }
        if (stage == Stage.Stabilize && keyData is >= Keys.D1 and <= Keys.D4)
        {
            Stabilize((int)keyData - (int)Keys.D0);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void Scan()
    {
        if (Math.Abs(tuner.Value - frequency) <= 3) { sfx(GameCue.Scan); SetStage(Stage.Cut); return; }
        mistakes++;
        status.Text = tuner.Value < frequency ? "La veta responde a una frecuencia más alta." : "Baja la frecuencia del escáner.";
    }

    private void Cut()
    {
        if (Math.Abs(CursorPosition - Target) > .135f)
        {
            mistakes++;
            status.Text = "Fuera de la zona. Espera al próximo cruce e inténtalo otra vez.";
            return;
        }
        sfx(GameCue.Cut);
        cuts++;
        if (cuts == 2) SetStage(Stage.Stabilize);
        else { clock.Restart(); status.Text = "Primer corte hecho. La zona de corte se desplazó."; }
    }

    private void Reveal()
    {
        mistakes++;
        entered = 0;
        revealUntil = clock.Elapsed.TotalSeconds + 4;
        status.Text = "Memoriza los cuatro números de izquierda a derecha.";
        Invalidate();
    }

    private void Stabilize(int key)
    {
        if (clock.Elapsed.TotalSeconds < revealUntil) return;
        if (sequence[entered] != key)
        {
            mistakes++;
            entered = 0;
            revealUntil = clock.Elapsed.TotalSeconds + 4;
            status.Text = "La secuencia se reinició. Observa el orden antes de volver a probar.";
            return;
        }
        sfx(GameCue.Lock);
        entered++;
        if (entered == sequence.Length) { sfx(GameCue.Recovery); SetStage(Stage.Complete); }
        else Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float x = ClientSize.Width / 2f;
        float y = (ClientSize.Height - 112) / 2f;
        using var aura = new SolidBrush(Color.FromArgb(32, 90, 246, 232));
        g.FillEllipse(aura, x - 100, y - 100, 200, 200);
        PointF[] gem = [new(x, y - 76), new(x + 54, y - 15), new(x + 33, y + 65),
            new(x - 26, y + 70), new(x - 54, y - 8)];
        using var crystal = new LinearGradientBrush(new RectangleF(x - 55, y - 77, 110, 148), Color.Aquamarine, Color.MediumPurple, 36);
        g.FillPolygon(crystal, gem);
        g.DrawPolygon(Pens.Azure, gem);
        var gauge = new RectangleF(80, ClientSize.Height - 170, ClientSize.Width - 160, 17);
        if (stage is Stage.Scan or Stage.Cut)
        {
            float target = stage == Stage.Scan ? (frequency - 20) / 70f : Target;
            float cursor = stage == Stage.Scan ? (tuner.Value - 20) / 70f : CursorPosition;
            float tolerance = stage == Stage.Scan ? 3 / 70f : .135f;
            g.FillRectangle(Brushes.DarkSlateBlue, gauge);
            g.FillRectangle(Brushes.Aquamarine, gauge.X + gauge.Width * (target - tolerance), gauge.Y, gauge.Width * tolerance * 2, gauge.Height);
            g.FillRectangle(Brushes.White, gauge.X + gauge.Width * cursor - 2, gauge.Y - 4, 4, 25);
        }
        if (stage == Stage.Stabilize)
        {
            bool visible = clock.Elapsed.TotalSeconds < revealUntil;
            using var font = new Font("Segoe UI", 19, FontStyle.Bold);
            for (int i = 0; i < sequence.Length; i++)
            {
                var box = new RectangleF(x - 146 + i * 75, gauge.Y - 14, 62, 43);
                g.FillRectangle(i < entered ? Brushes.DarkCyan : Brushes.DarkSlateBlue, box);
                g.DrawString(visible || i < entered ? sequence[i].ToString() : "·", font, Brushes.White, box.X + 17, box.Y + 3);
            }
        }
    }
}
