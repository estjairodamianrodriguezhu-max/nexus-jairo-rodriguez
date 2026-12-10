using System.Drawing.Drawing2D;

namespace NEXUS.WindowsForms;

public sealed class NexusEncounterForm : Form
{
    private sealed class Arena : Control
    {
        public Arena() { DoubleBuffered = true; ResizeRedraw = true; }
    }

    private sealed class Threat(float x, bool sentinel)
    {
        public float X { get; } = x;
        public float Y { get; set; } = .06f;
        public bool Sentinel { get; } = sentinel;
        public int Armor { get; set; } = sentinel ? 2 : 1;
        public float Radius => Sentinel ? 30 : 23;
    }

    private readonly Arena arena = new() { Dock = DockStyle.Fill, Cursor = Cursors.Cross };
    private readonly ProgressBar life = new() { Dock = DockStyle.Bottom, Height = 17, Value = 100 };
    private readonly Label status = new()
    {
        Dock = DockStyle.Bottom, Height = 55, ForeColor = Color.White,
        TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.FromArgb(10, 24, 41)
    };
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 25 };
    private readonly System.Diagnostics.Stopwatch clock = new();
    private readonly List<Threat> threats = [];
    private readonly Random random = new();
    private readonly int waveSize;
    private int hp = 100, ammo = 6, spawned, destroyed, breaches;
    private double lastFrame, spawnDelay = .2, shotCooldown, reloadTime, beamTime;
    private PointF aim;

    public NexusEncounterForm(bool highIntensity)
    {
        waveSize = highIntensity ? 12 : 9;
        Text = "NEXUS / Defensa dimensional";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(940, 640);
        MinimumSize = new Size(680, 470);
        BackColor = Color.FromArgb(10, 24, 41);
        Font = new Font("Segoe UI", 11);
        Controls.Add(arena);
        Controls.Add(status);
        Controls.Add(life);
        arena.Paint += Draw;
        arena.MouseMove += (_, e) => { aim = e.Location; arena.Invalidate(); };
        arena.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) Shoot(e.Location);
        };
        timer.Tick += (_, _) => Advance();
        Shown += (_, _) => { UpdateHud(); clock.Start(); timer.Start(); };
        FormClosed += (_, _) => timer.Dispose();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.R: Reload(); return true;
            case Keys.Space: Shoot(aim); return true;
            case Keys.Escape: Close(); return true;
            default: return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    private void Advance()
    {
        double now = clock.Elapsed.TotalSeconds;
        double dt = Math.Clamp(now - lastFrame, 0, .08);
        lastFrame = now;
        if (ActiveForm != this) return;
        shotCooldown -= dt;
        beamTime -= dt;
        if (reloadTime > 0)
        {
            reloadTime -= dt;
            if (reloadTime <= 0) ammo = 6;
        }
        spawnDelay -= dt;
        if (spawned < waveSize && spawnDelay <= 0)
        {
            bool sentinel = spawned % 3 == 2;
            threats.Add(new Threat(.12f + random.NextSingle() * .76f, sentinel));
            spawned++;
            spawnDelay = waveSize == 12 ? .88 : 1.08;
        }
        for (int i = threats.Count - 1; i >= 0; i--)
        {
            Threat threat = threats[i];
            threat.Y += (float)dt * (threat.Sentinel ? .17f : .22f);
            if (threat.Y < .87f) continue;
            threats.RemoveAt(i);
            breaches++;
            hp = Math.Max(0, hp - (threat.Sentinel ? 32 : 24));
        }

        if (hp == 0)
        {
            Complete(false);
            return;
        }
        if (spawned == waveSize && threats.Count == 0)
        {
            Complete(true);
            return;
        }
        UpdateHud();
    }

    private void Shoot(PointF location)
    {
        if (shotCooldown > 0 || reloadTime > 0 || hp <= 0) return;
        if (ammo == 0) { Reload(); return; }
        aim = location;
        ammo--;
        shotCooldown = .14;
        beamTime = .10;
        for (int i = threats.Count - 1; i >= 0; i--)
        {
            Threat threat = threats[i];
            PointF center = Center(threat);
            float dx = center.X - location.X;
            float dy = center.Y - location.Y;
            if (dx * dx + dy * dy > threat.Radius * threat.Radius) continue;
            threat.Armor--;
            if (threat.Armor == 0) { threats.RemoveAt(i); destroyed++; }
            break;
        }
        UpdateHud();
    }

    private void Reload()
    {
        if (ammo == 6 || reloadTime > 0) return;
        reloadTime = .78;
        UpdateHud();
    }

    private void Complete(bool won)
    {
        timer.Stop();
        MessageBox.Show(this, won ? $"Zona defendida. Objetivos destruidos: {destroyed}/{waveSize}."
            : "Defensa fallida. El riesgo sigue activo y puedes volver a intentarlo.", Text);
        DialogResult = won ? DialogResult.OK : DialogResult.Cancel;
    }

    private void UpdateHud()
    {
        life.Value = hp;
        string weapon = reloadTime > 0 ? "Recargando…" : $"Rifle de plasma {ammo}/6";
        status.Text = $"Vida {hp}%    |    {weapon}    |    Destruidos {destroyed}/{waveSize}    |    Impactos {breaches}\n" +
            "Clic / Espacio: disparar  •  R: recargar  •  Esc: retirarse";
        arena.Invalidate();
    }

    private PointF Center(Threat threat) => new(threat.X * arena.Width, threat.Y * arena.Height);

    private void Draw(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        var rect = arena.ClientRectangle;
        if (rect.Width < 2 || rect.Height < 2) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var background = new LinearGradientBrush(rect, Color.FromArgb(5, 12, 32),
            Color.FromArgb(30, 14, 43), 65f);
        g.FillRectangle(background, rect);
        for (int i = 0; i < 100; i++)
        {
            int x = (i * 7919 + 31) % rect.Width;
            int y = (i * 2861 + i * i * 17) % rect.Height;
            g.FillEllipse(i % 5 == 0 ? Brushes.LightCyan : Brushes.SlateGray, x, y, 2, 2);
        }
        using var line = new Pen(Color.FromArgb(175, 240, 101, 81), 2) { DashStyle = DashStyle.Dash };
        g.DrawLine(line, 0, rect.Height * .87f, rect.Width, rect.Height * .87f);
        foreach (Threat threat in threats)
        {
            PointF p = Center(threat);
            float r = threat.Radius;
            PointF[] shape = threat.Sentinel
                ? [new(p.X-r,p.Y), new(p.X-r*.55f,p.Y-r*.62f), new(p.X+r*.55f,p.Y-r*.62f),
                    new(p.X+r,p.Y), new(p.X,p.Y+r*.72f)]
                : [new(p.X-r*.91f,p.Y-r*.23f), new(p.X-r*.44f,p.Y-r*.85f), new(p.X+r*.37f,p.Y-r*.94f),
                    new(p.X+r*.86f,p.Y-r*.30f), new(p.X+r*.68f,p.Y+r*.52f), new(p.X-r*.15f,p.Y+r*.91f)];
            using var body = new LinearGradientBrush(new RectangleF(p.X-r,p.Y-r,r*2,r*2),
                threat.Sentinel ? Color.LightSteelBlue : Color.SandyBrown,
                threat.Sentinel ? Color.MidnightBlue : Color.SaddleBrown, 62f);
            g.FillPolygon(body, shape);
            g.DrawPolygon(threat.Sentinel ? Pens.LightCyan : Pens.DarkOrange, shape);
            if (threat.Sentinel)
                g.FillEllipse(threat.Armor == 2 ? Brushes.OrangeRed : Brushes.Gold, p.X-9,p.Y-5,18,10);
            else
                g.FillEllipse(Brushes.Sienna, p.X-11,p.Y-9,14,10);
        }

        var muzzle = new PointF(rect.Width / 2f, rect.Height - 30);
        g.FillPolygon(Brushes.LightSteelBlue,
            new PointF[] {new(muzzle.X-30,rect.Height), new(muzzle.X-10,muzzle.Y), new(muzzle.X+10,muzzle.Y), new(muzzle.X+30,rect.Height) });
        g.FillRectangle(Brushes.Turquoise, muzzle.X - 4, muzzle.Y + 4, 8, 23);
        if (beamTime > 0)
        {
            using var beam = new Pen(Color.Aqua, 3);
            g.DrawLine(beam, muzzle, aim);
        }
        g.DrawEllipse(Pens.LightCyan, aim.X - 8, aim.Y - 8, 16, 16);
        g.DrawLine(Pens.LightCyan, aim.X-12, aim.Y, aim.X+12, aim.Y);
        g.DrawLine(Pens.LightCyan, aim.X, aim.Y-12, aim.X, aim.Y+12);
    }
}
