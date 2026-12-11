using System.Drawing;
using System.Drawing.Drawing2D;

namespace NEXUS.WindowsForms;

internal sealed class NexusTerrain : IDisposable
{
    private readonly Bitmap[] soil;
    private readonly Bitmap[] liquid;
    private readonly Bitmap[] stone;
    private readonly Color reflection;

    public NexusTerrain(NexusRegion region, int world)
    {
        reflection = world == 3 ? Color.DarkOrange : Color.LightCyan;
        soil = BuildVariants(region.Ground, region.Detail, world * 73, false);
        liquid = BuildVariants(region.Water, reflection, world * 89 + 9, true);
        stone = BuildVariants(Blend(region.Ground, Color.DarkSlateGray, .45),
            region.Detail, world * 103 + 8, false);
    }

    private static Bitmap[] BuildVariants(Color color, Color detail, int seed, bool fluid)
    {
        return Enumerable.Range(0, 6).Select(variant =>
        {
            var image = new Bitmap(76, 76);
            var random = new Random(seed + variant * 29);
            double phase = random.NextDouble() * 6.3;
            for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
            {
                double ridge = Math.Sin(y * (fluid ? .23 : .13) + Math.Sin(x * .09 + phase) * 2)
                    + Math.Sin(x * .18 + y * .12 + phase) * .56;
                double grain = (random.NextDouble() - .5) * (fluid ? .10 : .30);
                double shimmer = Math.Max(0, ridge * .13 + grain);
                Color tinted = Blend(color, detail, shimmer);
                image.SetPixel(x, y, Blend(tinted, Color.Black, Math.Max(0, -ridge * .18 - grain)));
            }
            return image;
        }).ToArray();
    }

    public void Draw(Graphics g, Rectangle rect, char tile, int x, int y, int time, bool shore)
    {
        int variant = (x * 47 + y * 31) % soil.Length;
        bool fluid = tile == '~';
        g.DrawImage((fluid ? liquid : soil)[variant], rect);
        if (shore)
        {
            using var foam = new Pen(Color.FromArgb(120, reflection), 3);
            g.DrawLine(foam, rect.Left, rect.Top + 1, rect.Right, rect.Top + 1);
        }
        if (fluid)
        {
            using var ripples = new Pen(Color.FromArgb(42, reflection), 1.4f);
            int offset = (int)(4 * Math.Sin(time * .13 + x));
            g.DrawBezier(ripples, rect.Left + 4, rect.Top + 28 + offset, rect.Left + 28,
                rect.Top + 34 + offset, rect.Left + 38, rect.Top + 17 + offset, rect.Right - 8, rect.Top + 26 + offset);
        }
        else if (tile == '#')
        {
            Point[] ridge = [new(rect.Left + 5, rect.Top + 57), new(rect.Left + 20, rect.Top + 18),
                new(rect.Left + 53, rect.Top + 8), new(rect.Left + 71, rect.Top + 47), new(rect.Left + 53, rect.Top + 64)];
            using var shadow = new SolidBrush(Color.FromArgb(135, Color.Black));
            g.FillEllipse(shadow, rect.Left + 4, rect.Top + 45, 71, 27);
            using var texture = new TextureBrush(stone[variant]);
            texture.TranslateTransform(rect.Left, rect.Top);
            g.FillPolygon(texture, ridge);
            using var edge = new Pen(Color.FromArgb(95, reflection), 2);
            g.DrawLines(edge, new Point[] { ridge[0], ridge[1], ridge[2] });
            g.FillPolygon(shadow, new Point[] { ridge[2], ridge[3], ridge[4], new(rect.Left + 37, rect.Top + 35) });
        }
        else if (variant % 3 == 0)
        {
            using var pebbles = new SolidBrush(Color.FromArgb(65, Color.Black));
            g.FillEllipse(pebbles, rect.Left + 10, rect.Top + 52, 14, 5);
            g.FillEllipse(pebbles, rect.Left + 46, rect.Top + 19, 10, 4);
        }
    }

    private static Color Blend(Color first, Color second, double amount) => Color.FromArgb(
        (int)(first.R + (second.R - first.R) * amount),
        (int)(first.G + (second.G - first.G) * amount),
        (int)(first.B + (second.B - first.B) * amount));

    public void Dispose()
    {
        foreach (var tile in soil.Concat(liquid).Concat(stone)) tile.Dispose();
    }
}
