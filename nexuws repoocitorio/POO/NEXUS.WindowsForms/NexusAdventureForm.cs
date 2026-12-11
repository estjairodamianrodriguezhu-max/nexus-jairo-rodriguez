using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NEXUS.WindowsForms;

// A keyboard-controlled, top-down 2D level. World coordinates are tile-based.
public sealed class NexusAdventureForm : Form
{
    private sealed class GameSurface : Control
    {
        public GameSurface()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
        }
    }

    private readonly string[] rows;
    private readonly int world;
    private readonly NexusTerrain terrain;
    private readonly Func<int, int, char, bool> defend;
    private readonly Func<SectorEvent[]?> refreshEvents;
    private readonly Func<string> useMedkit;
    private readonly Func<int, int, char, int, bool> interact;
    private readonly Func<string> hud;
    private readonly GameSurface surface = new() { Dock = DockStyle.Fill };
    private readonly Label info = new()
    {
        Dock = DockStyle.Bottom, Height = 80, BackColor = Color.FromArgb(10, 22, 39),
        ForeColor = Color.FromArgb(195, 232, 244), Font = new Font("Segoe UI", 11),
        TextAlign = ContentAlignment.MiddleCenter
    };
    private int px = 2, py = 2;
    private int tick;
    private int lastActionTick = -20;
    private int facing;
    private readonly List<Keys> movement = [];
    private int motionStarted = -20;
    private int motionTicks = 7;
    private int fromX = 2, fromY = 2;
    private float cadetX = 2, cadetY = 2;
    private float cameraX, cameraY;
    private bool sprinting;
    private int footfalls;
    private readonly NexusParticles steps = new();
    private readonly Action<GameCue> sfx;
    private readonly bool training;
    private readonly Func<char, bool> canInteract;
    private readonly Bitmap[] explorer = LoadExplorer();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 25 };
    private const int Tile = 76;
    private int viewColumns = 11;
    private int viewRows = 7;
    private bool showMiniMap = true;
    private char lumaTarget = '◆';
    private Point[] route = [];
    private float robotX = 2, robotY = 2;

    internal NexusAdventureForm(int world, string map, Func<int, int, char, int, bool> interact, Func<string> hud, Func<char, bool> canInteract, Func<int, int, char, bool> defend,
        Func<SectorEvent[]?> refreshEvents, Func<string> useMedkit, Action<GameCue> sfx, bool training = false)
    {
        this.world = world;
        this.sfx = sfx;
        this.training = training;
        if (training) lumaTarget = NexusSectorEvents.Cache;
        this.defend = defend;
        this.refreshEvents = refreshEvents;
        this.useMedkit = useMedkit;
        terrain = new NexusTerrain(NexusCampaign.Regions[world], world);
        this.interact = interact;
        this.hud = hud;
        this.canInteract = canInteract;
        rows = map.Split('|');
        Text = "NEXUS  /  " + NexusCampaign.Regions[world].Title;
        Size = new Size(1220, 820);
        MinimumSize = new Size(820, 550);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(5, 12, 26);
        KeyPreview = true;
        Controls.Add(surface);
        Controls.Add(info);
        surface.Paint += Draw;
        timer.Tick += (_, _) => Animate();
        Shown += (_, _) =>
        {
            ApplyEvents();
            UpdateRoute();
            sfx(GameCue.Portal);
            timer.Start();
            UpdateInfo(RouteHint());
        };
        Disposed += (_, _) =>
        {
            timer.Dispose();
            terrain.Dispose();
            foreach (var sprite in explorer) sprite.Dispose();
        };
        KeyDown += OnKey;
        KeyUp += (_, e) => movement.Remove(e.KeyCode);
        Deactivate += (_, _) => movement.Clear();
    }

    private char At(int x, int y)
    {
        if (x < 0 || y < 0 || y >= rows.Length || x >= rows[y].Length) return '#';
        return rows[y][x];
    }

    private static Point Direction(Keys key) => key switch
    {
        Keys.W or Keys.Up => new(0, -1), Keys.S or Keys.Down => new(0, 1),
        Keys.A or Keys.Left => new(-1, 0), Keys.D or Keys.Right => new(1, 0), _ => Point.Empty
    };

    private void Animate()
    {
        tick++;
        if (tick % 40 == 0 && ApplyEvents()) UpdateInfo("Nueva rotación de actividades detectada. " + RouteHint());
        float fraction = Math.Clamp((tick - motionStarted) / (float)motionTicks, 0, 1);
        float blend = fraction * fraction * (3 - 2 * fraction);
        cadetX = fromX + (px - fromX) * blend;
        cadetY = fromY + (py - fromY) * blend;
        if (fraction >= 1 && movement.Count > 0 && ActiveForm == this)
            TryMove(Direction(movement[^1]));
        else if (fraction >= 1 && movement.Count == 0) sprinting = false;
        robotX += (cadetX - robotX) * .17f;
        robotY += (cadetY - robotY) * .17f;
        float targetX = Math.Clamp(cadetX - viewColumns / 2, 0, NexusWorld.Width - viewColumns);
        float targetY = Math.Clamp(cadetY - viewRows / 2, 0, NexusWorld.Height - viewRows);
        cameraX += (targetX - cameraX) * .36f;
        cameraY += (targetY - cameraY) * .36f;
        steps.Advance(.025);
        surface.Invalidate();
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        Point direction = Direction(e.KeyCode);
        if (direction != Point.Empty)
        {
            // Preserve KeyUp to release held keys even when Windows repeats a key.
            e.Handled = true;
            if (!movement.Contains(e.KeyCode))
            {
                movement.Add(e.KeyCode);
                if (tick - motionStarted >= motionTicks) TryMove(direction);
            }
            return;
        }

        switch (e.KeyCode)
        {
            case Keys.E: case Keys.Space:
                if (tick - lastActionTick >= 10)
                {
                    Interact();
                    lastActionTick = tick;
                }
                e.SuppressKeyPress = true;
                return;
            case Keys.H:
                lumaTarget = lumaTarget switch { '◆' => '⚠', '⚠' => NexusSectorEvents.Cache, _ => '◆' };
                UpdateRoute();
                UpdateInfo(RouteHint());
                e.SuppressKeyPress = true;
                return;
            case Keys.B:
                if (tick - lastActionTick >= 10)
                {
                    UpdateInfo(useMedkit());
                    lastActionTick = tick;
                }
                e.SuppressKeyPress = true;
                return;
            case Keys.M: showMiniMap = !showMiniMap; surface.Invalidate(); UpdateInfo(showMiniMap ? "Minimapa activado." : "Minimapa oculto."); return;
            case Keys.Oemplus: case Keys.Add: ChangeZoom(-1); return;
            case Keys.OemMinus: case Keys.Subtract: ChangeZoom(1); return;
            case Keys.Escape: Close(); return;
            default: return;
        }
    }

    private void TryMove(Point step)
    {
        facing = step.X < 0 ? 2 : step.X > 0 ? 3 : step.Y < 0 ? 1 : 0;
        int nx = px + step.X, ny = py + step.Y;
        char target = At(nx, ny);
        if (target is '#' or '~')
        {
            if (tick - motionStarted >= 12) UpdateInfo("Terreno bloqueado. Busca otro camino.");
            return;
        }

        fromX = px;
        fromY = py;
        px = nx;
        py = ny;
        motionStarted = tick;
        bool sprint = (ModifierKeys & Keys.Shift) != Keys.None;
        footfalls++;
        bool wet = world != 3 && (At(nx + 1, ny) == '~' || At(nx - 1, ny) == '~' ||
            At(nx, ny + 1) == '~' || At(nx, ny - 1) == '~');
        if (sprint && !sprinting) sfx(GameCue.Boost);
        else if (!sprint || footfalls % 2 == 0) sfx(wet ? GameCue.Splash : GameCue.Step);
        sprinting = sprint;
        motionTicks = sprint ? 4 : 7;
        Color dust = world == 4 ? Color.LightSkyBlue : world == 3 ? Color.Orange : Color.BurlyWood;
        steps.Burst(new PointF(fromX * Tile + Tile / 2, fromY * Tile + Tile / 2 + 22),
            dust, sprint ? 9 : 4, sprint ? 71 : 34, 2.4f, .38);
        UpdateRoute();
        UpdateInfo(target switch
        {
            '◆' or NexusSectorEvents.Vein => "Veta de cristal. Pulsa E para abrir la extracción.",
            '⚠' or NexusSectorEvents.Rift => "Amenaza dimensional. Pulsa E para abrir la defensa.",
            NexusSectorEvents.Cache => "Caja de suministros. Pulsa E para recuperar su contenido.",
            _ => RouteHint()
        });
    }

    private void ChangeZoom(int direction)
    {
        viewColumns = Math.Clamp(viewColumns + direction * 2, 9, 19);
        viewRows = Math.Clamp(viewRows + direction, 6, 12);
        UpdateInfo("Zoom actualizado.");
        surface.Invalidate();
    }

    private bool ApplyEvents()
    {
        SectorEvent[]? events = refreshEvents();
        if (events == null) return false;
        for (int y = 0; y < rows.Length; y++)
        {
            var row = rows[y].ToCharArray();
            for (int x = 0; x < row.Length; x++)
                if (NexusSectorEvents.IsEvent(row[x])) row[x] = '.';
            rows[y] = new string(row);
        }
        foreach (SectorEvent activity in events)
            SetTile(activity.Position.X, activity.Position.Y, activity.Symbol);
        UpdateRoute();
        return true;
    }

    private void SetTile(int x, int y, char tile)
    {
        var row = rows[y].ToCharArray();
        row[x] = tile;
        rows[y] = new string(row);
    }

    private void Interact()
    {
        char current = At(px, py);
        bool mine = current is '◆' or NexusSectorEvents.Vein;
        bool defense = current is '⚠' or NexusSectorEvents.Rift;
        if (!mine && !defense && current != NexusSectorEvents.Cache)
        {
            UpdateInfo("Aquí no hay una actividad. Sigue la ruta de LUMA.");
            return;
        }
        if (!canInteract(current))
        {
            UpdateInfo("Energía insuficiente. Usa B si tienes un botiquín o recarga en IRIS.");
            return;
        }

        int bonus = 0;
        timer.Stop();
        try
        {
            if (mine)
            {
                using var activity = new NexusMiningForm(unchecked(world * 7823 + px * 197 + py * 491), sfx);
                if (activity.ShowDialog(this) != DialogResult.OK) { UpdateInfo("Veta pendiente."); return; }
                bonus = activity.Bonus;
            }
            if (defense && !defend(px, py, current)) { UpdateInfo("Amenaza pendiente."); return; }

            if (interact(px, py, current, bonus))
            {
                SetTile(px, py, '.');
                steps.Burst(new PointF(px * Tile + Tile / 2, py * Tile + Tile / 2), Color.Aquamarine, 21, 108, 3);
                sfx(defense ? GameCue.Mission : GameCue.Recovery);
                if (training && current == NexusSectorEvents.Cache) DialogResult = DialogResult.OK;
                if (mine) lumaTarget = '⚠';
                UpdateRoute();
                UpdateInfo(mine ? $"Extracción completada. Bonificación de precisión: +{bonus} cristales." :
                    defense ? "Amenaza neutralizada." : "Suministros recuperados.");
            }
        }
        finally { timer.Start(); }
        surface.Invalidate();
    }

    private void UpdateRoute() => route = NexusLuma.FindRoute(rows, new Point(px, py), lumaTarget);

    private string RouteHint()
    {
        string target = lumaTarget switch { '◆' => "una veta", '⚠' => "una defensa", _ => "una caja" };
        if (route.Length == 0) return $"No detecto {target} al alcance. Usa H para cambiar de objetivo.";
        if (route.Length == 1) return $"Llegamos a {target}. Pulsa E para interactuar.";
        return $"Te marqué la ruta hasta {target}. Quedan {route.Length - 1} pasos.";
    }

    private void UpdateInfo(string message) => info.Text =
        "LUMA  /  " + message + Environment.NewLine + hud() + Environment.NewLine +
        "WASD: mover  ·  Mayús: correr  ·  E: usar  ·  H: ruta  ·  B: botiquín  ·  M: mapa  ·  +/-: zoom";

    private void DrawMiniMap(Graphics g)
    {
        const int cell = 4;
        int left = Math.Max(8, surface.ClientSize.Width - NexusWorld.Width * cell - 22);
        int top = 12;
        using var backdrop = new SolidBrush(Color.FromArgb(220, 5, 18, 34));
        using var land = new SolidBrush(Color.FromArgb(43, 105, 105));
        using var water = new SolidBrush(Color.FromArgb(24, 70, 145));
        using var rock = new SolidBrush(Color.FromArgb(62, 67, 79));
        using var hazard = new SolidBrush(Color.FromArgb(238, 102, 82));
        using var gem = new SolidBrush(Color.FromArgb(80, 236, 251));
        g.FillRectangle(backdrop, left - 8, top - 8, NexusWorld.Width * cell + 16, NexusWorld.Height * cell + 30);
        for (int y = 0; y < NexusWorld.Height; y++)
        for (int x = 0; x < NexusWorld.Width; x++)
        {
            char c = At(x, y);
            g.FillRectangle(c == '~' ? water : c == '#' ? rock : c is '⚠' or NexusSectorEvents.Rift ? hazard : c is '◆' or NexusSectorEvents.Vein ? gem : c == NexusSectorEvents.Cache ? Brushes.PaleGreen : land,
                left + x * cell, top + y * cell, cell, cell);
        }
        foreach (Point step in route)
            g.FillRectangle(Brushes.Aquamarine, left + step.X * cell + 1, top + step.Y * cell + 1, 2, 2);
        g.FillEllipse(Brushes.White, left + px * cell - 3, top + py * cell - 3, 10, 10);
        using var font = new Font("Segoe UI", 9, FontStyle.Bold);
        g.DrawString(NexusCampaign.Regions[world].Code + "  /  MAPA 40 × 30", font, Brushes.White, left, top + NexusWorld.Height * cell + 3);
    }

    internal static Bitmap[] LoadExplorer()
    {
        using var stream = typeof(NexusAdventureForm).Assembly.GetManifestResourceStream("Nexus.Explorer")!;
        using var sheet = new Bitmap(stream);
        var sprites = new Bitmap[4];
        int width = sheet.Width / 2;
        int height = sheet.Height / 2;
        for (int i = 0; i < sprites.Length; i++)
        {
            using var raw = sheet.Clone(new Rectangle(i % 2 * width, i / 2 * height, width, height),
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            int left = width, right = 0, top = height, bottom = 0;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var pixel = raw.GetPixel(x, y);
                if (pixel.R - pixel.G > 45 && pixel.B - pixel.G > 42)
                {
                    raw.SetPixel(x, y, Color.Transparent);
                    continue;
                }
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y);
            }
            sprites[i] = raw.Clone(Rectangle.FromLTRB(left, top, right + 1, bottom + 1),
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        }
        return sprites;
    }

    private void Draw(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.FromArgb(5, 12, 26));
        int cols = viewColumns, count = viewRows;
        float trackX = Math.Clamp(cameraX, 0, NexusWorld.Width - cols);
        float trackY = Math.Clamp(cameraY, 0, NexusWorld.Height - count);
        int startX = (int)trackX, startY = (int)trackY;
        float slideX = (trackX - startX) * Tile, slideY = (trackY - startY) * Tile;
        float scale = Math.Min((surface.ClientSize.Width - 24f) / (cols * Tile),
            (surface.ClientSize.Height - 24f) / (count * Tile));
        if (scale <= 0) return;
        float ox = (surface.ClientSize.Width - cols * Tile * scale) / 2f;
        float oy = (surface.ClientSize.Height - count * Tile * scale) / 2f;
        GraphicsState viewport = g.Save();
        g.SetClip(new RectangleF(ox, oy, cols * Tile * scale, count * Tile * scale));
        g.TranslateTransform(ox - slideX * scale, oy - slideY * scale);
        g.ScaleTransform(scale, scale);
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;

        terrain.BeginFrame(startX, startY, Tile, tick / 2);
        int columnsToDraw = Math.Min(cols + 1, NexusWorld.Width - startX);
        int rowsToDraw = Math.Min(count + 1, NexusWorld.Height - startY);
        for (int y = 0; y < rowsToDraw; y++)
        for (int x = 0; x < columnsToDraw; x++)
        {
            int wx = startX + x, wy = startY + y;
            char c = At(wx, wy);
            int left = x * Tile, top = y * Tile;
            var rect = new Rectangle(left, top, Tile, Tile);
            Shoreline edges = Shoreline.None;
            if (c == '~')
            {
                if (At(wx, wy - 1) != '~') edges |= Shoreline.North;
                if (At(wx + 1, wy) != '~') edges |= Shoreline.East;
                if (At(wx, wy + 1) != '~') edges |= Shoreline.South;
                if (At(wx - 1, wy) != '~') edges |= Shoreline.West;
            }
            terrain.Draw(g, rect, c, wx, wy, edges);
        }
        for (int y = 0; y < rowsToDraw; y++)
        for (int x = 0; x < columnsToDraw; x++)
            DrawScenery(g, x * Tile, y * Tile, startX + x, startY + y, At(startX + x, startY + y));

        using var trail = new SolidBrush(Color.FromArgb(180, Color.Aquamarine));
        foreach (Point step in route.Skip(1))
        {
            if (step.X < startX || step.Y < startY || step.X >= startX + columnsToDraw || step.Y >= startY + rowsToDraw) continue;
            int centerX = (step.X - startX) * Tile + Tile / 2;
            int centerY = (step.Y - startY) * Tile + Tile / 2 + 14;
            g.FillEllipse(trail, centerX - 4, centerY - 4, 8, 8);
        }

        steps.Draw(g, -startX * Tile, -startY * Tile);
        float cx = (cadetX - startX) * Tile + Tile / 2;
        float cy = (cadetY - startY) * Tile + Tile / 2;
        int sinceMove = tick - motionStarted;
        float bob = sinceMove < motionTicks ? -(float)Math.Sin(sinceMove * Math.PI / motionTicks) * (sprinting ? 8 : 4) :
            (float)Math.Sin(tick * .12) * .65f;
        using var shadow = new SolidBrush(Color.FromArgb(153, 0, 0, 0));
        g.FillEllipse(shadow, cx - 24, cy + 21, 48, 13);
        var sprite = explorer[facing];
        const int height = 94;
        float width = height * (float)sprite.Width / sprite.Height;
        if (sprinting && sinceMove < motionTicks)
        {
            using var aura = new SolidBrush(Color.FromArgb(46, 101, 250, 231));
            g.FillEllipse(aura, cx - 30, cy - 1, 60, 26);
        }
        g.DrawImage(sprite, cx - width / 2, cy + 28 - height + bob, width, height);
        float robotSide = cx > (cols - 1) * Tile ? -35 : 35;
        NexusLuma.Draw(g, (robotX - startX) * Tile + Tile / 2 + robotSide,
            (robotY - startY) * Tile + Tile / 2 - 28, .66f, tick);
        g.TranslateTransform(slideX, slideY);
        DrawAtmosphere(g, cols * Tile, count * Tile);
        g.Restore(viewport);
        if (showMiniMap) DrawMiniMap(g);
    }
    private void DrawScenery(Graphics g, int left, int top, int x, int y, char tile)
    {
        int asset = tile switch
        {
            '◆' or NexusSectorEvents.Vein => 0,
            '⚠' or NexusSectorEvents.Rift or '⌂' => 1,
            NexusSectorEvents.Cache => 2,
            '.' when (x * 53 + y * 19) % 19 == 0 => world == 4 ? 4 : world == 3 ? 5 : 3,
            '#' when (x * 11 + y * 79) % 4 == 0 => world == 4 ? 4 : world == 3 ? 5 : 3,
            _ => -1
        };
        if (asset < 0) return;
        float intensity = .5f + .5f * (float)Math.Sin(tick * .12 + x * .73 + y);
        bool objective = tile is '◆' or '⚠' or NexusSectorEvents.Vein or NexusSectorEvents.Rift or NexusSectorEvents.Cache;
        using var shadow = new SolidBrush(Color.FromArgb(128, 0, 0, 0));
        g.FillEllipse(shadow, left + 12, top + 50, 52, 19);
        if (objective)
        {
            Color signal = asset == 0 ? Color.Cyan : asset == 1 ? Color.OrangeRed : Color.PaleGreen;
            using var halo = new Pen(Color.FromArgb(75 + (int)(90 * intensity), signal), 1.6f);
            g.DrawEllipse(halo, left + 7, top + 41, 62, 31);
        }
        NexusArt.DrawProp(g, asset, new RectangleF(left - 11, top - 13, 98, 92));
    }

    private void DrawAtmosphere(Graphics g, int width, int height)
    {
        var bounds = new Rectangle(0, 0, width, height);
        Color mist = world switch
        {
            2 => Color.FromArgb(53, 154, 178, 151),
            3 => Color.FromArgb(43, 190, 98, 47),
            4 => Color.FromArgb(53, 187, 218, 241),
            _ => Color.FromArgb(30, 148, 187, 206)
        };
        using var haze = new LinearGradientBrush(bounds, mist, Color.FromArgb(55, 3, 10, 24), 82f);
        g.FillRectangle(haze, bounds);

        Color accent = world switch
        {
            1 => Color.LightSkyBlue, 2 => Color.LightGreen, 3 => Color.Orange, 4 => Color.Azure, _ => Color.PaleTurquoise
        };
        using var particles = new SolidBrush(Color.FromArgb(world == 3 ? 165 : 112, accent));
        using var rain = new Pen(Color.FromArgb(97, accent), 1.2f);
        for (int i = 0; i < 36; i++)
        {
            int x = (i * 311 + tick * (i % 3 + 1)) % width;
            int y = (i * 157 + tick * (world == 1 ? 8 : world == 4 ? 2 : 1)) % height;
            if (world == 1)
            {
                g.DrawLine(rain, x, y, x - 5, y + 12);
                continue;
            }
            float size = 1 + i % 3;
            g.FillEllipse(particles, x, world == 3 ? height - y : y, size, size);
        }

    }

}
