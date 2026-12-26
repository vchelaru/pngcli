using System.Runtime.InteropServices;

namespace PngCli;

/// <summary>Pixels that touch each other, of the colors that were looked for.</summary>
/// <param name="Pixels">How many there are.</param>
/// <param name="Colors">How many of each color.</param>
record Region(Box Box, int Pixels, Dictionary<uint, int> Colors)
{
    readonly List<(int X, int Y)> points = [];

    public IEnumerable<(int X, int Y)> Points => points;

    /// <param name="diagonal">Whether pixels that only touch at a corner belong together.</param>
    public static List<Region> Find(Image image, Box area, Func<uint, bool> wanted, bool diagonal = true)
    {
        var seen = new bool[area.Width * area.Height];
        var regions = new List<Region>();
        var known = new Dictionary<uint, bool>();
        for (var y = area.Top; y < area.Bottom; y++)
            for (var x = area.Left; x < area.Right; x++)
            {
                if (!CanTake(x, y)) continue;
                var points = new List<(int X, int Y)>();
                Take(x, y);
                var (left, top, right, bottom) = (x, y, x + 1, y + 1);
                var colors = new Dictionary<uint, int>();
                for (var next = 0; next < points.Count; next++)
                {
                    var (px, py) = points[next];
                    CollectionsMarshal.GetValueRefOrAddDefault(colors, Grid.Color(image.At(px, py)), out _)++;
                    (left, top, right, bottom) = (Math.Min(left, px), Math.Min(top, py), Math.Max(right, px + 1), Math.Max(bottom, py + 1));
                    for (var dy = -1; dy <= 1; dy++)
                        for (var dx = -1; dx <= 1; dx++)
                            if ((diagonal || dx == 0 || dy == 0) && CanTake(px + dx, py + dy)) Take(px + dx, py + dy);
                }
                var region = new Region(new(left, top, right - left, bottom - top), points.Count, colors);
                region.points.AddRange(points);
                regions.Add(region);

                void Take(int takenX, int takenY)
                {
                    seen[(takenY - area.Top) * area.Width + takenX - area.Left] = true;
                    points.Add((takenX, takenY));
                }
            }
        return regions;

        bool CanTake(int x, int y)
        {
            if (!area.Holds(x, y) || seen[(y - area.Top) * area.Width + x - area.Left]) return false;
            var color = Grid.Color(image.At(x, y));
            ref var isWanted = ref CollectionsMarshal.GetValueRefOrAddDefault(known, color, out var exists);
            if (!exists) isWanted = wanted(color);
            return isWanted;
        }
    }
}
