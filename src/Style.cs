namespace PngCli;

/// <summary>What can be counted about how a sprite is drawn.</summary>
class Style
{
    /// <summary>The visible part, with a transparent pixel around it.</summary>
    readonly Image image;
    readonly HashSet<(int X, int Y)> outside;
    readonly Dictionary<uint, int> outline = [];
    readonly int edgePixels;
    /// <summary>The fringe, the edge and the outline.</summary>
    readonly HashSet<(int X, int Y)> rim;

    /// <summary>The visible part, in the image it was given.</summary>
    public Box Box { get; }
    public int Pixels { get; }
    public (uint Color, int Percent)[] Colors { get; }

    /// <summary>The colors of the outline and the percentage of the outer edge that each has.</summary>
    public (uint Color, int Percent)[] Outline { get; }

    /// <summary>The percentage of the outer edge where the drawing ends without an outline.</summary>
    public int NoOutline { get; }

    /// <summary>The pixels of the outer edge that have each outline color.</summary>
    public IReadOnlyDictionary<uint, int> OutlinePixels => outline;

    /// <summary>The longest part of the shape that is straight, seen from the left, top, right and bottom.</summary>
    public int[] Straight { get; }

    /// <summary>Pixels that touch none of their own color, not even at a corner.</summary>
    public int Single { get; }

    /// <summary>How often the color changes from one visible pixel to the next in a row, on average.</summary>
    public double Changes { get; }

    /// <param name="visible">The box around everything visible in the image.</param>
    public Style(Image source, Box visible)
    {
        Box = visible;
        image = new(visible.Width + 2, visible.Height + 2);
        source.Part(visible).CopyTo(image, 1, 1);
        // Holes in the drawing are not outside. The corner of the image is, so its region is the first.
        outside = [.. Region.Find(image, image.Whole, c => (c & 0xFF) == 0, diagonal: false)[0].Points];
        var counts = Grid.Count(image, image.Whole).Colors;
        Pixels = counts.Sum(c => c.Count);
        Colors = [.. counts.Select(c => (c.Color, Percent(c.Count, Pixels)))];

        var visiblePixels = (from y in Enumerable.Range(1, visible.Height) from x in Enumerable.Range(1, visible.Width) where IsVisible(x, y) select (X: x, Y: y)).ToArray();
        // An outline is no thicker than this, and neither is the half-transparent fringe around it.
        var thickest = Math.Max(1, Math.Min(visible.Width, visible.Height) / 4);
        var fringe = Fringe(thickest);
        var beyond = fringe.Concat(outside).ToHashSet();
        var edge = visiblePixels.Where(p => !fringe.Contains(p) && Beside(p).Any(beyond.Contains)).ToHashSet();
        edgePixels = edge.Count;
        // Further in than any outline.
        var distances = Distances(beyond);
        var deep = visiblePixels.Where(p => distances[p.Y * image.Width + p.X] > thickest).ToHashSet();
        var lines = new Dictionary<uint, int>();
        var colors = edge.GroupBy(p => At(p.X, p.Y)).Select(c => (c.Key, Pixels: c.ToArray(), Ways: c.SelectMany(p => Inward(p, beyond, deep, thickest)).ToArray())).OrderByDescending(c => c.Pixels.Length).ToArray();
        // An outline has one thickness. A second color that would need a thicker one is a body with a highlight in it.
        var most = colors.Select(c => Thickness(c.Ways, thickest)).FirstOrDefault(t => t != null) ?? 0;
        foreach (var color in colors)
        {
            if (Thickness(color.Ways, most) is { } thickness)
            {
                lines[color.Key] = thickness;
                outline[color.Key] = outline.GetValueOrDefault(color.Key) + color.Pixels.Length;
                continue;
            }
            // A fringe that is darker than what it is around is an outline itself.
            foreach (var own in color.Pixels.Select(p => Beside(p).Where(fringe.Contains).Select(n => At(n.X, n.Y)).FirstOrDefault()).Where(f => f != 0 && Grid.Brightness(f) < Grid.Brightness(color.Key)))
                outline[own] = outline.GetValueOrDefault(own) + 1;
        }
        // What is on the edge or part of the outline, the corners of both included.
        rim = [];
        var near = beyond;
        for (var distance = 1; distance <= Math.Max(1, lines.Values.DefaultIfEmpty().Max()); distance++)
        {
            near = near.SelectMany(Around).Where(p => image.Whole.Holds(p.X, p.Y) && !beyond.Contains(p) && !rim.Contains(p) && (distance == 1 || lines.GetValueOrDefault(At(p.X, p.Y)) >= distance)).ToHashSet();
            rim.UnionWith(near);
        }
        rim.UnionWith(fringe);
        Outline = [.. outline.OrderByDescending(c => c.Value).ThenBy(c => c.Key).Select(c => (c.Key, Percent(c.Value, edgePixels)))];
        NoOutline = Percent(edgePixels - outline.Values.Sum(), edgePixels);

        var (columns, rows) = (Enumerable.Range(1, visible.Width).ToArray(), Enumerable.Range(1, visible.Height).ToArray());
        Straight =
        [
            Longest(rows.Select(y => columns.FirstOrDefault(x => IsVisible(x, y)))),
            Longest(columns.Select(x => rows.FirstOrDefault(y => IsVisible(x, y)))),
            Longest(rows.Select(y => columns.LastOrDefault(x => IsVisible(x, y)))),
            Longest(columns.Select(x => rows.LastOrDefault(y => IsVisible(x, y)))),
        ];
        Single = visiblePixels.Count(p => !Around(p).Any(n => At(n.X, n.Y) == At(p.X, p.Y)));
        Changes = Math.Round((double)visiblePixels.Count(p => IsVisible(p.X + 1, p.Y) && At(p.X + 1, p.Y) != At(p.X, p.Y)) / visible.Height, 1, MidpointRounding.AwayFromZero);
    }

    /// <summary>The pixels up to this brightness that are not on the edge or part of the outline.</summary>
    public int DarkInside(int brightness) => (from y in Enumerable.Range(1, Box.Height) from x in Enumerable.Range(1, Box.Width) select (x, y))
        .Count(p => IsVisible(p.x, p.y) && Grid.Brightness(At(p.x, p.y)) <= brightness && !rim.Contains(p));

    /// <summary>How many pixels each one is away from the nearest of these, corners counted like sides.</summary>
    int[] Distances(HashSet<(int X, int Y)> from)
    {
        var distances = new int[image.Width * image.Height];
        Array.Fill(distances, -1);
        var next = new Queue<(int X, int Y)>(from);
        foreach (var (x, y) in from) distances[y * image.Width + x] = 0;
        while (next.TryDequeue(out var p))
            foreach (var (x, y) in Around(p))
                if (image.Whole.Holds(x, y) && distances[y * image.Width + x] < 0)
                {
                    distances[y * image.Width + x] = distances[p.Y * image.Width + p.X] + 1;
                    next.Enqueue((x, y));
                }
        return distances;
    }

    /// <summary>The half-transparent pixels around an opaque drawing. A drawing that is half-transparent itself, such as a ghost, has none.</summary>
    HashSet<(int X, int Y)> Fringe(int thickest)
    {
        var fringe = new HashSet<(int X, int Y)>();
        var last = outside;
        for (var layer = 1; last.Count > 0; layer++)
        {
            last = last.SelectMany(Beside).Where(p => image.Whole.Holds(p.X, p.Y) && image.At(p.X, p.Y)[3] is > 0 and < 255 && !fringe.Contains(p)).ToHashSet();
            if (last.Count > 0 && layer > thickest) return [];
            fringe.UnionWith(last);
        }
        return fringe.Count < Pixels ? fringe : [];
    }

    /// <summary>From a pixel of the edge straight in, away from each side that is outside: how many pixels have its color, and whether that is no more than an outline can have and the next color is brighter. A way that only leads along an outline or through a thin part, and out again, says nothing.</summary>
    (int Length, bool IsBrighter)[] Inward((int X, int Y) p, HashSet<(int X, int Y)> beyond, HashSet<(int X, int Y)> deep, int thickest)
    {
        var color = At(p.X, p.Y);
        var found = new List<(int, bool)>();
        foreach (var side in Beside(p).Where(beyond.Contains))
        {
            var length = 1;
            var (stepX, stepY) = (p.X - side.X, p.Y - side.Y);
            while (At(p.X + length * stepX, p.Y + length * stepY) == color) length++;
            var next = (p.X + length * stepX, p.Y + length * stepY);
            if (IsVisible(next.Item1, next.Item2) && !beyond.Contains(next)) found.Add((length, length <= thickest && Grid.Brightness(At(next.Item1, next.Item2)) > Grid.Brightness(color)));
            else if (Enumerable.Range(1, length - 1).Any(i => deep.Contains((p.X + i * stepX, p.Y + i * stepY)))) found.Add((length, false));
        }
        return [.. found];
    }

    /// <summary>
    /// How thick an edge color is when it is an outline, or null: half of the ways in or more have about the same length
    /// and end at something brighter. An outline can border on dark hair, and a body on a highlight, but neither for most of the way.
    /// </summary>
    static int? Thickness((int Length, bool IsBrighter)[] ways, int thickest)
    {
        if (thickest == 0) return null;
        var best = Enumerable.Range(1, thickest).Reverse().Select(t => (Thickness: t, Count: ways.Count(w => w.IsBrighter && w.Length >= t && w.Length <= t * 3 / 2))).MaxBy(t => t.Count);
        return best.Count > 0 && best.Count * 2 >= ways.Length ? best.Thickness : null;
    }

    uint At(int x, int y) => Grid.Color(image.At(x, y));

    bool IsVisible(int x, int y) => image.At(x, y)[3] != 0;

    static (int X, int Y)[] Beside((int X, int Y) p) => [(p.X - 1, p.Y), (p.X + 1, p.Y), (p.X, p.Y - 1), (p.X, p.Y + 1)];

    static (int X, int Y)[] Around((int X, int Y) p) => [.. Beside(p), (p.X - 1, p.Y - 1), (p.X + 1, p.Y - 1), (p.X - 1, p.Y + 1), (p.X + 1, p.Y + 1)];

    /// <summary>The most equal numbers in a row. 0 is a row of pixels with nothing in it.</summary>
    static int Longest(IEnumerable<int> places)
    {
        var (longest, length, last) = (0, 0, 0);
        foreach (var place in places)
        {
            length = place == 0 ? 0 : place == last ? length + 1 : 1;
            (longest, last) = (Math.Max(longest, length), place);
        }
        return longest;
    }

    /// <summary>What is there at all is at least 1.</summary>
    static int Percent(int count, int all) => count == 0 ? 0 : Math.Max(1, (int)Math.Round(100.0 * count / all));
}
