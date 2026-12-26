namespace PngCli.Commands;

static class PaletteCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("palette", argv, 1, "only empty");
        var empty = args.Get("empty") is { } given ? Empty.Parse(given) : [];
        var picture = Read(args.Positional[0]);
        var colors = Grid.Count(picture.Image, picture.Box).Colors;
        if (args.Get("only") is not { } text) return string.Join('\n', colors.Select(c => $"{Grid.Hex(c.Color)} {c.Count} brightness {Grid.Brightness(c.Color)}").Prepend($"{colors.Length} colors"));

        var allowed = Picture.FileEnd(text) >= 0 ? Read(text) is var strip ? Grid.Count(strip.Image, strip.Box).Colors.Select(c => c.Color).ToHashSet() : [] : [.. Empty.Parse(text)];
        var others = colors.Where(c => !allowed.Contains(c.Color)).ToArray();
        if (others.Length == 0) return $"all {colors.Length} colors are in the palette of {allowed.Count}";
        return string.Join('\n', others.Select(c => $"{Grid.Hex(c.Color)} {c.Count} at {Where(c.Color)}").Prepend($"{others.Length} of {colors.Length} colors are not in the palette of {allowed.Count}:"));

        Picture Read(string image) => Picture.Read(image) is var read ? read with { Image = Empty.Clear(read.Image, empty) } : read;

        string Where(uint color)
        {
            const int most = 10;
            var at = new List<string>();
            for (var y = picture.Box.Top; y < picture.Box.Bottom; y++)
                for (var x = picture.Box.Left; x < picture.Box.Right; x++)
                    if (Grid.Color(picture.Image.At(x, y)) == color) at.Add($"{x},{y}");
            return string.Join(' ', at.Take(most)) + (at.Count > most ? " ..." : "");
        }
    }
}
