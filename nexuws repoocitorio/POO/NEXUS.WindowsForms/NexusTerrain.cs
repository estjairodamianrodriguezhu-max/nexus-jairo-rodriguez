using System.Drawing.Drawing2D;

namespace NEXUS.WindowsForms;

[Flags]
internal enum Shoreline { None = 0, North = 1, East = 2, South = 4, West = 8 }

internal sealed class NexusTerrain : IDisposable
{
    private readonly Bitmap groundImage, stoneImage, waterImage;
    private readonly TextureBrush ground, stone, water;
    private readonly Color reflection;
    private readonly int world;

    public NexusTerrain(NexusRegion region, int world)
    {
        this.world = world;
        reflection = world == 3 ? Color.Orange : world == 4 ? Color.Azure : Color.LightCyan;
        using var stream = typeof(NexusTerrain).Assembly.GetManifestResourceStream("Nexus.Terrain")!;
        using var atlas = new Bitmap(stream);
        groundImage = Crop(atlas, world);
        stoneImage = Crop(atlas, 5);
        waterImage = BuildWater(region.Water, reflection);
        ground = new TextureBrush(groundImage, WrapMode.TileFlipXY);
        stone = new TextureBrush(stoneImage, WrapMode.TileFlipXY);
        water = new TextureBrush(waterImage, WrapMode.TileFlipXY);
    }

    private static Bitmap Crop(Bitmap atlas, int cell)
    {
        int width = atlas.Width / 3, height = atlas.Height / 2;
        return atlas.Clone(new Rectangle(cell % 3 * width + 8, cell / 3 * height + 8, width - 16, height - 16),
            System.Drawing.Imaging.PixelFormat.Format24bppRgb);
    }

    private static Bitmap BuildWater(Color deep, Color bright)
    {
        const int size = 220;
        var texture = new Bitmap(size, size);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            double river = Math.Sin(y * .27 + Math.Sin(x * .05) * 2 + Math.Sin(x * .13) * .7) *
                Math.Cos(x * .08 + y * .05) + Math.Sin(x * .23 + y * .31) * .22;
            int light = (int)(Math.Pow(Math.Max(0, river), 2) * 30);
            texture.SetPixel(x, y, Color.FromArgb(
                (deep.R * (100 - light) + bright.R * light) / 100,
                (deep.G * (100 - light) + bright.G * light) / 100,
                (deep.B * (100 - light) + bright.B * light) / 100));
        }
        return texture;
    }

    public void BeginFrame(int startX, int startY, int tileSize, int time)
    {
        var x = -startX * tileSize;
        var y = -startY * tileSize;
        using var soil = new Matrix(.69f, 0, 0, .69f, x, y);
        using var rock = new Matrix(.44f, 0, 0, .44f, x, y);
        using var flow = new Matrix(.84f, 0, 0, .84f, x + time % 370, y + time % 740 * .5f);
        ground.Transform = soil;
        stone.Transform = rock;
        water.Transform = flow;
    }

    public void Draw(Graphics g, Rectangle rect, char tile, int x, int y, Shoreline edges)
    {
        g.FillRectangle(tile == '~' ? water : ground, rect);
        if (tile == '~')
        {
            if (edges != Shoreline.None) DrawShore(g, rect, edges);
            return;
        }

        if (tile == '#')
        {
            Point[] ridge = [new(rect.Left + 3, rect.Top + 59), new(rect.Left + 13, rect.Top + 25),
                new(rect.Left + 32, rect.Top + 9), new(rect.Left + 58, rect.Top + 12),
                new(rect.Left + 73, rect.Top + 47), new(rect.Left + 61, rect.Top + 65)];
            using var shadow = new SolidBrush(Color.FromArgb(154, 4, 8, 20));
            g.FillEllipse(shadow, rect.Left + 5, rect.Top + 45, 73, 29);
            g.FillPolygon(stone, ridge);
            g.FillPolygon(shadow, new Point[] { ridge[2], ridge[3], ridge[4], ridge[5], new(rect.Left + 43, rect.Top + 37) });
            using var edge = new Pen(Color.FromArgb(120, reflection), 1.25f);
            g.DrawLines(edge, new Point[] { ridge[0], ridge[1], ridge[2], ridge[3] });
            return;
        }

        int variety = (x * 53 + y * 113) % 17;
        if (tile != '.' || variety > 3) return;
        using var fragment = new SolidBrush(Color.FromArgb(82, world == 4 ? Color.Azure : world == 3 ? Color.Salmon : Color.DarkSeaGreen));
        using var shade = new SolidBrush(Color.FromArgb(68, Color.Black));
        for (int i = 0; i < 4; i++)
        {
            int left = rect.Left + 8 + (variety * 17 + i * 11) % 53;
            int top = rect.Top + 14 + (variety * 11 + i * 19) % 45;
            g.FillEllipse(shade, left + 1, top + 3, 10 + i, 6);
            g.FillEllipse(fragment, left, top, 9 + i, 5);
        }
    }

    private void DrawShore(Graphics g, Rectangle rect, Shoreline edges)
    {
        using var depth = new Pen(Color.FromArgb(120, 5, 12, 29), 8);
        using var foam = new Pen(Color.FromArgb(116, reflection), 1.8f);
        int l = rect.Left, t = rect.Top, r = rect.Right, b = rect.Bottom;
        void Edge(Point start, Point first, Point second, Point end)
        {
            g.DrawBezier(depth, start, first, second, end);
            g.DrawBezier(foam, start, first, second, end);
        }
        if (edges.HasFlag(Shoreline.North)) Edge(new(l, t + 1), new(l + 23, t + 8), new(r - 17, t + 1), new(r, t + 2));
        if (edges.HasFlag(Shoreline.East)) Edge(new(r - 2, t), new(r - 10, t + 22), new(r - 2, b - 19), new(r - 2, b));
        if (edges.HasFlag(Shoreline.South)) Edge(new(l, b - 2), new(l + 22, b - 8), new(r - 13, b - 1), new(r, b - 2));
        if (edges.HasFlag(Shoreline.West)) Edge(new(l + 2, t), new(l + 10, t + 20), new(l + 1, b - 23), new(l + 2, b));
    }

    public void Dispose()
    {
        ground.Dispose();
        stone.Dispose();
        water.Dispose();
        groundImage.Dispose();
        stoneImage.Dispose();
        waterImage.Dispose();
    }
}
