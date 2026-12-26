namespace PngCli.Commands;

static class RecolorsCommand
{
    record Drawing(string Name, Image Image, uint[] Colors);

    public static string Run(string[] argv)
    {
        var args = new Arguments("recolors", argv, 1, more: true);
        var drawings = args.Positional.SelectMany(Read).ToArray();
        if (drawings.Length < 2) throw new CliError($"one picture has nothing to be compared with; give a {SpriteSheet.Extension} or several images");
        var groups = drawings.GroupBy(d => Shape(d.Image)).Where(g => g.Key != "" && g.Count() > 1).ToArray();
        if (groups.Length == 0) return $"no two of the {drawings.Length} pictures are the same drawing";
        return string.Join("\n\n", groups.Select(g => string.Join('\n', g.Select(d => $"{d.Name}{Change(g.First(), d)}"))));

        static string Change(Drawing first, Drawing other) => other == first ? $" {string.Join(' ', first.Colors.Select(Grid.Hex))}"
            : first.Colors.SequenceEqual(other.Colors) ? " the same"
            : " " + string.Join(' ', first.Colors.Zip(other.Colors).Where(c => c.First != c.Second).Select(c => $"{Grid.Hex(c.First)}>{Grid.Hex(c.Second)}"));
    }

    static IEnumerable<Drawing> Read(string text)
    {
        if (SpriteSheet.IsSheet(text)) return SpriteSheet.Load(text).Images.Select(i => new Drawing(i.File, i.Image, ColorsInOrder(i.Image)));
        var picture = Picture.Read(text);
        var image = picture.Image.Part(picture.Box);
        return [new(text, image, ColorsInOrder(image))];
    }

    /// <summary>The visible colors in the order they come up, row by row.</summary>
    static uint[] ColorsInOrder(Image image)
    {
        var colors = new Dictionary<uint, int>();
        for (var y = 0; y < image.Height; y++)
            for (var x = 0; x < image.Width; x++)
                if (Grid.Color(image.At(x, y)) is var color && (color & 0xFF) != 0) colors.TryAdd(color, colors.Count);
        return [.. colors.Keys];
    }

    /// <summary>What the visible part has in common with every recoloring of it: its size, and for each pixel which color it is, counted in the order they come up. Empty when nothing is visible.</summary>
    static string Shape(Image image)
    {
        if (image.Visible(image.Whole) is not { } box) return "";
        var numbers = new Dictionary<uint, char>();
        var shape = new char[box.Width * box.Height];
        for (var y = 0; y < box.Height; y++)
            for (var x = 0; x < box.Width; x++)
            {
                var color = Grid.Color(image.At(box.Left + x, box.Top + y));
                if ((color & 0xFF) == 0) continue;
                if (!numbers.TryGetValue(color, out var number)) numbers[color] = number = (char)(numbers.Count + 1);
                shape[y * box.Width + x] = number;
            }
        return $"{box.Width},{box.Height} {new string(shape)}";
    }
}
