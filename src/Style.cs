namespace PngCli;

/// <summary>What can be counted about how a sprite is drawn.</summary>
class Style
{
    /// <summary>An edge color is an outline when this part of its pixels has something brighter behind it. The rest can border on dark hair or shoes.</summary>
    const int OutlinePart = 3;

    /// <summary>The visible part, with a transparent pixel around it.</summary>
    readonly Image image;
    readonly HashSet<(int X, int Y)> outside;
    readonly Dictionary<uint, int> outline = [];
    readonly int edgePixels;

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
        var edge = visiblePixels.Where(p => Beside(p).Any(outside.Contains)).ToHashSet();
        edgePixels = edge.Count;
        foreach (var color in edge.GroupBy(p => At(p.X, p.Y)))
        {
            // At a corner there can be only edge around a pixel, which says nothing.
            var behind = color.Select(p => Beside(p).Where(n => IsVisible(n.X, n.Y) && !edge.Contains(n)).ToArray()).Where(b => b.Length > 0).ToArray();
            var lines = behind.Count(b => b.Any(n => Grid.Brightness(At(n.X, n.Y)) > Grid.Brightness(color.Key)));
            if (lines > 0 && lines * OutlinePart >= behind.Length) outline[color.Key] = color.Count();
        }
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

    /// <summary>The pixels up to this brightness that don't touch what is outside, not even at a corner, where an outline can be two pixels wide.</summary>
    public int DarkInside(int brightness) => (from y in Enumerable.Range(1, Box.Height) from x in Enumerable.Range(1, Box.Width) select (x, y))
        .Count(p => IsVisible(p.x, p.y) && Grid.Brightness(At(p.x, p.y)) <= brightness && !Around(p).Any(outside.Contains));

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
