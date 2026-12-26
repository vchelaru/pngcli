namespace PngCli;

/// <summary>What can be counted about how a sprite is drawn.</summary>
class Style
{
    /// <summary>The visible part, with a transparent pixel around it.</summary>
    readonly Image image;
    readonly (uint Color, int Count)[] counts;

    /// <summary>The visible part, in the image it was given.</summary>
    public Box Box { get; }
    public int Pixels { get; }
    public (uint Color, int Percent)[] Colors { get; }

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
        counts = Grid.Count(image, image.Whole).Colors;
        Pixels = counts.Sum(c => c.Count);
        Colors = [.. counts.Select(c => (c.Color, Percent(c.Count, Pixels)))];

        var visiblePixels = (from y in Enumerable.Range(1, visible.Height) from x in Enumerable.Range(1, visible.Width) where IsVisible(x, y) select (X: x, Y: y)).ToArray();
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

    /// <summary>How many pixels have up to this brightness.</summary>
    public int Dark(int brightness) => counts.Where(c => Grid.Brightness(c.Color) <= brightness).Sum(c => c.Count);

    uint At(int x, int y) => Grid.Color(image.At(x, y));

    bool IsVisible(int x, int y) => image.At(x, y)[3] != 0;

    static (int X, int Y)[] Around((int X, int Y) p) => [(p.X - 1, p.Y), (p.X + 1, p.Y), (p.X, p.Y - 1), (p.X, p.Y + 1), (p.X - 1, p.Y - 1), (p.X + 1, p.Y - 1), (p.X - 1, p.Y + 1), (p.X + 1, p.Y + 1)];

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
