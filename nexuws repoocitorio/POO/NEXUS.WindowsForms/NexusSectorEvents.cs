using System.Drawing;

namespace NEXUS.WindowsForms;

internal readonly record struct SectorEvent(Point Position, char Symbol)
{
    public string Key(int sector, long cycle) => $"{sector}:{cycle}:{Position.Y}:{Position.X}";
}

internal static class NexusSectorEvents
{
    public const char Vein = '✧', Cache = '✚', Rift = '◉';
    private const int Hours = 8;
    private static readonly long Period = (long)TimeSpan.FromHours(Hours).TotalSeconds;
    public static long Cycle(DateTimeOffset now, int sector) => (now.ToUnixTimeSeconds() + sector * 3600) / Period;
    public static DateTimeOffset Next(DateTimeOffset now, int sector) =>
        DateTimeOffset.FromUnixTimeSeconds((Cycle(now, sector) + 1) * Period - sector * 3600);

    public static bool IsEvent(char tile) => tile is Vein or Cache or Rift;

    public static SectorEvent[] Generate(string[] baseMap, int sector, long cycle)
    {
        Point spawn = new(2, 2);
        var queue = new Queue<Point>();
        var reached = new HashSet<Point> { spawn };
        var candidates = new List<Point>();
        Point[] steps = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];
        queue.Enqueue(spawn);
        while (queue.TryDequeue(out Point cell))
        {
            if (baseMap[cell.Y][cell.X] == '.' && Math.Abs(cell.X - 2) + Math.Abs(cell.Y - 2) >= 7)
                candidates.Add(cell);
            foreach (Point step in steps)
            {
                var next = new Point(cell.X + step.X, cell.Y + step.Y);
                if (next.Y < 0 || next.Y >= baseMap.Length || next.X < 0 || next.X >= baseMap[next.Y].Length ||
                    baseMap[next.Y][next.X] is '#' or '~' || !reached.Add(next)) continue;
                queue.Enqueue(next);
            }
        }

        var random = new Random(unchecked((int)(cycle * 491 + sector * 1879)));
        char[] activities = [Cache, Vein, Rift, Vein];
        var result = new List<SectorEvent>();
        foreach (char activity in activities)
        {
            if (candidates.Count == 0) break;
            var cell = candidates[random.Next(candidates.Count)];
            result.Add(new SectorEvent(cell, activity));
            candidates.RemoveAll(candidate => Math.Abs(candidate.X - cell.X) + Math.Abs(candidate.Y - cell.Y) < 5);
        }
        return result.ToArray();
    }
}
