using System.Drawing.Drawing2D;

namespace NEXUS.WindowsForms;

public sealed class NexusEncounterForm : Form
{
    private sealed class Arena : Control
    {
        public Arena() { DoubleBuffered = true; ResizeRedraw = true; }
    }

    private sealed class Threat(float x, Enemy kind, int level, float y = .07f)
    {
        public float Lane { get; } = x;
        public float Y { get; set; } = y;
        public Enemy Kind { get; } = kind;
        public EnemyProfile Profile { get; } = NexusBestiary.Profile(kind);
        public int Level { get; } = level;
        public int Armor { get; set; } = NexusBestiary.Profile(kind).Health(level);
        public double Age { get; set; }
        public double Stunned { get; set; }
        public bool Phased => Kind == Enemy.Specter && Stunned <= 0 && Age % 1.6 >= 1.08;
        public float Radius => Profile.Radius;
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
    private readonly HashSet<Enemy> explained = [];
    private readonly Label luma = new()
    {
        Dock = DockStyle.Top, Height = 48, ForeColor = Color.Aquamarine,
        TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(16, 0, 12, 0),
        BackColor = Color.FromArgb(20, 49, 62)
    };
    private string tip = "Defiende el relé. Usa Q cuando los monstruos se acerquen para que yo los frene.";
    private readonly Random random = new();
    private readonly int tier;
    private readonly int waves;
    private readonly int maxHp;
    private readonly bool finalRelay;
    private readonly int[] ammo;
    private readonly int[] reserve;
    private readonly Action persist;
    private bool supplyDelivered;
    private Color shotColor;
    private AmmoType shotType;
    private PointF[] arcTargets = [];
    private readonly NexusSave equipment;
    private int hp, selectedWeapon, wave = 1, spawned, destroyed, breaches;
    private bool bossStopped;
    private bool firing;
    private int pulses = 2;
    private double pulseCooldown, pulseFlash;
    private int EnemyLevel => NexusBestiary.Level(tier, wave);
    private double lastFrame, spawnDelay = 1.4, shotCooldown, reloadTime, beamTime, elapsed;
    private PointF aim, beamEnd;
    private NexusWeapon Weapon => NexusCampaign.Weapons[selectedWeapon];
    private int Capacity => Weapon.Magazine + equipment.CapacitorUpgrade;
    private int WaveSize => 4 + tier + wave;

    public NexusEncounterForm(int tier, NexusSave equipment, bool finalRelay, Action persist)
    {
        this.tier = Math.Clamp(tier, 1, 5);
        this.equipment = equipment;
        this.persist = persist;
        this.finalRelay = finalRelay;
        waves = this.tier < 3 ? 2 : finalRelay ? 4 : 3;
        hp = maxHp = 100 + 20 * equipment.ArmorUpgrade;
        life.Maximum = maxHp;
        ammo = NexusCampaign.Weapons.Select(weapon => weapon.Magazine + equipment.CapacitorUpgrade).ToArray();
        reserve = NexusCampaign.Weapons.Select(weapon => weapon.Reserve).ToArray();
        Text = "NEXUS / Defensa dimensional";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(940, 640);
        MinimumSize = new Size(680, 470);
        BackColor = Color.FromArgb(10, 24, 41);
        Font = new Font("Segoe UI", 11);
        Controls.Add(arena);
        Controls.Add(status);
        Controls.Add(life);
        Controls.Add(luma);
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
            case Keys.D1: case Keys.D2: case Keys.D3: case Keys.D4: case Keys.D5: case Keys.D6:
                SelectWeapon((int)keyData - (int)Keys.D1); return true;
            case Keys.B: Heal(); return true;
            case Keys.F: Resupply(); return true;
            case Keys.Q: Assist(); return true;
            case Keys.H: ShowHint(); return true;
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
        pulseCooldown -= dt;
        pulseFlash -= dt;
        if (reloadTime > 0)
        {
            reloadTime -= dt;
            if (reloadTime <= 0)
            {
                int rounds = Math.Min(Capacity - ammo[selectedWeapon], reserve[selectedWeapon]);
                ammo[selectedWeapon] += rounds;
                reserve[selectedWeapon] -= rounds;
            }
        }

        if (firing && Weapon.Ammo == AmmoType.Pulse) Shoot(aim);

        spawnDelay -= dt;
        if (spawned < WaveSize && spawnDelay <= 0)
        {
            bool boss = finalRelay && wave == waves && spawned == WaveSize - 1;
            Enemy kind = NexusBestiary.Spawn(tier, wave, spawned, boss);
            threats.Add(new Threat(boss ? .5f : .14f + random.NextSingle() * .72f, kind, EnemyLevel));
            if (explained.Add(kind)) tip = NexusBestiary.Profile(kind).Tip;
            spawned++;
            spawnDelay = 1.19 - tier * .065 - wave * .038;
        }
        for (int i = threats.Count - 1; i >= 0; i--)
        {
            Threat threat = threats[i];
            threat.Age += dt;
            threat.Stunned -= dt;
            float speed = threat.Profile.Speed + (threat.Level - 1) * .006f;
            if (threat.Kind == Enemy.Raptor && threat.Y > .48f) speed *= 1.7f;
            threat.Y += (float)dt * speed * (threat.Stunned > 0 ? .30f : 1f);
            if (threat.Y < .87f) continue;
            threats.RemoveAt(i);
            breaches++;
            hp = Math.Max(0, hp - threat.Profile.Impact);
            if (threat.Kind == Enemy.Core) { Complete(false); return; }
        }

        if (hp == 0) { Complete(false); return; }
        if (spawned == WaveSize && threats.Count == 0)
        {
            if (wave == waves) { Complete(!finalRelay || bossStopped); return; }
            wave++;
            spawned = 0;
            spawnDelay = 2.1;
            tip = $"La siguiente oleada es de nivel {EnemyLevel}. Aprovecha la pausa para recargar.";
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
        beamTime = .14;
        shotColor = Weapon.Beam;
        shotType = Weapon.Ammo;
        arcTargets = [];
        for (int i = threats.Count - 1; i >= 0; i--)
        {
            Threat threat = threats[i];
            PointF center = Center(threat);
            float dx = center.X - location.X;
            float dy = center.Y - location.Y;
            float radius = threat.Radius + Weapon.Spread;
            if (dx * dx + dy * dy > radius * radius) continue;
            if (threat.Phased) continue;
            if (shotType == AmmoType.Cryo) threat.Stunned = Math.Max(threat.Stunned, 1.05);
            if (shotType == AmmoType.Arc)
            {
                ArcShot(i);
                break;
            }
            DamageThreat(i, Weapon.Damage);
            if (shotType != AmmoType.Ion) break;
        }
        UpdateHud();
    }

    private void ArcShot(int primary)
    {
        var target = threats[primary];
        PointF impact = Center(target);
        var nearby = threats.Where(other => other != target && !other.Phased)
            .Select(other => (Threat: other, Point: Center(other)))
            .Select(item => (item.Threat, item.Point, Range: Math.Max(Math.Abs(item.Point.X - impact.X), Math.Abs(item.Point.Y - impact.Y))))
            .Where(item => item.Range < 112)
            .OrderBy(item => item.Range).Take(2).ToArray();
        beamEnd = impact;
        arcTargets = nearby.Select(item => item.Point).ToArray();
        DamageThreat(primary, Weapon.Damage);
        foreach (var (other, _, _) in nearby) DamageThreat(threats.IndexOf(other), 1);
    }

    private void Heal()
    {
        if (equipment.Medkits == 0) tip = "No quedan botiquines para esta defensa.";
        else if (hp >= maxHp) tip = "El blindaje está completo. Guarda el botiquín.";
        else
        {
            equipment.Medkits--;
            hp = Math.Min(maxHp, hp + 40);
            persist();
            tip = "Botiquín aplicado. Blindaje restaurado.";
        }
        UpdateHud();
    }

    private void Resupply()
    {
        if (supplyDelivered) tip = "La entrega de emergencia ya se usó en esta defensa.";
        else if (reserve[selectedWeapon] > Weapon.Reserve / 2) tip = "Todavía tienes munición. Pídeme ayuda cuando baje la reserva.";
        else
        {
            supplyDelivered = true;
            reserve[selectedWeapon] += Weapon.Magazine * 3;
            tip = "Munición entregada para el arma actual. Pulsa R para cargarla.";
        }
        UpdateHud();
    }

    private void DamageThreat(int index, int damage)
    {
        Threat threat = threats[index];
        threat.Armor -= damage;
        if (threat.Armor > 0) return;

        threats.RemoveAt(index);
        destroyed++;
        if (threat.Kind == Enemy.Core) bossStopped = true;
        if (threat.Kind == Enemy.Spore)
        {
            threats.Add(new Threat(Math.Max(.09f, threat.Lane - .05f), Enemy.Larva, threat.Level, threat.Y));
            threats.Add(new Threat(Math.Min(.91f, threat.Lane + .05f), Enemy.Larva, threat.Level, threat.Y));
        }
    }

    private void Assist()
    {
        if (pulses == 0) { tip = "Agoté mis pulsos para esta defensa."; UpdateHud(); return; }
        if (pulseCooldown > 0) return;
        if (threats.Count == 0) { tip = "Guarda el pulso hasta que aparezcan enemigos."; UpdateHud(); return; }

        pulses--;
        pulseCooldown = 3;
        pulseFlash = .60;
        int targets = threats.Count;
        for (int i = targets - 1; i >= 0; i--)
        {
            threats[i].Stunned = 1.65;
            DamageThreat(i, 1);
        }
        // Spawned larvae are part of the pulse and inherit its slowdown.
        foreach (Threat threat in threats)
            threat.Stunned = 1.65;
        tip = "Pulso aplicado. Ataca mientras están ralentizados.";
        UpdateHud();
    }

    private void ShowHint()
    {
        var danger = threats.MaxBy(threat => threat.Y);
        tip = danger?.Profile.Tip ?? "Recarga con R y prepara tu arma para la siguiente oleada.";
        UpdateHud();
    }

    private void Reload()
    {
        if (ammo[selectedWeapon] == Capacity || reloadTime > 0) return;
        if (reserve[selectedWeapon] == 0)
        {
            tip = "Sin reserva. Cambia de arma o llama a LUMA con F.";
            UpdateHud();
            return;
        }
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
        string reserveText = $"Reserva {reserve[selectedWeapon]}";
        status.Text = $"Oleada {wave}/{waves}  ·  Enemigos nv. {EnemyLevel}  ·  Blindaje {hp}/{maxHp}  ·  {weapon}  ·  {reserveText}\n" +
            "Clic: disparar  ·  1–6: arma  ·  R: recargar  ·  Q: pulso  ·  B: botiquín  ·  F: munición  ·  H: consejo";
        string charge = pulseCooldown > 0 ? $" · {pulseCooldown:0.0} s" : "";
        luma.Text = $"LUMA  /  {pulses} pulsos{charge} · {equipment.Medkits} botiquines     {tip}";
        arena.Invalidate();
    }

    private PointF Center(Threat threat)
    {
        double drift = threat.Kind switch
        {
            Enemy.Stalker => Math.Sin(threat.Age * 6 + threat.Lane * 17) * .075,
            Enemy.Specter => Math.Sin(threat.Age * 3) * .09,
            _ => 0
        };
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
        using var nameFont = new Font("Segoe UI", 9, FontStyle.Bold);
        foreach (Threat threat in threats)
            DrawThreat(g, threat, nameFont);

        int frame = (int)(elapsed * 20);
        var lumaPosition = new PointF(rect.Width * .22f, rect.Height - 24);
        NexusLuma.Draw(g, lumaPosition.X, lumaPosition.Y, .82f, frame);
        if (pulseFlash > 0)
        {
            float radius = (float)(1 - pulseFlash / .60) * Math.Max(rect.Width, rect.Height) * 1.25f;
            using var wavePulse = new Pen(Color.FromArgb((int)(225 * pulseFlash / .60), Color.Aquamarine), 5);
            g.DrawEllipse(wavePulse, lumaPosition.X - radius, lumaPosition.Y - radius, radius * 2, radius * 2);
        }

        var muzzle = new PointF(rect.Width / 2f, rect.Height - 30);
        g.FillPolygon(Brushes.LightSteelBlue,
            new PointF[] {new(muzzle.X-30,rect.Height), new(muzzle.X-10,muzzle.Y), new(muzzle.X+10,muzzle.Y), new(muzzle.X+30,rect.Height) });
        g.FillRectangle(Brushes.Turquoise, muzzle.X - 4, muzzle.Y + 4, 8, 23);
        if (beamTime > 0)
        {
            float thickness = shotType switch { AmmoType.Photon => 7, AmmoType.Ion => 4, AmmoType.Cryo => 5, _ => 3 };
            using var glow = new Pen(Color.FromArgb(80, shotColor), thickness + 7);
            using var beam = new Pen(shotColor, thickness);
            g.DrawLine(glow, muzzle, beamEnd);
            g.DrawLine(beam, muzzle, beamEnd);
            if (shotType == AmmoType.Ion)
            {
                foreach (int offset in new[] { -36, -17, 17, 36 })
                    g.DrawLine(beam, muzzle, new PointF(beamEnd.X + offset, beamEnd.Y + Math.Abs(offset) / 4f));
            }
            if (shotType == AmmoType.Cryo)
                g.DrawEllipse(beam, beamEnd.X - 12, beamEnd.Y - 12, 24, 24);
            foreach (PointF branch in arcTargets)
                g.DrawLines(beam, new PointF[] { beamEnd, new((beamEnd.X + branch.X) / 2 + 8, (beamEnd.Y + branch.Y) / 2 - 10), branch });
        }
        g.DrawEllipse(Pens.LightCyan, aim.X - 8, aim.Y - 8, 16, 16);
        g.DrawLine(Pens.LightCyan, aim.X-12, aim.Y, aim.X+12, aim.Y);
        g.DrawLine(Pens.LightCyan, aim.X, aim.Y-12, aim.X, aim.Y+12);
    }
    private void DrawThreat(Graphics g, Threat threat, Font font)
    {
        PointF p = Center(threat);
        float r = threat.Radius;
        Color visible = Color.FromArgb(threat.Phased ? 85 : 255, threat.Profile.Accent);
        var bounds = new RectangleF(p.X - r, p.Y - r, 2 * r, 2 * r);
        PointF[] silhouette = threat.Kind switch
        {
            Enemy.Bastion or Enemy.Golem =>
                [new(p.X-r,p.Y-r*.15f), new(p.X-r*.68f,p.Y-r*.84f), new(p.X+r*.68f,p.Y-r*.84f),
                 new(p.X+r,p.Y-r*.15f), new(p.X+r*.70f,p.Y+r*.72f), new(p.X-r*.70f,p.Y+r*.72f)],
            Enemy.Raptor or Enemy.Stalker =>
                [new(p.X-r,p.Y-r*.85f), new(p.X,p.Y-r*.32f), new(p.X+r,p.Y-r*.85f),
                 new(p.X+r*.7f,p.Y+r*.22f), new(p.X,p.Y+r), new(p.X-r*.7f,p.Y+r*.22f)],
            _ => [new(p.X-r,p.Y), new(p.X-r*.55f,p.Y-r*.78f), new(p.X,p.Y-r),
                new(p.X+r*.55f,p.Y-r*.78f), new(p.X+r,p.Y), new(p.X,p.Y+r*.83f)]
        };
        using var body = new LinearGradientBrush(bounds, visible, Color.FromArgb(190, 8, 10, 25), 75);
        using var edge = new Pen(visible, threat.Kind == Enemy.Core ? 3 : 1.65f);
        using var glow = new SolidBrush(visible);
        if (threat.Kind is Enemy.Spore or Enemy.Larva or Enemy.Specter)
        {
            g.FillEllipse(body, bounds);
            g.DrawEllipse(edge, bounds);
            if (threat.Kind == Enemy.Spore)
                g.DrawEllipse(edge, p.X - r * .65f, p.Y - r * .60f, r * 1.30f, r * 1.20f);
        }
        else
        {
            g.FillPolygon(body, silhouette);
            g.DrawPolygon(edge, silhouette);
        }
        if (threat.Kind == Enemy.Core || threat.Stunned > 0)
        {
            using var halo = new Pen(threat.Stunned > 0 ? Color.Aquamarine : visible, 2)
            { DashStyle = DashStyle.Dash };
            g.DrawEllipse(halo, p.X - r - 5, p.Y - r - 5, 2 * r + 10, 2 * r + 10);
        }
        g.FillEllipse(glow, p.X - 7, p.Y - 5, 14, 10);
        g.FillRectangle(Brushes.Black, p.X-r, p.Y-r-7, r*2, 4);
        g.FillRectangle(glow, p.X-r, p.Y-r-7, r*2*threat.Armor/threat.Profile.Health(threat.Level), 4);
        string title = $"{threat.Profile.Name} · Nv {threat.Level}";
        float width = g.MeasureString(title, font).Width;
        g.DrawString(title, font, Brushes.White, p.X - width / 2, p.Y + r);
    }

}
