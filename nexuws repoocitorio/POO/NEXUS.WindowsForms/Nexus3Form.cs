using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using ProyectoNEXUS;

namespace NEXUS.WindowsForms;

public sealed class Nexus3Form : Form
{
    // Double buffering avoids clearing the background between animation frames.
    private sealed class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            UpdateStyles();
        }
    }
    readonly Color bg = Color.FromArgb(11, 14, 34);
    readonly Color surface = Color.FromArgb(22, 31, 58);
    readonly Color cyan = Color.FromArgb(99, 247, 223);
    readonly Color muted = Color.FromArgb(167, 191, 214);
    readonly System.Windows.Forms.Timer animation = new() { Interval = 65 };
    readonly Random rng = new();
    Panel page = null!;
    Panel? animatedHero;
    ProgressBar? splashBar;
    Label clock = null!;
    Label status = null!;
    TextBox? nameBox;
    NumericUpDown? ageBox;
    Explorador? player;
    Anomalia anomaly = new("Interferencia Cuántica IRIS", 40);
    readonly NexusSave save = new();
    readonly NexusMusic music = new();
    int frame;
    int progress;
    readonly System.Collections.Generic.List<string> history = new();
    int exploredMissions;
    int scannedSectors;
    bool animationsEnabled = true;
    void Log(string message)
    {
        history.Insert(0, DateTime.Now.ToString("HH:mm") + "  •  " + message);
        if (history.Count > 25) history.RemoveAt(history.Count - 1);
        Persist();
    }

    void Persist()
    {
        if (player == null) return;
        save.PlayerName = player.Nombre;
        save.Age = player.Edad;
        save.Energy = player.Energia;
        save.Stability = player.Estabilidad;
        save.Interference = anomaly.NivelInterferencia;
        save.Missions = exploredMissions;
        save.Scans = scannedSectors;
        save.Log = new System.Collections.Generic.List<string>(history);
        try { NexusProgress.Save(save); }
        catch (Exception ex)
        {
            if (status is { IsDisposed: false }) status.Text = "⚠ No se pudo guardar la partida: " + ex.Message;
            else MessageBox.Show("No se pudo guardar la partida: " + ex.Message, "NEXUS");
        }
    }

    void Award(int xp, string reason)
    {
        save.Experience += xp;
        foreach (var achievement in NexusProgress.NewAchievements(save))
        {
            history.Insert(0, "★ LOGRO DESBLOQUEADO: " + achievement);
            MessageBox.Show(achievement, "NEXUS // LOGRO DESBLOQUEADO");
        }
        Log(reason + "  (+" + xp + " XP)");
    }

    void Restore()
    {
        try
        {
            var loaded = NexusProgress.Load();
            if (loaded == null) return;
            player = new Explorador(loaded.PlayerName, loaded.Age, loaded.Energy, loaded.Stability);
            anomaly = new Anomalia("Interferencia Cuántica IRIS", Math.Max(1, loaded.Interference));
            if (loaded.Interference == 0) anomaly.ReducirInterferencia(1);
            save.Experience = loaded.Experience;
            save.Interventions = loaded.Interventions;
            save.RechargeCount = loaded.RechargeCount;
            save.Crystals = loaded.Crystals;
            save.CollectedCrystals = loaded.CollectedCrystals;
            save.ResolvedRisks = loaded.ResolvedRisks;
            save.EnergyUpgrade = loaded.EnergyUpgrade;
            save.StabilityUpgrade = loaded.StabilityUpgrade;
            save.ArmorUpgrade = loaded.ArmorUpgrade;
            save.CapacitorUpgrade = loaded.CapacitorUpgrade;
            save.UnlockedWeapons = loaded.UnlockedWeapons;
            save.MusicEnabled = loaded.MusicEnabled;
            save.MusicVolume = loaded.MusicVolume;
            save.ScannedCells = loaded.ScannedCells;
            save.Achievements = loaded.Achievements;
            exploredMissions = loaded.Missions;
            scannedSectors = loaded.Scans;
            history.AddRange(loaded.Log);
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo recuperar la partida guardada. Los archivos anteriores no se modificarán.\n" + ex.Message,
                "NEXUS // Guardado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
    readonly string[] worlds = NexusCampaign.Regions.Select(region => region.Title).ToArray();
    readonly string[] maps = { "..◆...????|.⌂..⚠..◆??|..P..●...?|~~....⚠...|~~~..◆..⌂.", "~~~~..◆.??|~⌂.~~⚠.??|..P.~~●...|.⚠...~~~◆.|..◆...~~⌂." };

    public Nexus3Form()
    {
        Text = "NEXUS  //  UMBRAL DIMENSIONAL";
        MinimumSize = new Size(950, 660);
        Size = new Size(1250, 820);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = bg;
        Font = new Font("Segoe UI", 10);
        DoubleBuffered = true;
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (progress < 100 || page == null || page.IsDisposed) return;
            if (e.Control && e.KeyCode == Keys.D1) { Home(); e.SuppressKeyPress = true; }
            else if (e.Control && e.KeyCode == Keys.D2) { Profile(); e.SuppressKeyPress = true; }
            else if (e.Control && e.KeyCode == Keys.D3) { Explore(); e.SuppressKeyPress = true; }
            else if (e.Control && e.KeyCode == Keys.D4) { Anomalies(); e.SuppressKeyPress = true; }
            else if (e.Control && e.KeyCode == Keys.D5) { Cartography(); e.SuppressKeyPress = true; }
            else if (e.Control && e.KeyCode == Keys.L) { History(); e.SuppressKeyPress = true; }
        };
        animation.Tick += (_, _) =>
        {
            frame++;
            if (clock != null && !clock.IsDisposed) clock.Text = DateTime.Now.ToString("dd MMM yyyy  •  HH:mm:ss").ToUpperInvariant();
            if (animationsEnabled && animatedHero != null && !animatedHero.IsDisposed) animatedHero.Invalidate();
            if (progress < 100)
            {
                progress = Math.Min(100, progress + rng.Next(2, 6));
                if (splashBar != null && !splashBar.IsDisposed) splashBar.Value = progress;
                if (progress == 100) Welcome();
            }
        };
        Shown += (_, _) => { Restore(); Splash(); animation.Start(); try { music.Set(save.MusicEnabled, save.MusicVolume); } catch (Exception ex) { MessageBox.Show("No se pudo iniciar el audio: " + ex.Message); } };
        FormClosing += (_, _) => { Persist(); music.Dispose(); };
    }

    Label Label(string text, int size = 11, bool bold = false, Color? color = null)
        => new() { Text = text, Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular), ForeColor = color ?? Color.White, BackColor = Color.Transparent, AutoSize = false };

    Button Button(string title, Action action, bool primary = false)
    {
        var b = new Button { Text = title, Dock = DockStyle.Top, Height = 49, Margin = new Padding(0, 0, 0, 11), Cursor = Cursors.Hand,
            FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI Semibold", 10, FontStyle.Bold), BackColor = primary ? cyan : Color.FromArgb(37, 43, 79), ForeColor = primary ? bg : Color.White };
        b.FlatAppearance.BorderSize = primary ? 0 : 1;
        b.FlatAppearance.BorderColor = Color.FromArgb(50, 97, 128);
        b.MouseEnter += (_, _) => b.BackColor = primary ? Color.FromArgb(139, 245, 255) : Color.FromArgb(64, 63, 117);
        b.MouseLeave += (_, _) => b.BackColor = primary ? cyan : Color.FromArgb(37, 43, 79);
        b.Click += (_, _) => action();
        return b;
    }

    Panel Card(int height)
    {
        var p = new Panel { Height = height, Dock = DockStyle.Top, BackColor = surface, Padding = new Padding(20), Margin = new Padding(0, 0, 0, 14) };
        p.Paint += (_, e) => { using var pen = new Pen(Color.FromArgb(46, 95, 123)); e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1); };
        return p;
    }

    void Splash()
    {
        Controls.Clear();
        var wrap = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 5, ColumnCount = 1, BackColor = bg, Padding = new Padding(80) };
        wrap.RowStyles.Add(new RowStyle(SizeType.Percent, 35));
        wrap.RowStyles.Add(new RowStyle(SizeType.Absolute, 95));
        wrap.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        wrap.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        wrap.RowStyles.Add(new RowStyle(SizeType.Percent, 65));
        var title = Label("N  E  X  U  S", 44, true, cyan); title.TextAlign = ContentAlignment.MiddleCenter; title.Dock = DockStyle.Fill;
        var sub = Label("CONECTANDO CON LA RED DIMENSIONAL IRIS...", 12, false, muted); sub.TextAlign = ContentAlignment.MiddleCenter; sub.Dock = DockStyle.Fill;
        var bar = new ProgressBar { Maximum = 100, Value = progress, Dock = DockStyle.Fill, Margin = new Padding(120, 10, 120, 10) };
        splashBar = bar;
        wrap.Controls.Add(new Panel(), 0, 0); wrap.Controls.Add(title, 0, 1); wrap.Controls.Add(sub, 0, 2); wrap.Controls.Add(bar, 0, 3);
        Controls.Add(wrap);
    }

    void Build()
    {
        ResetShell();
        var nav = new Panel { Dock = DockStyle.Left, Width = 252, BackColor = Color.FromArgb(18, 22, 48), Padding = new Padding(15, 23, 15, 15) };
        var top = new Panel { Dock = DockStyle.Top, Height = 72, BackColor = Color.FromArgb(12, 26, 45), Padding = new Padding(25, 20, 20, 8) };
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 34, BackColor = Color.FromArgb(12, 26, 45), Padding = new Padding(17, 7, 0, 0) };
        page = new Panel { Dock = DockStyle.Fill, BackColor = bg, AutoScroll = true, Padding = new Padding(30, 22, 30, 25) };
        Controls.Add(page); Controls.Add(bottom); Controls.Add(top); Controls.Add(nav);
        var logo = Label("N E X U S", 24, true, cyan); logo.Dock = DockStyle.Top; logo.Height = 60;
        var caption = Label("UMBRAL DIMENSIONAL", 9, false, muted); caption.Dock = DockStyle.Top; caption.Height = 40;
        var menu = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        (string, Action)[] actions = { ("⌂   PANEL PRINCIPAL", Home), ("◈   PERFIL DEL CADETE", Profile), ("◇   EXPLORACIÓN", Explore), ("⚠   ANOMALÍAS IRIS", Anomalies), ("▦   CARTOGRAFÍA", Cartography), ("✦   MISIONES Y LOGROS", Missions), ("◆   INVENTARIO", Inventory), ("▣   TIENDA IRIS", Shop), ("♫   MÚSICA", MusicSettings), ("⚡   RECARGAR ENERGÍA", Recharge), ("☷   BITÁCORA", History), ("◉   ANIMACIONES", ToggleAnimations), ("◉   GUÍA DE LUMA", LumaGuide), ("ⓘ   ACERCA DE", About) };
        int y = 0;
        foreach (var (name, action) in actions) { var b = Button(name, action); b.Dock = DockStyle.None; b.SetBounds(0, y, 218, 47); menu.Controls.Add(b); y += 59; }
        nav.Controls.Add(menu); nav.Controls.Add(caption); nav.Controls.Add(logo);
        var heading = Label("CENTRO DE OPERACIONES   /   IRIS", 13, true); heading.Dock = DockStyle.Left; heading.Width = 470;
        clock = Label("", 10, false, muted); clock.Dock = DockStyle.Right; clock.Width = 235; clock.TextAlign = ContentAlignment.MiddleRight;
        top.Controls.Add(clock); top.Controls.Add(heading);
        status = Label("● SISTEMA EN LÍNEA   •   SIMULACIÓN LOCAL   •   PROTOCOLO IRIS", 9, false, cyan); status.Dock = DockStyle.Fill;
        bottom.Controls.Add(status);
    }

    void ClearPage()
    {
        animatedHero = null;
        while (page.Controls.Count > 0)
            page.Controls[0].Dispose();
        page.AutoScrollPosition = Point.Empty;
    }

    void Screen(string title, string subtitle)
    {
        ClearPage();
        var h = Label(title.ToUpperInvariant(), 25, true); h.Dock = DockStyle.Top; h.Height = 55;
        var s = Label(subtitle, 11, false, muted); s.Dock = DockStyle.Top; s.Height = 44;
        page.Controls.Add(s); page.Controls.Add(h);
    }
    void Add(Control c) { c.Dock = DockStyle.Top; page.Controls.Add(c); page.Controls.SetChildIndex(c, 0); }

    void Info(string title, string body, int height = 115)
    {
        var card = Card(height);
        var h = Label(title, 14, true, cyan); h.Dock = DockStyle.Top; h.Height = 39;
        var b = Label(body, 11); b.Dock = DockStyle.Fill;
        card.Controls.Add(b); card.Controls.Add(h); Add(card);
    }

    void Hero(string title, string description)
    {
        var hero = new BufferedPanel { Dock = DockStyle.Top, Height = 177, BackColor = surface };
        hero.Paint += (_, e) =>
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using var gradient = new LinearGradientBrush(hero.ClientRectangle, Color.FromArgb(17, 52, 83), Color.FromArgb(8, 19, 39), LinearGradientMode.Horizontal);
            g.FillRectangle(gradient, hero.ClientRectangle);
            using var lines = new Pen(Color.FromArgb(25, 65, 105));
            for (int x = 0; x < hero.Width; x += 40) g.DrawLine(lines, x, 0, x, hero.Height);
            for (int y = 0; y < hero.Height; y += 40) g.DrawLine(lines, 0, y, hero.Width, y);
            int cx = Math.Max(135, hero.Width - 135), cy = hero.Height / 2;
            using var orbit = new Pen(Color.FromArgb(115, 57, 222, 244), 2);
            for (int i = 0; i < 3; i++) g.DrawEllipse(orbit, cx - 35 - i * 20, cy - 35 - i * 20, 70 + 40 * i, 70 + 40 * i);
            using var dot = new SolidBrush(cyan);
            double angle = (animationsEnabled ? frame : 0) * .04;
            g.FillEllipse(dot, cx + (int)(75 * Math.Cos(angle)) - 6, cy + (int)(75 * Math.Sin(angle)) - 6, 12, 12);
            using var font = new Font("Segoe UI", 23, FontStyle.Bold);
            using var smaller = new Font("Segoe UI", 10);
            g.DrawString(title, font, Brushes.White, new RectangleF(25, 33, Math.Max(170, hero.Width - 270), 55));
            using var brush = new SolidBrush(muted);
            g.DrawString(description, smaller, brush, new RectangleF(28, 95, Math.Max(170, hero.Width - 270), 60));
        };
        animatedHero = hero; Add(hero);
    }

    void Meter(string title, int value)
    {
        var c = Card(78);
        var l = Label(title + "     " + value + "%", 11, true, cyan); l.Dock = DockStyle.Top; l.Height = 30;
        var bar = new ProgressBar { Dock = DockStyle.Top, Height = 15, Maximum = 100, Value = Math.Clamp(value, 0, 100) };
        c.Controls.Add(bar); c.Controls.Add(l); Add(c);
    }

    Bitmap LoadMenuArt()
    {
        var assembly = typeof(Nexus3Form).Assembly;
        using var stream = assembly.GetManifestResourceStream("Nexus.Menu") ??
            assembly.GetManifestResourceStream("Nexus.Portal")!;
        using var image = Image.FromStream(stream);
        return new Bitmap(image);
    }

    void PaintMenuArt(Graphics g, Rectangle bounds, Bitmap artwork, bool compact)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float scale = Math.Max((float)bounds.Width / artwork.Width, (float)bounds.Height / artwork.Height);
        float width = artwork.Width * scale, height = artwork.Height * scale;
        g.DrawImage(artwork, bounds.Width - width, (bounds.Height - height) / 2, width, height);

        using var shade = new LinearGradientBrush(bounds, Color.FromArgb(254, 7, 11, 31),
            Color.FromArgb(16, 28, 16, 62), LinearGradientMode.Horizontal);
        shade.Blend = new Blend { Positions = [0, .44f, 1], Factors = [0, .16f, 1] };
        g.FillRectangle(shade, bounds);
        using var glow = new SolidBrush(Color.FromArgb(145, 163, 243, 255));
        int t = animationsEnabled ? frame : 0;
        for (int i = 0; i < 28; i++)
        {
            float x = bounds.Width * (.47f + ((i * 37) % 55) / 106f);
            float y = (i * 43 + t * (i % 3 + 1)) % bounds.Height;
            float size = i % 3 + 1;
            g.FillEllipse(glow, x, y, size, size);
        }

        float left = compact ? 30 : 72;
        float top = compact ? 35 : Math.Max(44, bounds.Height * .13f);
        using var title = new Font("Segoe UI", compact ? 42 : 70, FontStyle.Bold);
        using var subtitle = new Font("Segoe UI", compact ? 13 : 21, FontStyle.Bold);
        using var accent = new SolidBrush(cyan);
        g.FillRectangle(accent, left + 6, top, compact ? 46 : 74, 4);
        g.DrawString("NEXUS", title, Brushes.White, left, top + 9);
        g.DrawString("UMBRAL DIMENSIONAL", subtitle, accent, left + 7, top + (compact ? 85 : 138));
        if (!compact)
        {
            using var description = new Font("Segoe UI", 13);
            g.DrawString("Explora los sectores IRIS con LUMA.", description, Brushes.White, left + 7, top + 181);
        }
    }

    void MissionBanner()
    {
        var banner = new BufferedPanel { Height = 220, BackColor = bg };
        Bitmap artwork = LoadMenuArt();
        banner.Disposed += (_, _) => artwork.Dispose();
        banner.Paint += (_, e) => PaintMenuArt(e.Graphics, banner.ClientRectangle, artwork, true);
        animatedHero = banner;
        Add(banner);
    }

    void Home()
    {
        ClearPage();
        MissionBanner();
        Add(Button(player == null ? "CREAR PERFIL DE EXPLORADOR" : "JUGAR  ·  EXPLORAR SECTORES", player == null ? Profile : Explore, true));

        var assistant = new BufferedPanel { Height = 91, BackColor = Color.FromArgb(22, 52, 67) };
        assistant.Paint += (_, e) => NexusLuma.Draw(e.Graphics, 49, 45, 1.13f, 0);
        var copy = Label(player == null ? "Crea tu perfil y te llevaré hasta la primera veta." :
            player.Energia < DefenseCost() ? "Te queda poca energía. Recarga antes de defender otro relé." :
            "Te marco rutas en el mapa y puedo frenar a los monstruos durante una defensa.", 11, false, Color.White);
        copy.Dock = DockStyle.Fill;
        var title = Label("LUMA  /  UNIDAD DE APOYO", 11, true, cyan);
        title.Dock = DockStyle.Top;
        title.Height = 30;
        var briefing = new Panel { Dock = DockStyle.Fill, Padding = new Padding(94, 9, 12, 8) };
        briefing.Controls.Add(copy);
        briefing.Controls.Add(title);
        var guide = Button("VER GUÍA", LumaGuide);
        guide.Dock = DockStyle.Right;
        guide.Width = 122;
        assistant.Controls.Add(briefing);
        assistant.Controls.Add(guide);
        Add(assistant);

        if (player != null)
        {
            var levels = new TableLayoutPanel { ColumnCount = 3, Height = 89, RowCount = 1 };
            string[] labels = ["ENERGÍA", "CRISTALES", "NIVEL"];
            string[] values = [$"{player.Energia}%", save.Crystals.ToString(), NexusProgress.Level(save.Experience).ToString()];
            Color[] accents = [cyan, Color.FromArgb(228, 178, 255), Color.FromArgb(255, 211, 145)];
            for (int i = 0; i < labels.Length; i++)
            {
                levels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / labels.Length));
                var metric = new Panel { Dock = DockStyle.Fill, BackColor = surface, Padding = new Padding(13, 8, 6, 5) };
                var value = Label(values[i], 23, true, accents[i]);
                value.Dock = DockStyle.Top;
                value.Height = 44;
                var caption = Label(labels[i], 9, true, muted);
                caption.Dock = DockStyle.Fill;
                metric.Controls.Add(caption);
                metric.Controls.Add(value);
                levels.Controls.Add(metric, i, 0);
            }
            Add(levels);
            Info(player.Nombre, $"Estabilidad {player.Estabilidad}%   ·   XP {save.Experience}   ·   Sectores asegurados {exploredMissions}", 93);
        }
        Add(Button("MISIONES Y LOGROS", Missions));
        Add(Button("ARSENAL E INVENTARIO", Inventory));
    }

    void LumaGuide()
    {
        Screen("Unidad de apoyo LUMA", "Tu compañera de exploración y defensa.");
        Info("EN EL MAPA", "Sigue mis marcas verdes. Pulsa H para alternar la ruta entre la veta más cercana y el relé activo más cercano. Pulsa E al llegar.", 115);
        Info("EN COMBATE", "Pulsa Q para usar uno de mis dos pulsos por defensa. Dañan y ralentizan a todos los enemigos presentes, incluso a un Espectro en fase. Pulsa H para recibir un consejo sobre la amenaza más cercana al relé.", 145);
        Add(Button(player == null ? "CREAR PERFIL" : "IR A EXPLORACIÓN", player == null ? Profile : Explore, true));
    }

    void Profile()
    {
        Screen("Perfil del cadete", "Configura tu identidad para acceder a la simulación.");
        if (player != null)
        {
            Info("EXPLORADOR ACTIVO", "Nombre: " + player.Nombre + "\nEdad: " + player.Edad +
                "     Nivel: " + NexusProgress.Level(save.Experience) + "     XP: " + save.Experience, 118);
            Meter("ENERGÍA VITAL", player.Energia); Meter("ESTABILIDAD", player.Estabilidad);
            Add(Button("CONTINUAR EXPLORACIÓN", Explore, true)); return;
        }
        var card = Card(255);
        var l = Label("NOMBRE DEL EXPLORADOR", 11, true, cyan); l.SetBounds(22, 18, 380, 30);
        nameBox = new TextBox { Font = new Font("Segoe UI", 13), BackColor = Color.FromArgb(29, 49, 70), ForeColor = Color.White };
        nameBox.SetBounds(22, 52, 380, 36);
        var age = Label("EDAD", 11, true, cyan); age.SetBounds(22, 103, 250, 30);
        ageBox = new NumericUpDown { Minimum = 18, Maximum = 80, Value = 20, Font = new Font("Segoe UI", 12), BackColor = Color.FromArgb(29, 49, 70), ForeColor = Color.White };
        ageBox.SetBounds(22, 139, 130, 33);
        var activateProfileButton = Button("ACTIVAR PERFIL", () => {
            if (nameBox!.Text.Trim().Length < 2) { MessageBox.Show("Escribe un nombre de al menos dos caracteres."); return; }
            player = new Explorador(nameBox.Text.Trim(), (int)ageBox!.Value, 80, 90);
            status.Text = "● EXPLORADOR CONECTADO   •   " + player.Nombre.ToUpperInvariant(); Log("Cadete " + player.Nombre + " registrado"); Home();
        }, true);
        activateProfileButton.Dock = DockStyle.None; activateProfileButton.SetBounds(22, 190, 260, 44);
        card.Controls.AddRange(new Control[] { l, nameBox, age, ageBox, activateProfileButton }); Add(card);
    }

    bool RequirePlayer()
    {
        if (player != null) return true;
        MessageBox.Show("Primero registra tu perfil de explorador.", "NEXUS");
        Profile(); return false;
    }

    void Explore()
    {
        if (!RequirePlayer()) return;
        Cartography();
    }

    void Anomalies()
    {
        if (!RequirePlayer()) return;
        Screen("Anomalías IRIS", "Monitoreo de interferencia cuántica.");
        Meter("INTERFERENCIA CUÁNTICA", anomaly.NivelInterferencia);
        Info("ANÁLISIS DE RIESGO", "Interferencia actual: " + anomaly.NivelInterferencia +
            "%\nEnergía disponible: " + player!.Energia + "%\nGana la defensa para reducir 15 de interferencia. Una victoria consume 10 de energía.", 155);
        Add(Button("ANALIZAR E INTERVENIR", () => {
            if (anomaly.NivelInterferencia == 0) { MessageBox.Show("Anomalía neutralizada."); return; }
            if (player.Energia < 15) { MessageBox.Show("Energía insuficiente."); return; }
            if (!RunDefense(anomaly.NivelInterferencia >= 25 ? 2 : 1, false, 0)) return;
            player.ModificarEnergia(-10);
            anomaly.ReducirInterferencia(15);
            save.Interventions++;
            Award(15, "Interferencia reducida a " + anomaly.NivelInterferencia + "%");
            Anomalies();
        }, true));
    }

    void Cartography()
    {
        Screen("Cartografía dimensional", "Recolecta cristales, estabiliza los relés y abre los portales.");
        for (int i = 0; i < worlds.Length; i++)
        {
            int index = i;
            bool open = NexusCampaign.IsOpen(save, index);
            int cleared = NexusCampaign.Cleared(save, index);
            int goal = NexusCampaign.MissionGoal(index);
            string requirement = index == 2 ? "Gana una defensa en el Valle o en el Sector Abisal." :
                index >= 3 ? $"Estabiliza dos relés en {NexusCampaign.Regions[index - 1].Name}." : "";
            string detail = open ? $"{NexusCampaign.Regions[index].Brief}\nRelés: {cleared} · Objetivo: {goal}" : requirement;
            var card = Card(116);
            var button = Button(open ? "ENTRAR AL SECTOR" : "BLOQUEADO", () => OpenMap(index), true);
            button.Dock = DockStyle.Right;
            button.Width = 155;
            button.Enabled = open;
            var title = Label(worlds[index].ToUpperInvariant(), 14, true, cyan);
            title.Dock = DockStyle.Top;
            title.Height = 34;
            var description = Label(detail, 10, false, muted);
            description.Dock = DockStyle.Fill;
            var briefing = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 0, 8, 0) };
            briefing.Controls.Add(description);
            briefing.Controls.Add(title);
            card.Controls.Add(briefing);
            card.Controls.Add(button);
            Add(card);
        }
        Info("CONTROLES", "WASD / Flechas: mover   E: interactuar   H: pedir ruta a LUMA   Esc: volver a IRIS", 90);
    }

    bool RunDefense(int tier, bool boss, int returnTrack)
    {
        ChangeTrack(2);
        try
        {
            using var encounter = new NexusEncounterForm(tier, save, boss);
            return encounter.ShowDialog(Form.ActiveForm ?? this) == DialogResult.OK;
        }
        finally { ChangeTrack(returnTrack); }
    }

    void ChangeTrack(int track)
    {
        try { music.Set(save.MusicEnabled, save.MusicVolume, track); }
        catch (Exception ex) { status.Text = "Audio: " + ex.Message; }
    }

    void OpenMap(int index)
    {
        if (!RequirePlayer()) return;
        if (!NexusCampaign.IsOpen(save, index)) return;
        // Clear already collected crystals and resolved risks before launching the level.
        var lines = NexusWorld.Generate(index, index < maps.Length ? maps[index] : "").Split('|');
        for (int y = 0; y < lines.Length; y++)
        {
            char[] chars = lines[y].ToCharArray();
            for (int x = 0; x < chars.Length; x++)
            {
                string key = index + ":" + y + ":" + x;
                if ((chars[x] == '◆' && save.CollectedCrystals.Contains(key)) ||
                    (chars[x] == '⚠' && save.ResolvedRisks.Contains(key)))
                    chars[x] = '.';
            }
            lines[y] = new string(chars);
        }

        using var adventure = new NexusAdventureForm(index, string.Join("|", lines),
            (x, y, symbol) =>
            {
                string key = index + ":" + y + ":" + x;
                if (symbol == '◆')
                {
                    if (!save.CollectedCrystals.Add(key)) return false;
                    save.Crystals += 3;
                    if (save.ScannedCells.Add(key)) scannedSectors++;
                    Award(15, "Cristal recogido en " + NexusCampaign.Regions[index].Code + " (" + x + "," + y + ")");
                    return true;
                }
                if (symbol == '⚠')
                {
                    int cost = DefenseCost();
                    if (player == null || player.Energia < cost || !save.ResolvedRisks.Add(key)) return false;
                    player.ModificarEnergia(-cost);
                    player.ModificarEstabilidad(3 + save.StabilityUpgrade);
                    save.Interventions++;
                    save.Crystals += index + 2;
                    bool missionComplete = NexusCampaign.Cleared(save, index) == NexusCampaign.MissionGoal(index);
                    if (missionComplete) exploredMissions++;
                    Award(25 + index * 8 + (missionComplete ? 40 : 0),
                        (missionComplete ? "Sector asegurado en " : "Relé estabilizado en ") + NexusCampaign.Regions[index].Code);
                    if (missionComplete && index == worlds.Length - 1)
                        MessageBox.Show(Form.ActiveForm, "El Glaciar del Umbral está asegurado. Completaste la campaña dimensional.", "NEXUS / MISIÓN CUMPLIDA");
                    return true;
                }
                return false;
            },
            () => "◆ " + save.Crystals + " cristales    ⚡ " + player!.Energia +
                  "% energía    ★ " + save.Experience + " XP    •    Relés " +
                  NexusCampaign.Cleared(save, index) + "/" + NexusCampaign.MissionGoal(index),
            symbol => symbol != '⚠' || player!.Energia >= DefenseCost(),
            (x, y) => RunDefense(index + 1, index == 4 && x == 33 && y == 25, 1));
        ChangeTrack(1);
        try { adventure.ShowDialog(this); }
        finally { ChangeTrack(0); }
        Cartography();
    }

    int DefenseCost() => 10 - save.EnergyUpgrade;

    void Recharge()
    {
        if (!RequirePlayer()) return;
        player!.RecargarEnergia(30);
        save.RechargeCount++;
        Log("Recarga de energía completada: " + player.Energia + "%");
        MessageBox.Show("Recarga completada. Energía actual: " + player.Energia + "%", "NEXUS");
        Home();
    }

    void Missions()
    {
        Screen("Misiones y logros", "Objetivos, recompensas y progreso del explorador.");
        Hero("CENTRO DE MISIONES", "COMPLETA OBJETIVOS   /   OBTÉN EXPERIENCIA Y SUBE DE NIVEL");
        Info("RANGO DEL EXPLORADOR", "Nivel " + NexusProgress.Level(save.Experience) + "   •   " +
            save.Experience + " XP acumulados\nLogros desbloqueados: " + save.Achievements.Count + " / 4", 120);
        Meter("PROGRESO AL SIGUIENTE NIVEL", NexusProgress.LevelProgress(save.Experience));
        var missions = NexusProgress.Missions(save);
        for (int i = missions.Length - 1; i >= 0; i--)
        {
            var m = missions[i];
            bool completed = save.Achievements.Contains(m.id);
            Info((completed ? "★ COMPLETADA  /  " : "◇ EN CURSO  /  ") + m.title,
                m.detail + "\nProgreso: " + Math.Min(m.current, m.goal) + "/" + m.goal +
                "     Recompensa: " + m.reward + " XP", 112);
        }
    }

    void ToggleAnimations()
    {
        animationsEnabled = !animationsEnabled;
        Log("Animaciones " + (animationsEnabled ? "activadas" : "pausadas"));
        if (animatedHero != null && !animatedHero.IsDisposed) animatedHero.Invalidate();
        MessageBox.Show(animationsEnabled ? "Animaciones activadas." : "Animaciones pausadas.", "Preferencias NEXUS");
    }

    void History()
    {
        Screen("Bitácora de misiones", "Registro local de las acciones de esta sesión.");
        Info("RESUMEN DE OPERACIONES", "Inmersiones: " + exploredMissions + "     Escaneos: " + scannedSectors +
            "\nInterferencia: " + anomaly.NivelInterferencia + "%", 118);
        var card = Card(360);
        var log = new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill,
            ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None,
            BackColor = surface, ForeColor = Color.White, Font = new Font("Consolas", 11),
            Text = history.Count == 0 ? "No hay acciones registradas todavía." : string.Join(Environment.NewLine + Environment.NewLine, history) };
        card.Controls.Add(log); Add(card);
        Add(Button("COPIAR BITÁCORA", () => {
            if (history.Count == 0) { MessageBox.Show("La bitácora está vacía."); return; }
            Clipboard.SetText(string.Join(Environment.NewLine, history));
            MessageBox.Show("Bitácora copiada al portapapeles.");
        }, true));
    }


    void ResetShell()
    {
        animatedHero = null;
        while (Controls.Count > 0) Controls[0].Dispose();
        page = null!;
    }

    void Welcome()
    {
        ResetShell();
        var scene = new BufferedPanel { Dock = DockStyle.Fill, BackColor = bg };
        Bitmap artwork = LoadMenuArt();
        scene.Disposed += (_, _) => artwork.Dispose();
        scene.Paint += (_, e) => PaintMenuArt(e.Graphics, scene.ClientRectangle, artwork, false);
        animatedHero = scene;
        Controls.Add(scene);
        var actions = new FlowLayoutPanel {
            FlowDirection = FlowDirection.TopDown, WrapContents = false,
            BackColor = Color.FromArgb(17, 25, 56),
            Width = 365, Height = player == null ? 200 : 260, Padding = new Padding(12),
            Anchor = AnchorStyles.Left | AnchorStyles.Bottom
        };
        void Place()
        {
            actions.Location = new Point(78, Math.Max(300, scene.Height - actions.Height - 52));
        }
        scene.Resize += (_, _) => Place();
        Place();
        Button MenuButton(string text, Action action, bool primary = false)
        {
            var button = Button(text, action, primary);
            button.Dock = DockStyle.None;
            button.Width = 326;
            button.Height = 51;
            return button;
        }
        actions.Controls.Add(MenuButton(player == null ? "INICIAR NUEVA PARTIDA" : "CONTINUAR PARTIDA",
            () => { Build(); if (player == null) Profile(); else Home(); }, true));
        if (player != null) actions.Controls.Add(MenuButton("NUEVA PARTIDA", () => { Build(); NewGame(); }));
        actions.Controls.Add(MenuButton("CONFIGURACIÓN Y AUDIO", () => { Build(); MusicSettings(); }));
        actions.Controls.Add(MenuButton("SALIR DEL JUEGO", Close));
        scene.Controls.Add(actions);
        scene.BringToFront();
    }

    void NewGame()
    {
        if (MessageBox.Show("¿Iniciar desde cero? Se reemplazará la partida guardada.", "NEXUS",
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try { NexusProgress.Reset(); }
        catch (Exception ex) { MessageBox.Show("No se pudo reiniciar el guardado: " + ex.Message); return; }
        player = null;
        anomaly = new Anomalia("Interferencia Cuántica IRIS", 40);
        exploredMissions = 0; scannedSectors = 0;
        history.Clear();
        save.PlayerName = "";
        save.Experience = 0; save.Missions = 0; save.Scans = 0;
        save.Interventions = 0; save.RechargeCount = 0; save.Crystals = 0;
        save.EnergyUpgrade = 0; save.StabilityUpgrade = 0;
        save.ArmorUpgrade = 0; save.CapacitorUpgrade = 0;
        save.UnlockedWeapons = new() { 0 };
        save.ScannedCells.Clear(); save.CollectedCrystals.Clear(); save.ResolvedRisks.Clear(); save.Achievements.Clear();
        Profile();
    }

    void Inventory()
    {
        Screen("Inventario dimensional", "Recursos y equipamiento de tu explorador.");
        Hero("ALMACÉN IRIS", "CRISTALES ENERGÉTICOS   /   RECURSOS RECUPERADOS");
        Info("◆ CRISTALES DISPONIBLES", save.Crystals + " cristales\nRecolecta cristales en los mapas o durante inmersiones.", 120);
        Info("EQUIPAMIENTO", "Módulo de energía: nivel " + save.EnergyUpgrade +
            "\nEstabilizador dimensional: nivel " + save.StabilityUpgrade, 120);
        Info("ARSENAL", string.Join("\n", save.UnlockedWeapons.Order().Select(id => NexusCampaign.Weapons[id].Name)) +
            $"\nBlindaje: nv. {save.ArmorUpgrade} · Cargador: nv. {save.CapacitorUpgrade}", 160);
        Add(Button("IR A LA TIENDA DE MEJORAS", Shop, true));
        Add(Button("ABRIR CARTOGRAFÍA", Cartography));
    }

    void Shop()
    {
        Screen("Tienda IRIS", "Intercambia cristales por mejoras permanentes.");
        Info("SALDO DISPONIBLE", "◆ " + save.Crystals + " cristales", 90);
        Info("MÓDULO DE ENERGÍA", "Costo: 5 cristales por nivel. Reduce en 1 el costo de energía de cada defensa de relé. Máximo nivel 5.", 120);
        Add(Button("MEJORAR ENERGÍA  /  5 ◆", () => BuyUpgrade(true), true));
        Info("ESTABILIZADOR", "Costo: 5 cristales por nivel. Aumenta en 1 la estabilidad recuperada tras cada defensa de relé. Máximo nivel 5.", 120);
        Add(Button("MEJORAR ESTABILIDAD  /  5 ◆", () => BuyUpgrade(false), true));
        Info("MÓDULOS DE COMBATE", $"Blindaje nv. {save.ArmorUpgrade}/3 (+20 por nivel) · Cargador nv. {save.CapacitorUpgrade}/3 (+1 por arma y nivel)", 100);
        Add(Button("REFORZAR BLINDAJE  /  6 ◆", () => BuyCombatUpgrade(true)));
        Add(Button("AMPLIAR CARGADORES  /  5 ◆", () => BuyCombatUpgrade(false)));
        for (int id = 1; id < NexusCampaign.Weapons.Length; id++)
        {
            int index = id;
            var weapon = NexusCampaign.Weapons[id];
            Info(weapon.Name, weapon.Description, 90);
            bool owned = save.UnlockedWeapons.Contains(id);
            var button = Button(owned ? "EN EL ARSENAL" : $"COMPRAR  /  {weapon.Cost} ◆", () => BuyWeapon(index));
            button.Enabled = !owned;
            Add(button);
        }

    }

    void BuyWeapon(int index)
    {
        if (!RequirePlayer() || save.UnlockedWeapons.Contains(index)) return;
        var weapon = NexusCampaign.Weapons[index];
        if (save.Crystals < weapon.Cost) { MessageBox.Show("Cristales insuficientes."); return; }
        save.Crystals -= weapon.Cost;
        save.UnlockedWeapons.Add(index);
        Log("Arma desbloqueada: " + weapon.Name);
        Shop();
    }

    void BuyCombatUpgrade(bool armor)
    {
        if (!RequirePlayer()) return;
        int level = armor ? save.ArmorUpgrade : save.CapacitorUpgrade;
        int cost = armor ? 6 : 5;
        if (level >= 3) { MessageBox.Show("Esta mejora ya está al máximo."); return; }
        if (save.Crystals < cost) { MessageBox.Show("Cristales insuficientes."); return; }
        save.Crystals -= cost;
        if (armor) save.ArmorUpgrade++; else save.CapacitorUpgrade++;
        Log(armor ? "Blindaje reforzado" : "Cargadores ampliados");
        Shop();
    }

    void BuyUpgrade(bool energy)
    {
        if (!RequirePlayer()) return;
        int level = energy ? save.EnergyUpgrade : save.StabilityUpgrade;
        if (level >= 5) { MessageBox.Show("Esta mejora ya está al nivel máximo."); return; }
        if (save.Crystals < 5) { MessageBox.Show("Necesitas al menos 5 cristales."); return; }
        save.Crystals -= 5;
        if (energy) save.EnergyUpgrade++; else save.StabilityUpgrade++;
        Log("Mejora comprada: " + (energy ? "energía" : "estabilidad"));
        Shop();
    }

    void MusicSettings()
    {
        Screen("Configuración de audio", "Música ambiental original sintetizada para NEXUS.");
        Info("BANDA SONORA", "Música: " + (save.MusicEnabled ? "activada" : "desactivada") +
            "\nVolumen: " + save.MusicVolume + "%", 120);
        Add(Button(save.MusicEnabled ? "SILENCIAR MÚSICA" : "ACTIVAR MÚSICA", () =>
        {
            save.MusicEnabled = !save.MusicEnabled;
            ApplyMusic();
        }, true));
        Add(Button("VOLUMEN BAJO  /  15%", () => { save.MusicVolume = 15; ApplyMusic(); }));
        Add(Button("VOLUMEN MEDIO  /  35%", () => { save.MusicVolume = 35; ApplyMusic(); }));
        Add(Button("VOLUMEN ALTO  /  85%", () => { save.MusicVolume = 85; save.MusicEnabled = true; ApplyMusic(); }));
        Add(Button("PROBAR AUDIO DEL SISTEMA", () => System.Media.SystemSounds.Asterisk.Play()));
    }

    void ApplyMusic()
    {
        try { music.Set(save.MusicEnabled, save.MusicVolume); }
        catch (Exception ex) { MessageBox.Show("Error de audio: " + ex.Message); }
        Persist();
        MusicSettings();
    }

    void About()
    {
        Screen("Acerca de NEXUS", "Campaña Umbral Dimensional.");
        Hero("NEXUS", "UMBRAL DIMENSIONAL");
        Info("ARQUITECTURA", "Windows Forms en C# y .NET 8. Reutiliza las entidades originales Explorador y Anomalia.\nGuardado automático en AppData local. La aplicación de consola original permanece sin modificaciones. Atajos: Ctrl+1 a Ctrl+5 para navegar, Ctrl+L para la bitácora.", 145);
    }
}
