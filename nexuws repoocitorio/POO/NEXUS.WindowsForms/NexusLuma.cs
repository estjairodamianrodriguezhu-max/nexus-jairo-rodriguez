using System.Drawing;
using System.Drawing.Drawing2D;

namespace NEXUS.WindowsForms;

internal static class NexusLuma
{
    private static readonly Point[] Steps = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];

    public static Point[] FindRoute(string[] map, Point origin, char target)
    {
        var queue = new Queue<Point>();
        var previous = new Dictionary<Point, Point> { [origin] = origin };
        queue.Enqueue(origin);
        while (queue.TryDequeue(out Point current))
        {
            char tile = map[current.Y][current.X];
            if (tile == target || target == '◆' && tile == NexusSectorEvents.Vein ||
                target == '⚠' && tile == NexusSectorEvents.Rift)
            {
                var path = new List<Point> { current };
                while (current != origin)
                {
                    current = previous[current];
                    path.Add(current);
                }
                path.Reverse();
                return path.ToArray();
            }

            foreach (Point step in Steps)
            {
                var next = new Point(current.X + step.X, current.Y + step.Y);
                if (next.Y < 0 || next.Y >= map.Length || next.X < 0 || next.X >= map[next.Y].Length ||
                    map[next.Y][next.X] is '#' or '~' || !previous.TryAdd(next, current)) continue;
                queue.Enqueue(next);
            }
        }

        return [];
    }

    public static void Draw(Graphics graphics, float x, float y, float scale, int frame)
    {
        GraphicsState state = graphics.Save();
        try
        {
            graphics.TranslateTransform(x, y + (float)Math.Sin(frame * .13) * 3 * scale);
            graphics.ScaleTransform(scale, scale);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var hull = new Rectangle(-23, -17, 46, 34);
            using var metal = new LinearGradientBrush(hull, Color.FromArgb(231, 247, 255), Color.FromArgb(48, 77, 118), 90);
            using var aura = new SolidBrush(Color.FromArgb(50, 96, 252, 222));
            using var rim = new Pen(Color.FromArgb(105, 255, 226), 1.4f);
            graphics.FillEllipse(aura, -31, -22, 62, 47);
            graphics.FillEllipse(metal, -30, -10, 15, 21);
            graphics.FillEllipse(metal, 15, -10, 15, 21);
            graphics.FillEllipse(metal, hull);
            graphics.DrawEllipse(rim, hull);
            graphics.FillEllipse(Brushes.MidnightBlue, -17, -9, 34, 20);
            graphics.FillEllipse(Brushes.Aquamarine, -11, -3, 7, 7);
            graphics.FillEllipse(Brushes.Aquamarine, 4, -3, 7, 7);
            graphics.DrawLine(rim, 1, -17, 3, -23);
            graphics.FillEllipse(Brushes.Aquamarine, 1, -26, 5, 5);
        }
        finally { graphics.Restore(state); }
    }
}
