using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace NEXUS.WindowsForms;

internal sealed class NexusParticles
{
    private sealed record Spark(PointF Position, PointF Velocity, Color Color, float Size, double Duration, double Left);
    private readonly List<Spark> sparks = [];
    private readonly Random random = new();

    public void Burst(PointF point, Color color, int count, float speed, float size, double life = .40)
    {
        if (sparks.Count + count > 310) sparks.RemoveRange(0, Math.Min(sparks.Count, sparks.Count + count - 310));
        for (int i = 0; i < count; i++)
        {
            double direction = random.NextDouble() * Math.Tau;
            float pace = speed * (.28f + random.NextSingle() * .72f);
            double duration = life * (.55 + random.NextDouble() * .45);
            sparks.Add(new Spark(point, new PointF((float)Math.Cos(direction) * pace, (float)Math.Sin(direction) * pace),
                color, size * (.5f + random.NextSingle() * .65f), duration, duration));
        }
    }

    public void Advance(double delta)
    {
        for (int i = sparks.Count - 1; i >= 0; i--)
        {
            Spark spark = sparks[i];
            double left = spark.Left - delta;
            if (left <= 0) { sparks.RemoveAt(i); continue; }
            var next = new PointF(spark.Position.X + spark.Velocity.X * (float)delta, spark.Position.Y + spark.Velocity.Y * (float)delta);
            sparks[i] = spark with { Position = next, Left = left };
        }
    }

    public void Draw(Graphics g, float offsetX = 0, float offsetY = 0)
    {
        foreach (Spark spark in sparks)
        {
            float x = spark.Position.X + offsetX, y = spark.Position.Y + offsetY;
            float length = spark.Size;
            int alpha = (int)(Math.Min(1, spark.Left / spark.Duration) * 220);
            using var pen = new Pen(Color.FromArgb(alpha, spark.Color), length) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, x, y, x - spark.Velocity.X * .033f, y - spark.Velocity.Y * .033f);
        }
    }
}

internal static class NexusArt
{
    private static readonly Lazy<Bitmap> Creatures = new(() => Load("Nexus.Creatures"));
    private static readonly Lazy<Bitmap> Portal = new(() => Load("Nexus.Menu"));
    private static readonly Lazy<Bitmap> Props = new(() => Load("Nexus.Props"));

    private static Bitmap Load(string name)
    {
        using var stream = typeof(NexusArt).Assembly.GetManifestResourceStream(name)!;
        using var image = new Bitmap(stream);
        return new Bitmap(image);
    }

    private static void DrawCell(Graphics g, Bitmap art, int index, int rows, RectangleF rect, float opacity)
    {
        int width = art.Width / 3, height = art.Height / rows;
        var src = new Rectangle(index % 3 * width, index / 3 * height, width, height);
        var destination = Rectangle.Round(rect);
        if (opacity >= .999f) g.DrawImage(art, destination, src, GraphicsUnit.Pixel);
        else
        {
            using var attributes = new ImageAttributes();
            attributes.SetColorMatrix(new ColorMatrix { Matrix33 = opacity });
            g.DrawImage(art, destination, src.X, src.Y, src.Width, src.Height, GraphicsUnit.Pixel, attributes);
        }
    }

    public static void DrawArenaBackdrop(Graphics g, Rectangle bounds)
    {
        Bitmap art = Portal.Value;
        float scale = Math.Max((float)bounds.Width / art.Width, (float)bounds.Height / art.Height);
        float width = art.Width * scale, height = art.Height * scale;
        g.DrawImage(art, (bounds.Width - width) / 2, (bounds.Height - height) / 2, width, height);
    }

    public static void DrawCreature(Graphics g, Enemy enemy, RectangleF rect, float opacity)
        => DrawCell(g, Creatures.Value, (int)enemy, 3, rect, opacity);

    public static void DrawProp(Graphics g, int prop, RectangleF rect)
        => DrawCell(g, Props.Value, prop, 2, rect, 1);
}
