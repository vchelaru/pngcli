namespace PngCli.Commands;

static class RecolorsCommand
{
    /// <summary>A picture in each of the ways it can be flipped, the way it is first.</summary>
    record Drawing(string Name, View[] Views);

    /// <param name="Shape">What it has in common with every recoloring of it.</param>
    /// <param name="Colors">In the order they come up, row by row.</param>
    record View(string Shape, uint[] Colors);

    static readonly string[] Flips = ["", " flipped left-right", " flipped top-bottom", " flipped left-right and top-bottom"];

    public static string Run(string[] argv)
    {
        var args = new Arguments("recolors", argv, 1, more: true);
        var drawings = args.Positional.SelectMany(Read).ToArray();
        if (drawings.Length < 2) throw new CliError($"one picture has nothing to be compared with; give a {SpriteSheet.Extension} or several images");
        var groups = drawings.Where(d => d.Views[0].Shape != "").GroupBy(d => d.Views.Select(v => v.Shape).Min(StringComparer.Ordinal)!).Where(g => g.Count() > 1).ToArray();
        if (groups.Length == 0) return $"no two of the {drawings.Length} pictures are the same drawing";
        return string.Join("\n\n", groups.Select(g => string.Join('\n', g.Select(d => $"{d.Name}{Change(g.First(), d)}"))));

        static string Change(Drawing first, Drawing other)
        {
            var colors = first.Views[0].Colors;
            if (other == first) return $" {string.Join(' ', colors.Select(Grid.Hex))}";
            // The same drawing can match in more than one way. With the fewest new colors, and then the fewest flips, is the simplest.
            var best = Enumerable.Range(0, Flips.Length).Where(i => other.Views[i].Shape == first.Views[0].Shape)
                .Select(i => (Flip: Flips[i], Changed: colors.Zip(other.Views[i].Colors).Where(c => c.First != c.Second).ToArray())).MinBy(m => m.Changed.Length);
            return $"{best.Flip}{(best.Changed.Length > 0 ? " " + string.Join(' ', best.Changed.Select(c => $"{Grid.Hex(c.First)}>{Grid.Hex(c.Second)}")) : best.Flip == "" ? " the same" : "")}";
        }
    }

    static IEnumerable<Drawing> Read(string text)
    {
        if (SpriteSheet.IsSheet(text)) return SpriteSheet.Load(text).Images.Select(i => new Drawing(i.File, Views(i.Image)));
        var picture = Picture.Read(text);
        var image = picture.Image.Part(picture.Box);
        return [new(text, Views(image))];
    }

    static View[] Views(Image image) => [Look(image, false, false), Look(image, true, false), Look(image, false, true), Look(image, true, true)];

    /// <summary>The size of the visible part, and for each pixel which color it is, counted in the order they come up. The shape is empty when nothing is visible.</summary>
    static View Look(Image image, bool leftRight, bool topBottom)
    {
        if (image.Visible(image.Whole) is not { } box) return new("", []);
        var numbers = new Dictionary<uint, char>();
        var shape = new char[box.Width * box.Height];
        for (var y = 0; y < box.Height; y++)
            for (var x = 0; x < box.Width; x++)
            {
                var color = Grid.Color(image.At(leftRight ? box.Right - 1 - x : box.Left + x, topBottom ? box.Bottom - 1 - y : box.Top + y));
                if ((color & 0xFF) == 0) continue;
                if (!numbers.TryGetValue(color, out var number)) numbers[color] = number = (char)(numbers.Count + 1);
                shape[y * box.Width + x] = number;
            }
        return new($"{box.Width},{box.Height} {new string(shape)}", [.. numbers.Keys]);
    }
}
