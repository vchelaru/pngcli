namespace PngCli.Commands;

static class PaletteCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("palette", argv, 1, "only empty", more: true);
        var empty = args.Get("empty") is { } given ? Empty.Parse(given) : [];
        var pictures = args.Positional.SelectMany(Read).ToArray();
        var one = pictures.Length == 1;
        if (args.Get("only") is not { } text)
        {
            var colors = Colors(pictures);
            var list = colors.Select(c => $"{Grid.Hex(c.Color)} {c.Count} brightness {Grid.Brightness(c.Color)}{(one ? "" : $" in {c.Images}")}");
            return string.Join('\n', list.Prepend($"{colors.Length} colors{(one ? "" : $" in {pictures.Length} images")}"));
        }

        var isImage = Picture.FileEnd(text) >= 0 || SpriteSheet.IsSheet(text) || Directory.Exists(text);
        var allowed = isImage ? Colors([.. Read(text)]).Select(c => c.Color).ToHashSet() : [.. Empty.Parse(text)];
        var results = pictures.Select(p => (p.Name, Colors: Colors([p]), Picture: p.Picture)).Select(p => (p.Name, p.Colors, p.Picture, Others: p.Colors.Where(c => !allowed.Contains(c.Color)).ToArray())).ToArray();
        if (one && results[0].Others.Length == 0) return $"all {results[0].Colors.Length} colors are in the palette of {allowed.Count}";
        var lines = results.Where(r => r.Others.Length > 0).SelectMany(r => r.Others.Select(c => $"{Grid.Hex(c.Color)} {c.Count} at {Where(r.Picture, c.Color)}")
            .Prepend($"{(one ? "" : r.Name + ": ")}{r.Others.Length} of {r.Colors.Length} colors are not in the palette of {allowed.Count}:"));
        return string.Join('\n', one ? lines : lines.Append($"{results.Count(r => r.Others.Length == 0)} of {pictures.Length} images have only colors of the palette of {allowed.Count}"));

        IEnumerable<(string Name, Picture Picture)> Read(string text)
        {
            var found = SpriteSheet.IsSheet(text) ? SpriteSheet.Load(text).Images.Select(i => (i.File, new Picture(i.File, i.Image, i.Image.Whole, [])))
                : Directory.Exists(text) ? InFolder(text).Select(f => (f, Picture.Read(f, all: true)))
                : [(text, Picture.Read(text, all: true))];
            return found.Select(f => (f.Item1, f.Item2 with { Image = Empty.Clear(f.Item2.Image, empty) }));
        }
    }

    static IEnumerable<string> InFolder(string folder)
    {
        var files = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Where(f => Sprite.IsSprite(f) || f.EndsWith(".png", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal).ToArray();
        return files.Length > 0 ? files : throw new CliError($"no {Sprite.Extension} or .png files in {folder}");
    }

    /// <summary>The colors of all of them, the most common first, and how many of them have it.</summary>
    static (uint Color, int Count, int Images)[] Colors((string Name, Picture Picture)[] pictures) =>
        [.. pictures.SelectMany(p => Grid.Count(p.Picture.Image, p.Picture.Box).Colors).GroupBy(c => c.Color).Select(g => (g.Key, Count: g.Sum(c => c.Count), g.Count())).OrderByDescending(c => c.Count)];

    static string Where(Picture picture, uint color)
    {
        const int most = 10;
        var at = new List<string>();
        for (var y = picture.Box.Top; y < picture.Box.Bottom; y++)
            for (var x = picture.Box.Left; x < picture.Box.Right; x++)
                if (Grid.Color(picture.Image.At(x, y)) == color) at.Add($"{x - picture.Origin.X},{y - picture.Origin.Y}");
        return string.Join(' ', at.Take(most)) + (at.Count > most ? " ..." : "");
    }
}
