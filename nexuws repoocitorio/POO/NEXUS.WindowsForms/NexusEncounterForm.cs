using System.Drawing.Drawing2D;

namespace NEXUS.WindowsForms;

public sealed class NexusEncounterForm : Form
{
    private sealed class Arena : Control
    {
        public Arena() { DoubleBuffered = true; ResizeRedraw = true; }
    }

    private sealed class Threat(float x, Enemy kind, int level, float y = .07f, bool commander = false)
    {
        public float Lane { get; } = x;
        public float Y { get; set; } = y;
        public Enemy Kind { get; } = kind;
        public EnemyProfile Profile { get; } = NexusBestiary.Profile(kind);
        public int Level { get; } = level;
        public bool Commander { get; } = commander;
        public int MaxArmor { get; } = NexusBestiary.Profile(kind).Health(level) * (commander ? 2 : 1) + (commander ? 2 : 0);
        public int Armor { get; set; } = NexusBestiary.Profile(kind).Health(level) * (commander ? 2 : 1) + (commander ? 2 : 0);
        public double HitFlash { get; set; }
        public double Age { get; set; }
        public double Stunned { get; set; }
        public bool Phased => Kind == Enemy.Specter && Stunned <= 0 && Age % 1.6 >= 1.08;
        public float Radius => Profile.Radius * (Commander ? 1.2f : 1f);
    }

    private readonly NexusParticles particles = new();
    private readonly Bitmap[] cadet = NexusAdventureForm.LoadExplorer();
    private readonly Action<GameCue> sfx;
    private readonly DefenseMode mode;
    public int ClearedWaves { get; private set; }
    public int DurationSeconds => Math.Max(1, (int)Math.Ceiling(elapsed));
    private double breachFlash;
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
    private int EnemyLevel => NexusModes.EnemyLevel(mode, tier, wave);
    private double lastFrame, spawnDelay = 1.4, shotCooldown, reloadTime, beamTime, elapsed;
    private PointF aim, beamEnd;
    private NexusWeapon Weapon => NexusCampaign.Weapons[selectedWeapon];
    private int Capacity => Weapon.Magazine + equipment.CapacitorUpgrade;
    private int WaveSize => NexusModes.WaveSize(mode, tier, wave);

    internal NexusEncounterForm(int tier, NexusSave equipment, bool finalRelay, Action persist,
        Action<GameCue> sfx, DefenseMode mode = DefenseMode.Campaign)
    {
        this.tier = Math.Clamp(tier, 1, 5);
        this.equipment = equipment;
        this.mode = mode;
        this.sfx = sfx;
        this.persist = persist;
        this.finalRelay = finalRelay;
        waves = NexusModes.WaveLimit(mode, this.tier, finalRelay);
        hp = maxHp = 100 + 20 * equipment.ArmorUpgrade;
        life.Maximum = maxHp;
        ammo = NexusCampaign.Weapons.Select(weapon => weapon.Magazine + equipment.CapacitorUpgrade).ToArray();
        reserve = NexusCampaign.Weapons.Select(weapon => weapon.Reserve).ToArray();
        Text = "NEXUS / " + NexusModes.Name(mode);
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
        Shown += (_, _) => { UpdateHud(); sfx(GameCue.Wave); clock.Start(); timer.Start(); };
        Disposed += (_, _) =>
        {
            timer.Dispose();
            foreach (Bitmap image in cadet) image.Dispose();
        };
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
        breachFlash -= dt;
        particles.Advance(dt);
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
            Enemy kind = NexusModes.Spawn(mode, tier, wave, spawned, finalRelay);
            bool commander = NexusModes.IsCommander(mode, tier, wave, spawned);
            threats.Add(new Threat(kind == Enemy.Core || commander ? .5f : .14f + random.NextSingle() * .72f,
                kind, EnemyLevel, commander: commander));
            if (explained.Add(kind)) tip = NexusBestiary.Profile(kind).Tip;
            if (commander || kind == Enemy.Core)
            {
                sfx(GameCue.Portal);
                tip = $"¡{NexusBestiary.Profile(kind).Name} en el campo! Prioriza al jefe antes de que llegue al relé.";
            }
            spawned++;
            spawnDelay = mode == DefenseMode.Training ? 1.5 : Math.Max(.41, 1.19 - tier * .065 - wave * .038);
        }
        for (int i = threats.Count - 1; i >= 0; i--)
        {
            Threat threat = threats[i];
            threat.Age += dt;
            threat.Stunned -= dt;
            threat.HitFlash -= dt;
            float speed = threat.Profile.Speed + (threat.Level - 1) * .006f;
            if (threat.Kind == Enemy.Raptor && threat.Y > .48f) speed *= 1.7f;
            if (mode == DefenseMode.Training) speed *= .70f;
            threat.Y += (float)dt * speed * (threat.Stunned > 0 ? .30f : 1f);
            if (threat.Y < .87f) continue;
            threats.RemoveAt(i);
            breaches++;
            breachFlash = .36;
            particles.Burst(Center(threat), Color.OrangeRed, 16, 140, 3);
            sfx(GameCue.Hit);
            hp = Math.Max(0, hp - threat.Profile.Impact);
            if (threat.Kind == Enemy.Core || threat.Commander) { Complete(false); return; }
        }

        if (hp == 0) { Complete(false); return; }
        if (spawned == WaveSize && threats.Count == 0)
        {
            ClearedWaves++;
            if (wave == waves)
            {
                Complete(mode == DefenseMode.Training ? destroyed >= 3 : !finalRelay || bossStopped);
                return;
            }
            if (mode == DefenseMode.Survival || mode == DefenseMode.BossRush)
            {
                hp = Math.Min(maxHp, hp + (mode == DefenseMode.BossRush ? 30 : 18));
                for (int i = 0; i < reserve.Length; i++)
                    reserve[i] = Math.Min(NexusCampaign.Weapons[i].Reserve, reserve[i] + NexusCampaign.Weapons[i].Magazine * 2);
                pulses = Math.Min(2, pulses + 1);
            }
            sfx(GameCue.Wave);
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
        beamTime = Weapon.Ammo == AmmoType.Pulse ? .09 : .17;
        shotColor = Weapon.Beam;
        shotType = Weapon.Ammo;
        sfx(shotType switch
        {
            AmmoType.Ion => GameCue.Ion, AmmoType.Photon => GameCue.Photon, AmmoType.Pulse => GameCue.Repeater,
            AmmoType.Cryo => GameCue.Cryo, AmmoType.Arc => GameCue.Arc, _ => GameCue.Plasma
        });
        particles.Burst(Muzzle(), shotColor, shotType is AmmoType.Ion or AmmoType.Photon ? 14 : 6,
            170, shotType == AmmoType.Photon ? 4 : 2, .24);
        particles.Burst(location, shotColor, 5, 85, 2, .22);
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
            sfx(GameCue.Heal);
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
        threat.HitFlash = .16;
        if (threat.Armor > 0)
        {
            particles.Burst(Center(threat), Color.White, 5, 105, 2, .22);
            sfx(GameCue.Hit);
            return;
        }
        particles.Burst(Center(threat), threat.Profile.Accent, threat.Commander ? 38 : 22, threat.Commander ? 230 : 145, 3.8f, .64);
        sfx(GameCue.Break);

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
        sfx(GameCue.Pulse);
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
        sfx(GameCue.Reload);
        UpdateHud();
    }

    private void Complete(bool won)
    {
        timer.Stop();
        sfx(won ? GameCue.Mission : GameCue.Fail);
        string result = mode == DefenseMode.Survival ? $"Oleadas superadas: {ClearedWaves}. Enemigos neutralizados: {destroyed}." :
            won ? $"Objetivo cumplido. Enemigos neutralizados: {destroyed}." :
            mode == DefenseMode.Training ? "Neutraliza al menos tres drones para completar la práctica." :
            "Defensa fallida. Puedes volver a intentarlo.";
        MessageBox.Show(this, result, Text);
        DialogResult = won ? DialogResult.OK : DialogResult.Cancel;
    }

    private void UpdateHud()
    {
        life.Value = hp;
        string weapon = reloadTime > 0 ? "Recargando…" : $"{Weapon.Name} {ammo[selectedWeapon]}/{Capacity}";
        string reserveText = $"Reserva {reserve[selectedWeapon]}";
        status.Text = $"Oleada {(waves == 0 ? wave.ToString() : $"{wave}/{waves}")}  ·  Enemigos nv. {EnemyLevel}  ·  Blindaje {hp}/{maxHp}  ·  {weapon}  ·  {reserveText}\n" +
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
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        NexusArt.DrawArenaBackdrop(g, rect);
        using var background = new LinearGradientBrush(rect, Color.FromArgb(198, 5, 12, 32),
            Color.FromArgb(231, 14, 9, 27), 65f);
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

        var muzzle = Muzzle();
        DrawCadet(g, muzzle);
        particles.Draw(g);
        if (beamTime > 0)
        {
            float thickness = shotType switch { AmmoType.Photon => 7, AmmoType.Ion => 4, AmmoType.Cryo => 5, _ => 3 };
            int strength = (int)Math.Clamp(beamTime * 1500, 30, 255);
            using var glow = new Pen(Color.FromArgb(strength / 3, shotColor), thickness + 11) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var beam = new Pen(Color.FromArgb(strength, shotColor), thickness) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(glow, muzzle, beamEnd);
            float travel = (float)Math.Clamp(1 - beamTime / .17, 0, 1);
            if (shotType is AmmoType.Pulse or AmmoType.Plasma)
            {
                float front = Math.Min(1, travel + .37f);
                float back = Math.Max(0, travel - .16f);
                PointF Trace(float fraction) => new(muzzle.X + (beamEnd.X - muzzle.X) * fraction,
                    muzzle.Y + (beamEnd.Y - muzzle.Y) * fraction);
                g.DrawLine(beam, Trace(back), Trace(front));
            }
            else g.DrawLine(beam, muzzle, beamEnd);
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
        if (breachFlash > 0)
        {
            using var edge = new Pen(Color.FromArgb((int)(breachFlash * 440), Color.OrangeRed), 13);
            g.DrawRectangle(edge, 0, 0, rect.Width - 1, rect.Height - 1);
        }
        g.DrawEllipse(Pens.LightCyan, aim.X - 8, aim.Y - 8, 16, 16);
        g.DrawLine(Pens.LightCyan, aim.X-12, aim.Y, aim.X+12, aim.Y);
        g.DrawLine(Pens.LightCyan, aim.X, aim.Y-12, aim.X, aim.Y+12);
    }
    private PointF Muzzle() => new(arena.Width / 2f, arena.Height - 45);

    private void DrawCadet(Graphics g, PointF muzzle)
    {
        Bitmap image = cadet[1];
        const float height = 97;
        float w = height * image.Width / image.Height;
        float recoil = (float)Math.Max(0, beamTime) * 36;
        using var shadow = new SolidBrush(Color.FromArgb(170, 0, 0, 0));
        g.FillEllipse(shadow, muzzle.X - 44, muzzle.Y + 35, 88, 16);
        g.DrawImage(image, muzzle.X - w / 2, muzzle.Y - 47 + recoil, w, height);
        double direction = Math.Atan2(aim.Y - muzzle.Y, aim.X - muzzle.X);
        var barrel = new PointF(muzzle.X + (float)Math.Cos(direction) * 25, muzzle.Y + (float)Math.Sin(direction) * 25);
        using var casing = new Pen(Color.FromArgb(44, 63, 94), 9) { StartCap = LineCap.Round };
        using var core = new Pen(Weapon.Beam, 2);
        g.DrawLine(casing, muzzle, barrel);
        g.DrawLine(core, muzzle, barrel);
        if (beamTime > 0)
        {
            using var flash = new SolidBrush(Color.FromArgb((int)Math.Clamp(beamTime * 1450, 0, 225), shotColor));
            g.FillEllipse(flash, barrel.X - 10, barrel.Y - 10, 20, 20);
        }
    }

    private void DrawThreat(Graphics g, Threat threat, Font font)
    {
        PointF p = Center(threat);
        float r = threat.Radius;
        float tilt = (float)Math.Sin(threat.Age * (threat.Kind == Enemy.Raptor ? 15 : 6)) * (threat.Kind == Enemy.Stalker ? 11 : 4);
        float bob = (float)Math.Sin(threat.Age * 11) * (threat.Stunned > 0 ? 1 : 3);
        float size = r * 2.82f;
        using var shadow = new SolidBrush(Color.FromArgb(threat.Phased ? 35 : 130, Color.Black));
        g.FillEllipse(shadow, p.X - r, p.Y + r * .35f, r * 2, r * .75f);
        GraphicsState pose = g.Save();
        try
        {
            g.TranslateTransform(p.X, p.Y + bob);
            g.RotateTransform(tilt);
            NexusArt.DrawCreature(g, threat.Kind, new RectangleF(-size / 2, -size / 2, size, size),
                threat.Phased ? .30f : 1);
        }
        finally { g.Restore(pose); }

        if (threat.Kind == Enemy.Raptor && threat.Y > .48f && threat.Stunned <= 0)
        {
            using var rush = new Pen(Color.FromArgb(113, Color.OrangeRed), 2);
            g.DrawLine(rush, p.X - r * .75f, p.Y - r, p.X - r * .60f, p.Y - r * 1.6f);
            g.DrawLine(rush, p.X + r * .75f, p.Y - r, p.X + r * .60f, p.Y - r * 1.6f);
        }
        if (threat.Kind == Enemy.Core || threat.Commander || threat.Stunned > 0 || threat.HitFlash > 0)
        {
            Color outline = threat.HitFlash > 0 ? Color.White : threat.Stunned > 0 ? Color.Aquamarine : threat.Profile.Accent;
            using var halo = new Pen(Color.FromArgb(155, outline), 2) { DashStyle = DashStyle.Dash };
            g.DrawEllipse(halo, p.X - r - 4, p.Y - r - 4, 2 * r + 8, 2 * r + 8);
        }
        using var hp = new SolidBrush(threat.Profile.Accent);
        g.FillRectangle(Brushes.Black, p.X - r, p.Y - r - 12, r * 2, 5);
        g.FillRectangle(hp, p.X - r, p.Y - r - 12, r * 2 * threat.Armor / threat.MaxArmor, 5);
        string title = $"{threat.Profile.Name} · Nv {threat.Level}" + (threat.Commander ? " · JEFE" : "");
        float width = g.MeasureString(title, font).Width;
        g.DrawString(title, font, Brushes.White, p.X - width / 2, p.Y + r + 5);
    }

}
