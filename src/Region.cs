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
    /// <param name="oneColor">Whether each region has a single color.</param>
    public static List<Region> Find(Image image, Box area, Func<uint, bool> wanted, bool diagonal = true, bool oneColor = false)
    {
        var seen = new bool[area.Width * area.Height];
        var regions = new List<Region>();
        var known = new Dictionary<uint, bool>();
        for (var y = area.Top; y < area.Bottom; y++)
            for (var x = area.Left; x < area.Right; x++)
            {
                if (!CanTake(x, y)) continue;
                var start = Grid.Color(image.At(x, y));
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
                            if ((diagonal || dx == 0 || dy == 0) && CanTake(px + dx, py + dy) && (!oneColor || Grid.Color(image.At(px + dx, py + dy)) == start)) Take(px + dx, py + dy);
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

    /// <summary>How often each color is on the edge of the box, 0 for every transparent one.</summary>
    public Dictionary<uint, int> EdgeColors(Image image)
    {
        var colors = new Dictionary<uint, int>();
        for (var x = Box.Left; x < Box.Right; x++) { Add(x, Box.Top); if (Box.Height > 1) Add(x, Box.Bottom - 1); }
        for (var y = Box.Top + 1; y < Box.Bottom - 1; y++) { Add(Box.Left, y); if (Box.Width > 1) Add(Box.Right - 1, y); }
        return colors;

        void Add(int x, int y)
        {
            var color = Grid.Color(image.At(x, y));
            CollectionsMarshal.GetValueRefOrAddDefault(colors, (color & 0xFF) == 0 ? 0 : color, out _)++;
        }
    }

    /// <summary>Its pixels in an image of the size of its box, without anything else that is there.</summary>
    public Image Alone(Image image)
    {
        var alone = new Image(Box.Width, Box.Height);
        foreach (var (x, y) in points) image.At(x, y).CopyTo(alone.At(x - Box.Left, y - Box.Top));
        return alone;
    }

    /// <summary>Whether it is next to one of these colors or the edge of the image.</summary>
    public bool Touches(Image image, uint[] colors) => points.Any(p => new[] { (p.X - 1, p.Y), (p.X + 1, p.Y), (p.X, p.Y - 1), (p.X, p.Y + 1) }
        .Any(n => !image.Whole.Holds(n.Item1, n.Item2) || colors.Contains(Grid.Color(image.At(n.Item1, n.Item2)))));

    /// <summary>How many of its pixels are in the middle of 3x3 pixels of the color.</summary>
    public int Solid(Image image, uint color) => points.Count(p =>
    {
        for (var y = p.Y - 1; y <= p.Y + 1; y++)
            for (var x = p.X - 1; x <= p.X + 1; x++)
                if (!image.Whole.Holds(x, y) || Grid.Color(image.At(x, y)) != color) return false;
        return true;
    });
}
