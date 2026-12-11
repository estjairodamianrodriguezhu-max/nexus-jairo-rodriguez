using System.Drawing.Drawing2D;

namespace NEXUS.WindowsForms;

public sealed class NexusEncounterForm : Form
{
    private sealed class Arena : Control
    {
        public Arena() { DoubleBuffered = true; ResizeRedraw = true; }
    }

    private enum Enemy { Drone, Stalker, Bastion, Core }

    private sealed class Threat(float x, Enemy kind, int level)
    {
        public float Lane { get; } = x;
        public float Y { get; set; } = .07f;
        public Enemy Kind { get; } = kind;
        public int Level { get; } = level;
        public int Armor { get; set; } = Health(kind, level);
        public int MaxArmor => Health(Kind, Level);
        public float Radius => Kind switch { Enemy.Core => 51, Enemy.Bastion => 34, Enemy.Stalker => 22, _ => 25 };
        public float Speed => Kind switch { Enemy.Core => .115f, Enemy.Bastion => .148f, Enemy.Stalker => .23f, _ => .185f };
        public int Impact => Kind switch { Enemy.Core => 100, Enemy.Bastion => 30, Enemy.Stalker => 19, _ => 22 };

        private static int Health(Enemy kind, int level) => kind switch
        {
            Enemy.Core => 5 + level,
            Enemy.Bastion => level >= 3 ? 3 : 2,
            Enemy.Stalker => 2,
            _ => 1
        };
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
    private readonly int tier;
    private readonly int waves;
    private readonly int maxHp;
    private readonly bool finalRelay;
    private readonly int[] ammo;
    private readonly NexusSave equipment;
    private int hp, selectedWeapon, wave = 1, spawned, destroyed, breaches;
    private bool bossStopped;
    private bool firing;
    private double lastFrame, spawnDelay = 1.4, shotCooldown, reloadTime, beamTime, elapsed;
    private PointF aim, beamEnd;
    private NexusWeapon Weapon => NexusCampaign.Weapons[selectedWeapon];
    private int Capacity => Weapon.Magazine + equipment.CapacitorUpgrade;
    private int WaveSize => 4 + tier + wave;

    public NexusEncounterForm(int tier, NexusSave equipment, bool finalRelay = false)
    {
        this.tier = Math.Clamp(tier, 1, 5);
        this.equipment = equipment;
        this.finalRelay = finalRelay;
        waves = this.tier < 3 ? 2 : 3;
        hp = maxHp = 100 + 20 * equipment.ArmorUpgrade;
        life.Maximum = maxHp;
        ammo = NexusCampaign.Weapons.Select(weapon => weapon.Magazine + equipment.CapacitorUpgrade).ToArray();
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
            if (e.Button != MouseButtons.Left) return;
            firing = true;
            arena.Capture = true;
            Shoot(e.Location);
        };
        arena.MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            firing = false;
            arena.Capture = false;
        };
        arena.MouseCaptureChanged += (_, _) => { if (!arena.Capture) firing = false; };
        Deactivate += (_, _) => firing = false;
        timer.Tick += (_, _) => Advance();
        Shown += (_, _) => { UpdateHud(); clock.Start(); timer.Start(); };
        FormClosed += (_, _) => timer.Dispose();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.D1: case Keys.D2: case Keys.D3: case Keys.D4:
                SelectWeapon((int)keyData - (int)Keys.D1); return true;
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
        elapsed += dt;
        shotCooldown -= dt;
        beamTime -= dt;
        if (reloadTime > 0)
        {
            reloadTime -= dt;
            if (reloadTime <= 0) ammo[selectedWeapon] = Capacity;
        }

        if (firing && selectedWeapon == 3) Shoot(aim);

        spawnDelay -= dt;
        if (spawned < WaveSize && spawnDelay <= 0)
        {
            bool boss = finalRelay && wave == waves && spawned == WaveSize - 1;
            Enemy kind = boss ? Enemy.Core : spawned % 4 == 2 ? Enemy.Bastion :
                tier >= 2 && spawned % 3 == 1 ? Enemy.Stalker : Enemy.Drone;
            threats.Add(new Threat(boss ? .5f : .14f + random.NextSingle() * .72f, kind, tier));
            spawned++;
            spawnDelay = 1.16 - tier * .085 - wave * .035;
        }
        for (int i = threats.Count - 1; i >= 0; i--)
        {
            Threat threat = threats[i];
            threat.Y += (float)dt * (threat.Speed + tier * .007f);
            if (threat.Y < .87f) continue;
            threats.RemoveAt(i);
            breaches++;
            hp = Math.Max(0, hp - threat.Impact);
            if (threat.Kind == Enemy.Core) { Complete(false); return; }
        }

        if (hp == 0) { Complete(false); return; }
        if (spawned == WaveSize && threats.Count == 0)
        {
            if (wave == waves) { Complete(!finalRelay || bossStopped); return; }
            wave++;
            spawned = 0;
            spawnDelay = 1.9;
            Reload();
        }
        UpdateHud();
    }

    private void SelectWeapon(int id)
    {
        if (id == selectedWeapon || !equipment.UnlockedWeapons.Contains(id)) return;
        selectedWeapon = id;
        reloadTime = 0;
        beamTime = 0;
        shotCooldown = Math.Max(.22, shotCooldown);
        UpdateHud();
    }

    private void Shoot(PointF location)
    {
        if (shotCooldown > 0 || reloadTime > 0 || hp <= 0) return;
        if (ammo[selectedWeapon] == 0) { Reload(); return; }
        aim = beamEnd = location;
        ammo[selectedWeapon]--;
        shotCooldown = Weapon.Cooldown;
        beamTime = .10;
        for (int i = threats.Count - 1; i >= 0; i--)
        {
            Threat threat = threats[i];
            PointF center = Center(threat);
            float dx = center.X - location.X;
            float dy = center.Y - location.Y;
            float radius = threat.Radius + Weapon.Spread;
            if (dx * dx + dy * dy > radius * radius) continue;
            threat.Armor -= Weapon.Damage;
            if (threat.Armor <= 0)
            {
                threats.RemoveAt(i);
                destroyed++;
                if (threat.Kind == Enemy.Core) bossStopped = true;
            }
            if (Weapon.Spread < 40) break;
        }
        UpdateHud();
    }

    private void Reload()
    {
        if (ammo[selectedWeapon] == Capacity || reloadTime > 0) return;
        reloadTime = Weapon.Reload;
        UpdateHud();
    }

    private void Complete(bool won)
    {
        timer.Stop();
        MessageBox.Show(this, won ? $"Zona defendida. Objetivos destruidos: {destroyed}."
            : "Defensa fallida. El riesgo sigue activo y puedes volver a intentarlo.", Text);
        DialogResult = won ? DialogResult.OK : DialogResult.Cancel;
    }

    private void UpdateHud()
    {
        life.Value = hp;
        string weapon = reloadTime > 0 ? "Recargando…" : $"{Weapon.Name} {ammo[selectedWeapon]}/{Capacity}";
        string slots = string.Join(" · ", equipment.UnlockedWeapons.Order().Select(id => $"{id + 1} {NexusCampaign.Weapons[id].Name}"));
        status.Text = $"Oleada {wave}/{waves}   |   Nivel enemigo {tier}   |   Blindaje {hp}/{maxHp}   |   {weapon}   |   Bajas {destroyed}   |   Fugas {breaches}\n" +
            $"Clic/Espacio: disparar · 1–4: arma · R: recargar · Esc: salir   |   {slots}";
        arena.Invalidate();
    }

    private PointF Center(Threat threat)
    {
        double drift = threat.Kind == Enemy.Stalker ? Math.Sin(elapsed * 6 + threat.Lane * 17) * .075 : 0;
        return new((float)(threat.Lane + drift) * arena.Width, threat.Y * arena.Height);
    }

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
            bool armored = threat.Kind is Enemy.Bastion or Enemy.Core;
            PointF[] shape = armored
                ? [new(p.X-r,p.Y), new(p.X-r*.55f,p.Y-r*.62f), new(p.X+r*.55f,p.Y-r*.62f),
                    new(p.X+r,p.Y), new(p.X,p.Y+r*.72f)]
                : [new(p.X-r*.91f,p.Y-r*.23f), new(p.X-r*.44f,p.Y-r*.85f), new(p.X+r*.37f,p.Y-r*.94f),
                    new(p.X+r*.86f,p.Y-r*.30f), new(p.X+r*.68f,p.Y+r*.52f), new(p.X-r*.15f,p.Y+r*.91f)];
            using var body = new LinearGradientBrush(new RectangleF(p.X-r,p.Y-r,r*2,r*2),
                armored ? Color.LightSteelBlue : Color.SandyBrown,
                armored ? Color.MidnightBlue : Color.SaddleBrown, 62f);
            g.FillPolygon(body, shape);
            g.DrawPolygon(armored ? Pens.LightCyan : Pens.DarkOrange, shape);
            Color light = threat.Kind switch
            {
                Enemy.Core => Color.Magenta, Enemy.Bastion => Color.Cyan,
                Enemy.Stalker => Color.Chartreuse, _ => Color.Gold
            };
            using var core = new SolidBrush(light);
            g.FillEllipse(core, p.X - 9, p.Y - 5, 18, 10);
            g.FillRectangle(Brushes.Black, p.X - r, p.Y - r - 5, 2 * r, 4);
            g.FillRectangle(core, p.X - r, p.Y - r - 5, 2 * r * threat.Armor / threat.MaxArmor, 4);
            using var font = new Font("Segoe UI", 9, FontStyle.Bold);
            g.DrawString(threat.Kind == Enemy.Core ? "NÚCLEO IRIS" : $"NV {threat.Level}",
                font, Brushes.White, p.X - r, p.Y + r);

        }

        var muzzle = new PointF(rect.Width / 2f, rect.Height - 30);
        g.FillPolygon(Brushes.LightSteelBlue,
            new PointF[] {new(muzzle.X-30,rect.Height), new(muzzle.X-10,muzzle.Y), new(muzzle.X+10,muzzle.Y), new(muzzle.X+30,rect.Height) });
        g.FillRectangle(Brushes.Turquoise, muzzle.X - 4, muzzle.Y + 4, 8, 23);
        if (beamTime > 0)
        {
            using var beam = new Pen(Weapon.Beam, Weapon.Spread >= 40 ? 7 : 3);
            g.DrawLine(beam, muzzle, beamEnd);
        }
        g.DrawEllipse(Pens.LightCyan, aim.X - 8, aim.Y - 8, 16, 16);
        g.DrawLine(Pens.LightCyan, aim.X-12, aim.Y, aim.X+12, aim.Y);
        g.DrawLine(Pens.LightCyan, aim.X, aim.Y-12, aim.X, aim.Y+12);
    }
}
