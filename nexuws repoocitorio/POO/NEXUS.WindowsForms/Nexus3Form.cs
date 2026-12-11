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
    readonly Color bg = GamePalette.Background;
    readonly Color surface = GamePalette.Panel;
    readonly Color cyan = Color.FromArgb(99, 247, 223);
    readonly Color muted = Color.FromArgb(167, 191, 214);
    readonly System.Windows.Forms.Timer animation = new() { Interval = 65 };
    readonly Random rng = new();
    Panel page = null!;
    Label? sectionHeading;
    readonly Dictionary<string, NexusCommandButton> navigation = new();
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
    readonly NexusVoice voice = new();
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
        music.Play(GameCue.Mission);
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
            save.Medkits = loaded.Medkits;
            save.EffectsEnabled = loaded.EffectsEnabled;
            save.VoiceEnabled = loaded.VoiceEnabled;
            save.RemixEnabled = loaded.RemixEnabled;
            save.SurvivalBest = loaded.SurvivalBest;
            save.BossRushBestSeconds = loaded.BossRushBestSeconds;
            save.TrainingCompleted = loaded.TrainingCompleted;
            save.DailyContract = loaded.DailyContract;
            save.CompletedSectorEvents = loaded.CompletedSectorEvents;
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
        Shown += (_, _) =>
        {
            Restore();
            Splash();
            animation.Start();
            music.SetEffects(save.EffectsEnabled);
            ChangeTrack(0);
        };
        FormClosing += (_, _) =>
        {
            Persist();
            voice.Dispose();
            music.Dispose();
        };
    }

    Label Label(string text, int size = 11, bool bold = false, Color? color = null)
        => new() { Text = text, Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular), ForeColor = color ?? Color.White, BackColor = Color.Transparent, AutoSize = false };

    Button Button(string title, Action action, bool primary = false)
    {
        var button = new NexusCommandButton(title, primary) { Dock = DockStyle.Top, Height = 54 };
        button.Click += (_, _) => action();
        return button;
    }

    Panel Card(int height)
    {
        var card = new BufferedPanel { Height = height, Dock = DockStyle.Top, BackColor = bg, Padding = new Padding(23, 13, 18, 13) };
        card.Paint += (_, e) =>
        {
            if (card.Width < 35 || card.Height < 25) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new Rectangle(1, 4, card.Width - 4, card.Height - 9);
            using var path = GamePalette.Plate(bounds, 15);
            using var fill = new LinearGradientBrush(bounds, surface, Color.FromArgb(12, 19, 41), 15f);
            using var border = new Pen(GamePalette.Edge);
            using var light = new Pen(GamePalette.Violet, 2);
            g.FillPath(fill, path);
            g.DrawPath(border, path);
            g.DrawLine(light, 1, 14, 1, Math.Min(card.Height - 14, 46));
            g.DrawLine(light, bounds.Right - 30, bounds.Bottom, bounds.Right - 10, bounds.Bottom);
        };
        return card;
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
        var nav = new Panel { Dock = DockStyle.Left, Width = 226, BackColor = Color.FromArgb(15, 22, 47), Padding = new Padding(10, 12, 10, 12) };
        var top = new BufferedPanel { Dock = DockStyle.Top, Height = 74, BackColor = Color.FromArgb(15, 27, 53), Padding = new Padding(24, 3, 16, 3) };
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 33, BackColor = Color.FromArgb(14, 23, 45), Padding = new Padding(20, 0, 6, 0) };
        page = new Panel { Dock = DockStyle.Fill, BackColor = bg, AutoScroll = true, Padding = new Padding(24, 14, 24, 18) };
        Controls.Add(page); Controls.Add(bottom); Controls.Add(top); Controls.Add(nav);

        var brand = Label("NEXUS", 25, true, cyan);
        brand.Dock = DockStyle.Top; brand.Height = 58;
        brand.TextAlign = ContentAlignment.MiddleCenter;
        var menu = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        nav.Controls.Add(menu); nav.Controls.Add(brand);

        void PushNav(Control item)
        {
            item.Dock = DockStyle.Top;
            menu.Controls.Add(item);
            menu.Controls.SetChildIndex(item, 0);
        }
        void Group(string name, params (string id, string label, Action open)[] entries)
        {
            var header = Label(name, 9, true, GamePalette.Violet);
            header.Height = 30; header.TextAlign = ContentAlignment.MiddleLeft;
            PushNav(header);
            foreach (var (id, label, open) in entries)
            {
                var item = (NexusCommandButton)Button(label, () => { SelectSection(id); open(); });
                item.Height = 42;
                navigation[id] = item;
                PushNav(item);
            }
        }
        Group("OPERACIONES", ("Inicio", "Centro de mando", Home), ("Atlas", "Atlas de sectores", Explore),
            ("Modos", "Modos de juego", Modes), ("Academia", "Academia narrada", Academy),
            ("Anomalías", "Defensa IRIS", Anomalies), ("Misiones", "Misiones y logros", Missions), ("Contratos", "Contrato de campo", FieldContract), ("Bitácora", "Bitácora", History));
        Group("EQUIPAMIENTO", ("Perfil", "Perfil del cadete", Profile), ("Inventario", "Arsenal e inventario", Inventory),
            ("Tienda", "Tienda IRIS", Shop), ("LUMA", "Suministros LUMA", LumaGuide), ("Recarga", "Recargar energía", Recharge));
        Group("SISTEMA", ("Audio", "Audio y ajustes", MusicSettings), ("Acerca de", "Acerca de NEXUS", About));
        PushNav(Button("Volver a la portada", Welcome));

        sectionHeading = Label("Centro de mando", 18, true);
        sectionHeading.Dock = DockStyle.Fill;
        sectionHeading.TextAlign = ContentAlignment.MiddleLeft;
        clock = Label("", 9, true, cyan); clock.Dock = DockStyle.Right; clock.Width = 182; clock.TextAlign = ContentAlignment.MiddleRight;
        top.Controls.Add(sectionHeading); top.Controls.Add(clock);
        top.Paint += (_, e) =>
        {
            using var line = new Pen(GamePalette.Violet, 2);
            e.Graphics.DrawLine(line, 0, top.Height - 2, top.Width, top.Height - 2);
        };
        status = Label("●  RED IRIS  /  EN LÍNEA", 9, true, cyan);
        status.Dock = DockStyle.Fill;
        status.TextAlign = ContentAlignment.MiddleLeft;
        bottom.Controls.Add(status);
    }

    void SelectSection(string id)
    {
        foreach (var (name, item) in navigation) item.Selected = id == name;
        if (sectionHeading != null && navigation.TryGetValue(id, out var current))
            sectionHeading.Text = current.Text;
    }

    void ClearPage()
    {
        voice.Stop();
        animatedHero = null;
        while (page.Controls.Count > 0)
            page.Controls[0].Dispose();
        page.AutoScrollPosition = Point.Empty;
    }

    void Screen(string title, string subtitle)
    {
        ClearPage();
        var banner = Card(104);
        var h = Label(title, 22, true);
        h.Dock = DockStyle.Top;
        h.Height = 44;
        var description = Label(subtitle, 10, false, muted);
        description.Dock = DockStyle.Fill;
        banner.Controls.Add(description);
        banner.Controls.Add(h);
        Add(banner);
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
        SelectSection("Inicio");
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
        AddGrid([Button("Modos de juego", Modes), Button("Academia narrada", Academy)], 57);
        Add(Button("Contrato diario de campo", FieldContract));
        Add(Button("MISIONES Y LOGROS", Missions));
        Add(Button("ARSENAL E INVENTARIO", Inventory));
    }

    void LumaGuide()
    {
        SelectSection("LUMA");
        Screen("Unidad de apoyo LUMA", "Tu compañera de exploración y defensa.");
        Info("EN EL MAPA", "Sigue mis marcas verdes. Pulsa H para alternar la ruta entre vetas, defensas y cajas de suministros. Pulsa E al llegar.", 115);
        Info("SUMINISTROS DE LUMA", $"Botiquines: {save.Medkits}/12. Pulsa B para recuperar 25 de energía y 25 de estabilidad en el mapa, o 40 de blindaje en defensa.", 108);
        Add(Button("Solicitar botiquín  /  2 cristales", () =>
        {
            if (!RequirePlayer()) return;
            if (save.Medkits >= 12 || save.Crystals < 2)
            {
                MessageBox.Show("Necesitas 2 cristales y espacio para un botiquín.");
                return;
            }
            save.Crystals -= 2;
            save.Medkits++;
            Log("LUMA entregó un botiquín.");
            LumaGuide();
        }, true));
        Info("EN COMBATE", "Q usa un pulso, H pide consejo, F pide una recarga de emergencia por defensa y B aplica un botiquín.", 105);
        Add(Button(player == null ? "CREAR PERFIL" : "IR A EXPLORACIÓN", player == null ? Profile : Explore, true));
    }

    void Profile()
    {
        SelectSection("Perfil");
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
            status.Text = "● EXPLORADOR CONECTADO   •   " + player.Nombre.ToUpperInvariant(); Log("Cadete " + player.Nombre + " registrado"); Academy();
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

    void Modes()
    {
        SelectSection("Modos");
        Screen("Modos de juego", "Entrena y compite por tus marcas personales con el arsenal completo.");
        Info("CAMPAÑA IRIS", "Explora los cinco sectores, cierra anomalías y conserva tu progreso y tus recursos.", 105);
        Add(Button("Entrar al atlas", Explore, true));
        Info("SUPERVIVENCIA", $"Resiste oleadas crecientes. Recupera blindaje y munición entre rondas. Récord personal: {save.SurvivalBest} oleadas.", 105);
        Add(Button("Jugar Supervivencia", () => PlayChallenge(DefenseMode.Survival), true));
        string best = save.BossRushBestSeconds == 0 ? "aún sin marca" : TimeSpan.FromSeconds(save.BossRushBestSeconds).ToString(@"mm\:ss");
        Info("ASALTO DE JEFES", $"Tres rondas con jefes reforzados. Prioriza al Gólem, al Espectro y al Núcleo. Mejor tiempo: {best}.", 105);
        Add(Button("Jugar Asalto de jefes", () => PlayChallenge(DefenseMode.BossRush), true));
        Add(Button("Academia y prácticas", Academy));
    }

    NexusSave LoanEquipment(bool training) => new()
    {
        ArmorUpgrade = training ? 3 : 2,
        CapacitorUpgrade = 2,
        Medkits = 3,
        UnlockedWeapons = Enumerable.Range(0, NexusCampaign.Weapons.Length).ToHashSet()
    };

    void PlayChallenge(DefenseMode mode)
    {
        if (!RequirePlayer()) return;
        ChangeTrack(mode == DefenseMode.Survival ? 3 : 4);
        try
        {
            using var encounter = new NexusEncounterForm(3, LoanEquipment(false), false, () => { }, music.Play, mode);
            DialogResult result = encounter.ShowDialog(this);
            if (mode == DefenseMode.Survival && encounter.ClearedWaves > save.SurvivalBest)
            {
                save.SurvivalBest = encounter.ClearedWaves;
                Log($"Nuevo récord de Supervivencia: {save.SurvivalBest} oleadas.");
            }
            if (mode == DefenseMode.BossRush && result == DialogResult.OK &&
                (save.BossRushBestSeconds == 0 || encounter.DurationSeconds < save.BossRushBestSeconds))
            {
                save.BossRushBestSeconds = encounter.DurationSeconds;
                Log($"Nuevo récord de Asalto de jefes: {save.BossRushBestSeconds} segundos.");
            }
        }
        finally { ChangeTrack(0); }
        Modes();
    }

    void Academy()
    {
        SelectSection("Academia");
        string name = player?.Nombre ?? "cadete";
        Screen("Academia de LUMA", $"Hola, {name}. Elige una práctica. Cada lección incluye narración, texto y un ejercicio.");
        LessonChoice("exploracion", "Exploración", "Aprende a moverte, correr y seguir la ruta que marca LUMA.");
        LessonChoice("mineria", "Extracción", "Escanea una veta, corta con precisión y estabiliza el cristal.");
        LessonChoice("combate", "Defensa", "Apunta, recarga y usa el apoyo de LUMA antes de proteger un relé real.");
        Add(Button("Ir a campaña", Explore));
    }

    void LessonChoice(string key, string title, string detail)
    {
        string completed = save.TrainingCompleted.Contains(key) ? " · Completada" : "";
        Info(title + completed, detail, 88);
        Add(Button("Abrir práctica de " + title.ToLowerInvariant(), () => Lesson(key, title), true));
    }

    void Lesson(string key, string title)
    {
        SelectSection("Academia");
        string name = player?.Nombre ?? "cadete";
        string directions = key switch
        {
            "exploracion" => "Muévete con las flechas o con W, A, S y D. Mantén Mayúsculas para correr. Sigue la ruta verde hasta la caja y pulsa E al llegar. Pulsa H para alternar el objetivo marcado y M para ver el minimapa.",
            "mineria" => "Primero alinea el dial con la señal y confirma. Luego pulsa Espacio cuando la línea blanca entre en la zona turquesa, dos veces. Memoriza la secuencia y reprodúcela con las teclas uno a cuatro. Al final, recoge el cristal.",
            _ => "Mueve el ratón y haz clic para disparar a los drones. Usa R para recargar y las teclas uno a seis para cambiar de arma. Q activa mi pulso. B restaura blindaje si tienes botiquines. F pide munición de emergencia cuando queda poca. Neutraliza al menos tres drones."
        };
        string narration = $"Cadete {name}. Soy Luma. Bienvenido a la práctica de {title.ToLowerInvariant()}. {directions}";
        Screen(title, "Práctica de la Academia de LUMA");
        Info("INSTRUCCIONES DE LUMA", narration, 162);
        var voiceStatus = Label("", 10, false, muted);
        voiceStatus.Height = 51;
        void Narrate()
        {
            voice.Speak(narration, out string result);
            voiceStatus.Text = result;
        }
        AddGrid([Button("Escuchar instrucciones", Narrate), Button("Iniciar práctica", () =>
        {
            if (!RequirePlayer()) return;
            if (save.VoiceEnabled) Narrate();
            if (Practice(key))
            {
                if (save.TrainingCompleted.Add(key)) Log($"Práctica de {title.ToLowerInvariant()} completada.");
                music.Play(GameCue.Mission);
                MessageBox.Show(this, $"Buen trabajo, {player!.Nombre}. Práctica de {title.ToLowerInvariant()} completada.", "LUMA");
            }
            Academy();
        }, true)], 57);
        Add(voiceStatus);
        Add(Button("Volver a la academia", Academy));
        if (save.VoiceEnabled) Narrate();
    }

    bool Practice(string key)
    {
        ChangeTrack(5);
        try
        {
            if (key == "mineria")
            {
                using var training = new NexusMiningForm(142, music.Play);
                return training.ShowDialog(this) == DialogResult.OK;
            }
            if (key == "combate")
            {
                using var training = new NexusEncounterForm(1, LoanEquipment(true), false, () => { },
                    music.Play, DefenseMode.Training);
                return training.ShowDialog(this) == DialogResult.OK;
            }

            string[] trainingMap = NexusWorld.Generate(0, maps[0]).Split('|');
            for (int y = 0; y < trainingMap.Length; y++)
                trainingMap[y] = trainingMap[y].Replace('◆', '.').Replace('⚠', '.');
            char[] row = trainingMap[2].ToCharArray();
            row[7] = NexusSectorEvents.Cache;
            trainingMap[2] = new string(row);
            using var map = new NexusAdventureForm(0, string.Join("|", trainingMap),
                (_, _, tile, _) => tile == NexusSectorEvents.Cache,
                () => "Práctica · Recupera la caja marcada por LUMA",
                _ => true, (_, _, _) => false, () => null, () => "Esta práctica no consume botiquines.",
                music.Play, training: true);
            return map.ShowDialog(this) == DialogResult.OK;
        }
        finally
        {
            voice.Stop();
            ChangeTrack(0);
        }
    }

    void Explore()
    {
        if (!RequirePlayer()) return;
        Cartography();
    }

    void Anomalies()
    {
        SelectSection("Anomalías");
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
        SelectSection("Atlas");
        Screen("Cartografía dimensional", "Recolecta cristales, estabiliza los relés y abre los portales.");
        for (int i = 0; i < worlds.Length; i++)
        {
            int index = i;
            bool open = NexusCampaign.IsOpen(save, index);
            int cleared = NexusCampaign.Cleared(save, index);
            int goal = NexusCampaign.MissionGoal(index);
            string requirement = index == 2 ? "Gana una defensa en el Valle o en el Sector Abisal." :
                index >= 3 ? $"Estabiliza dos relés en {NexusCampaign.Regions[index - 1].Name}." : "";
            var next = NexusSectorEvents.Next(DateTimeOffset.UtcNow, index).ToLocalTime();
            string detail = open ? $"{NexusCampaign.Regions[index].Brief}\nRelés {cleared}/{goal} · Siguiente rotación {next:dd/MM HH:mm}" : requirement;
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
        Info("ROTACIONES DE SECTOR", "Cada ocho horas aparecen vetas, una caja de suministros y una incursión en nuevas ubicaciones. H marca la actividad y B usa un botiquín.", 105);
    }

    bool RunDefense(int tier, bool boss, int returnTrack)
    {
        ChangeTrack(2);
        try
        {
            using var encounter = new NexusEncounterForm(tier, save, boss, Persist, music.Play);
            return encounter.ShowDialog(Form.ActiveForm ?? this) == DialogResult.OK;
        }
        finally { ChangeTrack(returnTrack); }
    }

    void ChangeTrack(int track) => music.Set(save.MusicEnabled, save.MusicVolume, track, save.RemixEnabled);

    void OpenMap(int index)
    {
        if (!RequirePlayer()) return;
        if (!NexusCampaign.IsOpen(save, index)) return;
        // Clear already collected crystals and resolved risks before launching the level.
        var original = NexusWorld.Generate(index, index < maps.Length ? maps[index] : "").Split('|');
        string[] lines = (string[])original.Clone();
        long activeCycle = -1;
        SectorEvent[]? RefreshEvents()
        {
            long cycle = NexusSectorEvents.Cycle(DateTimeOffset.UtcNow, index);
            if (cycle == activeCycle) return null;
            activeCycle = cycle;
            return NexusSectorEvents.Generate(original, index, cycle)
                .Where(activity => !save.CompletedSectorEvents.Contains(activity.Key(index, cycle))).ToArray();
        }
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
            (x, y, symbol, bonus) =>
            {
                string key = index + ":" + y + ":" + x;
                if (NexusSectorEvents.IsEvent(symbol))
                {
                    var activity = new SectorEvent(new Point(x, y), symbol);
                    if (!save.CompletedSectorEvents.Add(activity.Key(index, activeCycle))) return false;
                    if (symbol == NexusSectorEvents.Cache)
                    {
                        save.Medkits = Math.Min(12, save.Medkits + 1);
                        save.Crystals += 2;
                    }
                    else if (symbol == NexusSectorEvents.Rift)
                    {
                        player!.ModificarEnergia(-DefenseCost());
                        save.Crystals += 5 + index;
                    }
                    else save.Crystals += 4 + bonus;
                    ContractTask task = symbol switch
                    {
                        NexusSectorEvents.Cache => ContractTask.Recover,
                        NexusSectorEvents.Rift => ContractTask.Defend,
                        _ => ContractTask.Extract
                    };
                    save.DailyContract.Record(task, DateTimeOffset.UtcNow);
                    Award(20 + index * 4, "Actividad de rotación completada en " + worlds[index]);
                    return true;
                }
                if (symbol == '◆')
                {
                    if (!save.CollectedCrystals.Add(key)) return false;
                    save.Crystals += 3 + bonus;
                    save.DailyContract.Record(ContractTask.Extract, DateTimeOffset.UtcNow);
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
                    save.DailyContract.Record(ContractTask.Defend, DateTimeOffset.UtcNow);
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
                  "% energía    + " + save.Medkits + " botiquines    •    Relés " +
                  NexusCampaign.Cleared(save, index) + "/" + NexusCampaign.MissionGoal(index),
            symbol => symbol is not ('⚠' or NexusSectorEvents.Rift) || player!.Energia >= DefenseCost(),
            (x, y, symbol) => RunDefense(index + 1, symbol == '⚠' && index == 4 && x == 33 && y == 25, 1),
            RefreshEvents,
            () =>
            {
                if (save.Medkits == 0) return "No quedan botiquines. Pídeme uno en el centro IRIS.";
                if (player!.Energia == 100 && player.Estabilidad == 100) return "Estado al máximo. Guarda el botiquín.";
                save.Medkits--;
                player.ModificarEnergia(25);
                player.ModificarEstabilidad(25);
                Log("LUMA aplicó un botiquín en el mapa.");
                music.Play(GameCue.Heal);
                return "Botiquín aplicado. Recuperaste energía y estabilidad.";
            }, music.Play);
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

    void FieldContract()
    {
        SelectSection("Contratos");
        Screen("Contrato diario de campo", "Completa los tres objetivos de IRIS. Se renueva a medianoche UTC.");
        var contract = save.DailyContract;
        contract.UpdateDay(DateTimeOffset.UtcNow);
        Info("EXTRACCIÓN", contract.Extracted ? "✓ Cristal recuperado" : "Completa una extracción de cristal.", 88);
        Info("DEFENSA", contract.Defended ? "✓ Amenaza neutralizada" : "Gana la defensa de un relé o una incursión.", 88);
        Info("RECUPERACIÓN", contract.Recovered ? "✓ Suministros recuperados" : "Recoge una caja de suministros de una rotación.", 88);
        var claim = Button(contract.Claimed ? "Recompensa cobrada" : "Cobrar 6 cristales y 45 XP", () =>
        {
            if (!RequirePlayer() || !contract.TryClaim(DateTimeOffset.UtcNow)) { FieldContract(); return; }
            save.Crystals += 6;
            Award(45, "Contrato diario de campo completado");
            FieldContract();
        }, true);
        claim.Enabled = contract.Complete && !contract.Claimed;
        Add(claim);
        Add(Button("Abrir atlas", Explore));
    }

    void Missions()
    {
        SelectSection("Misiones");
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
        SelectSection("Bitácora");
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
        voice.Stop();
        animatedHero = null;
        while (Controls.Count > 0) Controls[0].Dispose();
        navigation.Clear();
        sectionHeading = null;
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
        save.Medkits = 2;
        save.DailyContract = new();
        save.SurvivalBest = 0;
        save.BossRushBestSeconds = 0;
        save.TrainingCompleted.Clear();
        save.CompletedSectorEvents.Clear();
        save.ScannedCells.Clear(); save.CollectedCrystals.Clear(); save.ResolvedRisks.Clear(); save.Achievements.Clear();
        Profile();
    }

    void Inventory()
    {
        SelectSection("Inventario");
        Screen("Inventario dimensional", "Recursos y equipamiento de tu explorador.");
        Info("SUMINISTROS", $"{save.Crystals} cristales   ·   {save.Medkits} botiquines", 88);
        Add(Button("Ver suministros de LUMA", LumaGuide));
        Info("MÓDULOS", $"Energía {save.EnergyUpgrade}/5   ·   Estabilidad {save.StabilityUpgrade}/5   ·   Blindaje {save.ArmorUpgrade}/3   ·   Cargador {save.CapacitorUpgrade}/3", 88);
        AddGrid(save.UnlockedWeapons.Order().Select(id => WeaponCard(id, false)).ToArray(), 169);
        Add(Button("Abrir tienda de mejoras", Shop, true));
    }

    void AddGrid(Control[] items, int cardHeight)
    {
        if (items.Length == 0) return;
        int rows = (items.Length + 1) / 2;
        var grid = new TableLayoutPanel { ColumnCount = 2, RowCount = rows, Height = rows * cardHeight };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (int row = 0; row < rows; row++)
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, cardHeight));
        for (int i = 0; i < items.Length; i++)
        {
            items[i].Dock = DockStyle.Fill;
            items[i].Margin = new Padding(2);
            grid.Controls.Add(items[i], i % 2, i / 2);
        }
        Add(grid);
    }

    Panel WeaponCard(int id, bool forSale)
    {
        var weapon = NexusCampaign.Weapons[id];
        var card = Card(forSale ? 192 : 169);
        var name = Label(weapon.Name, 13, true, weapon.Beam);
        name.Dock = DockStyle.Top; name.Height = 31;
        var stats = Label($"{weapon.Magazine + save.CapacitorUpgrade} cargadas   ·   {weapon.Reserve} en reserva", 9, true, muted);
        stats.Dock = DockStyle.Top; stats.Height = 24;
        var description = Label(weapon.Description, 10);
        description.Dock = DockStyle.Fill;
        card.Controls.Add(description);
        if (forSale)
        {
            bool owned = save.UnlockedWeapons.Contains(id);
            var buy = Button(owned ? "En el arsenal" : $"Comprar · {weapon.Cost} cristales", () => BuyWeapon(id));
            buy.Dock = DockStyle.Bottom; buy.Height = 43;
            buy.Enabled = !owned;
            card.Controls.Add(buy);
        }
        card.Controls.Add(stats);
        card.Controls.Add(name);
        return card;
    }

    Panel UpgradeCard(string title, string description, int cost, Action purchase)
    {
        var card = Card(147);
        var name = Label(title, 13, true, GamePalette.Violet);
        name.Dock = DockStyle.Top; name.Height = 28;
        var detail = Label(description, 9, false, muted);
        detail.Dock = DockStyle.Fill;
        var buy = Button($"Mejorar · {cost} cristales", purchase);
        buy.Dock = DockStyle.Bottom; buy.Height = 41;
        card.Controls.Add(detail); card.Controls.Add(buy); card.Controls.Add(name);
        return card;
    }

    void Shop()
    {
        SelectSection("Tienda");
        Screen("Fabricación IRIS", $"{save.Crystals} cristales disponibles para armas y módulos.");
        AddGrid(Enumerable.Range(0, NexusCampaign.Weapons.Length).Select(id => WeaponCard(id, true)).ToArray(), 192);
        AddGrid([
            UpgradeCard($"Energía · {save.EnergyUpgrade}/5", "Reduce en 1 el coste de defensa de cada relé.", 5, () => BuyUpgrade(true)),
            UpgradeCard($"Estabilidad · {save.StabilityUpgrade}/5", "Recupera 1 punto extra después de defender un relé.", 5, () => BuyUpgrade(false)),
            UpgradeCard($"Blindaje · {save.ArmorUpgrade}/3", "Añade 20 puntos de blindaje por nivel.", 6, () => BuyCombatUpgrade(true)),
            UpgradeCard($"Cargador · {save.CapacitorUpgrade}/3", "Añade un proyectil a todos los cargadores por nivel.", 5, () => BuyCombatUpgrade(false))
        ], 147);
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
        SelectSection("Audio");
        Screen("Audio y ajustes", "Configura la música, los efectos y la voz de LUMA.");
        var audio = Card(164);
        var title = Label($"Banda sonora · {save.MusicVolume}%", 14, true, cyan);
        title.Height = 36; title.Dock = DockStyle.Top;
        var volume = new TrackBar { Minimum = 0, Maximum = 100, TickFrequency = 10, Value = save.MusicVolume,
            Height = 49, BackColor = GamePalette.Background, Dock = DockStyle.Top };
        volume.ValueChanged += (_, _) => title.Text = $"Banda sonora · {volume.Value}%";
        var apply = Button("Aplicar volumen", () => { save.MusicVolume = volume.Value; ApplyMusic(); }, true);
        apply.Dock = DockStyle.Bottom; apply.Height = 49;
        audio.Controls.Add(apply); audio.Controls.Add(volume); audio.Controls.Add(title);
        Add(audio);
        Add(Button(save.MusicEnabled ? "Silenciar música" : "Activar música", () =>
        {
            save.MusicVolume = volume.Value;
            save.MusicEnabled = !save.MusicEnabled;
            ApplyMusic();
        }));
        Add(Button(save.EffectsEnabled ? "Silenciar efectos" : "Activar efectos", () =>
        {
            save.EffectsEnabled = !save.EffectsEnabled;
            music.SetEffects(save.EffectsEnabled);
            Persist();
            MusicSettings();
        }));
        Add(Button(save.VoiceEnabled ? "Desactivar narración automática" : "Activar narración automática", () =>
        {
            save.VoiceEnabled = !save.VoiceEnabled;
            Persist();
            MusicSettings();
        }));
        Add(Button(save.RemixEnabled ? "Usar mezcla ambiental" : "Usar mezcla remix", () =>
        {
            save.RemixEnabled = !save.RemixEnabled;
            ApplyMusic();
        }));
        Add(Button(animationsEnabled ? "Desactivar animaciones del menú" : "Activar animaciones del menú",
            () => { animationsEnabled = !animationsEnabled; MusicSettings(); }));
    }

    void ApplyMusic()
    {
        ChangeTrack(0);
        Persist();
        MusicSettings();
    }

    void About()
    {
        SelectSection("Acerca de");
        Screen("Acerca de NEXUS", "Campaña Umbral Dimensional.");
        Hero("NEXUS", "UMBRAL DIMENSIONAL");
        Info("ARQUITECTURA", "Windows Forms en C# y .NET 8. Reutiliza las entidades originales Explorador y Anomalia.\nGuardado automático en AppData local. La aplicación de consola original permanece sin modificaciones. Atajos: Ctrl+1 a Ctrl+5 para navegar, Ctrl+L para la bitácora.", 145);
    }
}
