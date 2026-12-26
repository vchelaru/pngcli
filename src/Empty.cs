namespace PngCli;

/// <summary>The solid colors that stand for transparent on a sheet laid out for people.</summary>
/// <param name="Colors">In the order they were given or found.</param>
/// <param name="Around">The one the sheet itself has, around everything on it; null when that is transparent.</param>
/// <param name="Doubtful">Colors that may be the background of cells, but may be art.</param>
record Empty(uint[] Colors, uint? Around, uint[] Doubtful)
{
    public const string Word = "empty";

    /// <param name="text">RRGGBB colors, separated by commas or spaces, or "none".</param>
    public static uint[] Parse(string text)
    {
        if (text == "none") return [];
        var colors = text.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries).Select(c => Grid.ParseColor(c) ?? throw new CliError($"expected the background colors as RRGGBB, such as \"FF00FF,008000\", or \"none\": {text}")).Distinct().ToArray();
        return colors.Length > 0 ? colors : throw new CliError("no background color given; write \"none\" to treat none as empty");
    }

    /// <summary>Of the given colors and transparent, the one that is most on the edge of the image is around everything.</summary>
    public static Empty Of(Image image, uint[] colors)
    {
        var edge = new Region(image.Whole, 0, []).EdgeColors(image);
        var most = colors.Append(0u).MaxBy(c => edge.GetValueOrDefault(c));
        return new(colors, colors.Length == 0 || (most == 0 && edge.ContainsKey(0)) ? null : most == 0 ? colors[0] : most, []);
    }

    /// <summary>The background of the sheet, when one color fills most of its edge, and those of the cells on it.</summary>
    public static Empty? Suggest(Image image)
    {
        var (color, share) = Edge(image);
        if (share < 0.5) return null;
        var all = Grid.Count(image, image.Whole);
        // With transparent pixels in it, or no other color, it is art.
        if (color != 0 && (all.Colors.Length == 1 || all.Colors.Sum(c => c.Count) < image.Width * image.Height)) return new([], null, []);
        var colors = color == 0 ? new List<uint>() : [color];
        uint[] doubtful = [];
        for (var nested = false; ; nested = true)
        {
            var found = CellColors(image, [0, .. colors], nested, color);
            var sure = found.Where(c => c.Sure).Select(c => c.Color).ToArray();
            if (!nested && sure.Length == 0) doubtful = [.. found.Select(c => c.Color)];
            if (sure.Length == 0) return new([.. colors], color == 0 ? null : color, doubtful);
            colors.AddRange(sure);
        }
    }

    /// <summary>The one color around everything in a box, when nothing in it is transparent.</summary>
    /// <param name="part">Only the box.</param>
    public static uint? Background(Image part) => Suggest(part)?.Around;

    /// <summary>A copy with these colors made transparent.</summary>
    public static Image Clear(Image image, uint[] colors)
    {
        if (colors.Length == 0) return image;
        var clear = new Image(image.Width, image.Height, [.. image.Pixels]);
        for (var y = 0; y < image.Height; y++)
            for (var x = 0; x < image.Width; x++)
                if (colors.Contains(Grid.Color(image.At(x, y)))) clear.At(x, y).Clear();
        return clear;
    }

    /// <summary>The areas of a box with these colors that the sprite in it closes off from the edge of the box: holes in it, or pixels that belong to it.</summary>
    public static List<Region> Enclosed(Image image, Box box, uint[] colors) => colors.Length == 0 ? [] :
        [.. Region.Find(image, box, color => (color & 0xFF) == 0 || colors.Contains(color), diagonal: false)
            .Where(r => r.Box.Left > box.Left && r.Box.Top > box.Top && r.Box.Right < box.Right && r.Box.Bottom < box.Bottom)
            .Where(r => r.Colors.Keys.Any(colors.Contains))];

    /// <summary>The most common color of the image's edge, 0 for transparent, and how much of the edge it is.</summary>
    static (uint Color, double Share) Edge(Image image)
    {
        var top = new Region(image.Whole, 0, []).EdgeColors(image).OrderByDescending(c => c.Value).ThenBy(c => c.Key).ToArray();
        return (top[0].Key, (double)top[0].Value / top.Sum(c => c.Value));
    }

    /// <summary>
    /// The colors around the art in at least 3 filled rectangles, those in most of them first. A block's outline or a tile's ground can be
    /// that too. An outline is thin, and both are also found where the background can't reach, inside art. Taking art for background
    /// loses it, so only what is hardly ever inside art is sure.
    /// </summary>
    /// <param name="nested">Whether the cells' own background is already empty. Every sprite's outline can then be reached.</param>
    static List<(uint Color, bool Sure)> CellColors(Image image, uint[] empty, bool nested, uint around)
    {
        var counts = new Dictionary<uint, int>();
        foreach (var region in Region.Find(image, image.Whole, color => (color & 0xFF) != 0 && !empty.Contains(color)))
        {
            var box = region.Box;
            if (region.Pixels != box.Width * box.Height || region.Colors.Count < 2 || box.Width < 4 || box.Height < 4) continue;
            var (color, count) = region.EdgeColors(image).MaxBy(c => c.Value);
            if (count * 3 >= 2 * (box.Width + box.Height) - 4) counts[color] = counts.GetValueOrDefault(color) + 1;
        }

        var candidates = counts.Where(c => c.Value >= 3).OrderByDescending(c => c.Value).ThenBy(c => c.Key).Select(c => c.Key).ToArray();
        if (candidates.Length == 0) return [];
        var areas = Region.Find(image, image.Whole, candidates.Contains, diagonal: false, oneColor: true).ToLookup(r => r.Colors.Keys.Single());
        var found = new List<(uint, bool)>();
        foreach (var color in candidates)
        {
            var (total, reached, solid, outside) = (0, 0, 0, 0);
            foreach (var region in areas[color])
            {
                total += region.Pixels;
                if (region.Touches(image, empty)) reached += region.Pixels;
                if (nested && region.Touches(image, [around])) outside += region.Pixels;
                solid += region.Solid(image, color);
            }
            // Pure magenta is what artists use for "nothing here", so it is that inside art too.
            var isKey = color >> 24 >= 240 && (color >> 16 & 0xFF) <= 16 && (color >> 8 & 0xFF) >= 240;
            var sure = isKey || (reached >= 0.95 * total && solid >= (nested ? 0.3 : 0.15) * total && outside <= 0.5 * total);
            if (sure || (reached >= 0.7 * total && solid >= 0.25 * total)) found.Add((color, sure));
        }
        return found;
    }
}
