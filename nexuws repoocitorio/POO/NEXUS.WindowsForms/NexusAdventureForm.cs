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
    private readonly Func<int, int, bool> defend;
    private readonly Func<int, int, char, bool> interact;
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
    private int movedAt = -20;
    private readonly Func<char, bool> canInteract;
    private readonly Bitmap[] explorer = LoadExplorer();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 50 };
    private const int Tile = 76;
    private int viewColumns = 11;
    private int viewRows = 7;
    private bool showMiniMap = true;
    private char lumaTarget = '◆';
    private Point[] route = [];
    private float robotX = 2, robotY = 2;

    public NexusAdventureForm(int world, string map, Func<int, int, char, bool> interact, Func<string> hud, Func<char, bool> canInteract, Func<int, int, bool> defend)
    {
        this.world = world;
        this.defend = defend;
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
        timer.Tick += (_, _) =>
        {
            tick++;
            robotX += (px - robotX) * .3f;
            robotY += (py - robotY) * .3f;
            surface.Invalidate();
        };
        Shown += (_, _) => { UpdateRoute(); timer.Start(); UpdateInfo(RouteHint()); };
        Disposed += (_, _) =>
        {
            timer.Dispose();
            terrain.Dispose();
            foreach (var sprite in explorer) sprite.Dispose();
        };
        KeyDown += OnKey;
    }

    private char At(int x, int y)
    {
        if (x < 0 || y < 0 || y >= rows.Length || x >= rows[y].Length) return '#';
        return rows[y][x];
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        int dx = 0, dy = 0;
        switch (e.KeyCode)
        {
            case Keys.W: case Keys.Up: dy = -1; break;
            case Keys.S: case Keys.Down: dy = 1; break;
            case Keys.A: case Keys.Left: dx = -1; break;
            case Keys.D: case Keys.Right: dx = 1; break;
            case Keys.E: case Keys.Space:
                if (tick - lastActionTick >= 5)
                {
                    Interact();
                    lastActionTick = tick;
                }
                e.SuppressKeyPress = true;
                return;
            case Keys.H:
                lumaTarget = lumaTarget == '◆' ? '⚠' : '◆';
                UpdateRoute();
                UpdateInfo(RouteHint());
                e.SuppressKeyPress = true;
                return;
            case Keys.M: showMiniMap = !showMiniMap; surface.Invalidate(); UpdateInfo(showMiniMap ? "Minimapa activado." : "Minimapa oculto."); return;
            case Keys.Oemplus: case Keys.Add: ChangeZoom(-1); return;
            case Keys.OemMinus: case Keys.Subtract: ChangeZoom(1); return;
            case Keys.Escape: Close(); return;
            default: return;
        }
        e.SuppressKeyPress = true;
        facing = dx < 0 ? 2 : dx > 0 ? 3 : dy < 0 ? 1 : 0;
        int nx = px + dx, ny = py + dy;
        char target = At(nx, ny);
        if (target == '#' || target == '~')
        {
            UpdateInfo("Terreno bloqueado: busca otro camino.");
            return;
        }
        px = nx; py = ny;
        movedAt = tick;
        UpdateRoute();
        UpdateInfo(target == '◆' ? "Veta de cristal. Pulsa E para abrir la extracción." :
            target == '⚠' ? "Amenaza dimensional. Pulsa E para abrir la defensa." :
            RouteHint());
        surface.Invalidate();
    }

    private void ChangeZoom(int direction)
    {
        viewColumns = Math.Clamp(viewColumns + direction * 2, 9, 19);
        viewRows = Math.Clamp(viewRows + direction, 6, 12);
        UpdateInfo("Zoom actualizado.");
        surface.Invalidate();
    }

    private void Interact()
    {
        char current = At(px, py);
        if (current != '◆' && current != '⚠')
        {
            UpdateInfo("Aquí no hay recursos ni riesgos. Acércate a un símbolo brillante.");
            return;
        }
        if (!canInteract(current))
        {
            UpdateInfo("Energía insuficiente. Recarga en el centro IRIS.");
            return;
        }

        timer.Stop();
        try
        {
            if (!(current == '◆' ? Mine() : defend(px, py)))
            {
                UpdateInfo(current == '◆' ? "Veta pendiente. Puedes volver a extraerla." :
                    "Riesgo pendiente. Puedes volver a intentarlo.");
                return;
            }
        }
        finally { timer.Start(); }

        if (interact(px, py, current))
        {
            var chars = rows[py].ToCharArray();
            chars[px] = '.';
            rows[py] = new string(chars);
            if (current == '◆') lumaTarget = '⚠';
            UpdateRoute();
            UpdateInfo(current == '◆' ? "Veta agotada. Cristales añadidos al inventario." :
                "Relé asegurado. Consulta el atlas al regresar a IRIS.");
        }
        surface.Invalidate();
    }

    private bool Mine()
    {
        using var activity = new NexusMiningForm();
        return activity.ShowDialog(this) == DialogResult.OK;
    }

    private void UpdateRoute() => route = NexusLuma.FindRoute(rows, new Point(px, py), lumaTarget);

    private string RouteHint()
    {
        string target = lumaTarget == '◆' ? "una veta" : "un relé";
        if (route.Length == 0) return $"No detecto {target} al alcance. Usa H para cambiar de objetivo.";
        if (route.Length == 1) return $"Llegamos a {target}. Pulsa E para interactuar.";
        return $"Te marqué la ruta hasta {target}. Quedan {route.Length - 1} pasos.";
    }

    private void UpdateInfo(string message) => info.Text =
        "LUMA  /  " + message + Environment.NewLine + hud() + Environment.NewLine +
        "WASD: mover  ·  E: interactuar  ·  H: alternar veta / relé  ·  M: mapa  ·  +/-: zoom  ·  Esc: salir";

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
            g.FillRectangle(c == '~' ? water : c == '#' ? rock : c == '⚠' ? hazard : c == '◆' ? gem : land,
                left + x * cell, top + y * cell, cell, cell);
        }
        foreach (Point step in route)
            g.FillRectangle(Brushes.Aquamarine, left + step.X * cell + 1, top + step.Y * cell + 1, 2, 2);
        g.FillEllipse(Brushes.White, left + px * cell - 3, top + py * cell - 3, 10, 10);
        using var font = new Font("Segoe UI", 9, FontStyle.Bold);
        g.DrawString(NexusCampaign.Regions[world].Code + "  /  MAPA 40 × 30", font, Brushes.White, left, top + NexusWorld.Height * cell + 3);
    }

    private static Bitmap[] LoadExplorer()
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
        int startX = Math.Clamp(px - cols / 2, 0, Math.Max(0, NexusWorld.Width - cols));
        int startY = Math.Clamp(py - count / 2, 0, Math.Max(0, NexusWorld.Height - count));
        float scale = Math.Min((surface.ClientSize.Width - 24f) / (cols * Tile),
            (surface.ClientSize.Height - 24f) / (count * Tile));
        if (scale <= 0) return;
        float ox = (surface.ClientSize.Width - cols * Tile * scale) / 2f;
        float oy = (surface.ClientSize.Height - count * Tile * scale) / 2f;
        g.TranslateTransform(ox, oy);
        g.ScaleTransform(scale, scale);

        using var crystal = new SolidBrush(Color.FromArgb(60, 239, 255));
        using var danger = new SolidBrush(Color.FromArgb(247, 92, 70));
        using var baseBrush = new SolidBrush(Color.FromArgb(120, 196, 145));
        using var text = new Font("Segoe UI", 21, FontStyle.Bold);

        for (int y = 0; y < count; y++)
        for (int x = 0; x < cols; x++)
        {
            int wx = startX + x, wy = startY + y;
            char c = At(wx, wy);
            int left = x * Tile, top = y * Tile;
            var rect = new Rectangle(left, top, Tile, Tile);
            terrain.Draw(g, rect, c, wx, wy, tick, c == '~' && At(wx, wy - 1) != '~');
            if (c == '◆')
            {
                Point[] gem = { new(left + 38, top + 11), new(left + 58, top + 36),
                    new(left + 38, top + 62), new(left + 18, top + 36) };
                using (var halo = new SolidBrush(Color.FromArgb(65,60,239,255))) g.FillEllipse(halo,left+5,top+5,66,66);
                g.FillPolygon(crystal, gem);
                g.FillPolygon(Brushes.Teal,new Point[]{gem[0],gem[1],gem[2],new(left+38,top+36)});
                g.DrawPolygon(Pens.White, gem);
            }
            if (c == '⚠')
            {
                Point[] triangle = { new(left + 38, top + 10), new(left + 65, top + 59), new(left + 11, top + 59) };
                g.FillPolygon(danger, triangle);
                g.DrawString("!", text, Brushes.White, left + 30, top + 22);
            }
            if (c == '⌂')
            {
                g.FillRectangle(baseBrush, left + 18, top + 30, 40, 29);
                g.DrawString("⌂", text, Brushes.White, left + 23, top + 10);
            }
            if (c == '●') g.FillEllipse(Brushes.Gold, left + 25, top + 25, 26, 26);
            if (c == '?') g.DrawString("?", text, Brushes.DimGray, left + 27, top + 18);
        }

        using var trail = new SolidBrush(Color.FromArgb(180, Color.Aquamarine));
        foreach (Point step in route.Skip(1))
        {
            if (step.X < startX || step.Y < startY || step.X >= startX + cols || step.Y >= startY + count) continue;
            int centerX = (step.X - startX) * Tile + Tile / 2;
            int centerY = (step.Y - startY) * Tile + Tile / 2 + 14;
            g.FillEllipse(trail, centerX - 4, centerY - 4, 8, 8);
        }

        int cx = (px - startX) * Tile + Tile / 2;
        int cy = (py - startY) * Tile + Tile / 2;
        int sinceMove = tick - movedAt;
        float bob = sinceMove < 7 ? (float)Math.Sin(sinceMove * .85) * 3 : (float)Math.Sin(tick * .13) * .7f;
        using var shadow = new SolidBrush(Color.FromArgb(130, 0, 0, 0));
        g.FillEllipse(shadow, cx - 23, cy + 21, 46, 13);
        var sprite = explorer[facing];
        const int height = 94;
        float width = height * (float)sprite.Width / sprite.Height;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(sprite, cx - width / 2, cy + 28 - height + bob, width, height);
        DrawAtmosphere(g, cols * Tile, count * Tile);
        GraphicsState robotClip = g.Save();
        g.SetClip(new Rectangle(0, 0, cols * Tile, count * Tile));
        float robotSide = cx > (cols - 1) * Tile ? -35 : 35;
        NexusLuma.Draw(g, (robotX - startX) * Tile + Tile / 2 + robotSide,
            (robotY - startY) * Tile + Tile / 2 - 28, .66f, tick);
        g.Restore(robotClip);
        g.ResetTransform();
        if (showMiniMap) DrawMiniMap(g);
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

        using var particles = new SolidBrush(world == 3 ? Color.FromArgb(145, 255, 167, 68) :
            Color.FromArgb(90, 210, 239, 249));
        for (int i = 0; i < 27; i++)
        {
            int x = (i * 311 + tick * (i % 3 + 1)) % width;
            int y = (i * 157 + tick * (world == 4 ? 2 : 1)) % height;
            float size = 1 + i % 4;
            g.FillEllipse(particles, x, y, size, size);
        }
    }

}
