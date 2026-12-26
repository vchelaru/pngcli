using System.Globalization;

namespace PngCli.Commands;

static class MeasureCommand
{
    /// <summary>Colors no more than this much brighter than the outline look the same. More would count dark clothes too.</summary>
    const int Similar = 2;
    /// <summary>How many colors a list has, next to those that are marked.</summary>
    const int MaxColors = 12;
    const string Mark = "*";

    static readonly string[] Numbers = ["width", "height", "pixels", "colors", "no-outline", "dark-inside", "straight-left", "straight-top", "straight-right", "straight-bottom", "single", "changes"];
    const int Percentage = 4;

    record Measured(string Name, string At, double[] Values, (uint Color, int Percent)[] Outline, (uint Color, int Percent)[] Colors);

    public static string Run(string[] argv)
    {
        var args = new Arguments("measure", argv, 1, "empty dark", repeatable: "against", more: true);
        var files = new ReadFiles();
        var empty = args.Get("empty") is { } given ? Empty.Parse(given) : [];
        var (sprites, references) = (Read(args.Positional), Read(args.All("against")));
        // A sprite among its own references would never be outside their range.
        var both = references.Where(r => sprites.Any(s => s.Key == r.Key)).ToArray();
        if (both.Length > 0 && both.Length == references.Length) throw new CliError("there is no other sprite to compare with; --against has only the sprites to measure");
        references = [.. references.Except(both)];

        var basis = references.Length > 0 ? references : sprites;
        var (dark, why) = args.Get("dark") is { } text ? (Box.ParsePixels("dark", text, 0, 100), "") : Dark([.. basis.Select(b => b.Style)]);
        var (rows, compared) = (Measure(sprites), Measure(references));

        var table = new List<string[]> { (string[])["sprite", "at", .. Numbers, "outline", "colors"] };
        if (compared.Length > 0) table.Add([$"{compared.Length} reference{(compared.Length == 1 ? "" : "s")}", "-", .. Numbers.Select((_, i) => Range(compared.Select(c => c.Values[i]), i == Percentage ? "%" : "")), Ranges(c => c.Outline), Ranges(c => c.Colors)]);
        table.AddRange(rows.Select(r => (string[])[r.Name, r.At, .. r.Values.Select((v, i) => $"{(IsOutside(v, compared.Select(c => c.Values[i])) ? Mark : "")}{Number(v)}{(i == Percentage ? "%" : "")}"), List(r, c => c.Outline), List(r, c => c.Colors)]));
        var widths = Enumerable.Range(0, table[0].Length).Select(c => table.Max(r => r[c].Length)).ToArray();
        return string.Join('\n', [
            $"dark is a brightness up to {dark}{why}",
            .. compared.Length > 0 ? [$"{Mark} is outside the range of the references"] : Array.Empty<string>(),
            .. both.Length > 0 ? [$"left out of the references: {string.Join(", ", both.Select(b => b.Name))}"] : Array.Empty<string>(),
            .. table.Select(r => string.Join("  ", r.Select((cell, c) => c == 0 || c >= Numbers.Length + 2 ? cell.PadRight(widths[c]) : cell.PadLeft(widths[c]))).TrimEnd()),
            .. sprites.Concat(references).Where(s => s.Background != null).GroupBy(s => s.Background!.Value)
                .Select(g => $"note: {(g.Count() == 1 ? $"{g.First().Name} has" : $"{g.Count()} sprites have")} {Grid.Hex(g.Key)} all around {(g.Count() == 1 ? "it" : "them")}; if that is a background, add --empty {string.Join(',', empty.Append(g.Key).Select(Grid.Hex))}")]);

        (string Name, string Key, string At, Style Style, uint? Background)[] Read(IEnumerable<string> texts)
        {
            var pictures = texts.SelectMany(t => Picture.ReadEach(t, files)).ToArray();
            var names = Picture.ShortNames([.. pictures.Select(p => p.Name)]);
            return [.. pictures.Select((p, i) =>
            {
                var image = Empty.Clear(p.Picture.Image.Part(p.Picture.Box), empty);
                var visible = image.Visible(image.Whole) ?? throw new CliError($"nothing is visible in {p.Name}");
                var at = (X: visible.Left + p.Picture.Box.Left - p.Picture.Origin.X, Y: visible.Top + p.Picture.Box.Top - p.Picture.Origin.Y);
                // A layer is in the same file and box as its sprite.
                var key = $"{Path.GetFullPath(p.Picture.File).ToUpperInvariant()} {p.Picture.Box} {(Sprite.IsSprite(p.Picture.File) ? Picture.Split(p.Name).Layer : "")}";
                return (names[i], key, $"{at.X},{at.Y}", new Style(image, visible), Empty.Background(image));
            })];
        }

        Measured[] Measure((string Name, string Key, string At, Style Style, uint? Background)[] found) => [.. found.Select(f => (f.Name, f.At, S: f.Style)).Select(f =>
            new Measured(f.Name, f.At, [f.S.Box.Width, f.S.Box.Height, f.S.Pixels, f.S.Colors.Length, f.S.NoOutline, f.S.DarkInside(dark), .. f.S.Straight, f.S.Single, f.S.Changes], f.S.Outline, f.S.Colors))];

        // A color that every reference has is part of the style, so a sprite without it has 0% of it.
        string List(Measured sprite, Func<Measured, (uint Color, int Percent)[]> colors)
        {
            var own = colors(sprite);
            var missing = compared.SelectMany(colors).Select(c => c.Color).Distinct().Where(c => Shares(c, colors).Min() > 0 && !own.Any(o => o.Color == c)).Select(c => (Color: c, Percent: 0));
            var all = own.Concat(missing).Select((c, i) => (Index: i, IsMarked: IsOutside(c.Percent, Shares(c.Color, colors)), c.Color, c.Percent)).ToArray();
            return Join(all.Where(c => c.Index < MaxColors || c.IsMarked).Select(c => $"{(c.IsMarked ? Mark : "")}{Grid.Hex(c.Color)} {c.Percent}%{(c.IsMarked ? $" ({Range(Shares(c.Color, colors), "%")})" : "")}"), all.Length);
        }

        string Ranges(Func<Measured, (uint Color, int Percent)[]> colors)
        {
            var all = compared.SelectMany(colors).GroupBy(c => c.Color).OrderByDescending(g => g.Sum(c => c.Percent)).ThenBy(g => g.Key).Select(g => g.Key).ToArray();
            return Join(all.Take(MaxColors).Select(c => $"{Grid.Hex(c)} {Range(Shares(c, colors), "%")}"), all.Length);
        }

        double[] Shares(uint color, Func<Measured, (uint Color, int Percent)[]> colors) => [.. compared.Select(c => (double)colors(c).FirstOrDefault(s => s.Color == color).Percent)];
    }

    static string Join(IEnumerable<string> colors, int all) => colors.ToArray() is var shown && all == 0 ? "none" : string.Join(", ", shown) + (all > shown.Length ? $", {all - shown.Length} more" : "");

    static bool IsOutside(double value, IEnumerable<double> range) => range.ToArray() is { Length: > 0 } values && (value < values.Min() || value > values.Max());

    static string Range(IEnumerable<double> values, string unit) => values.ToArray() is var all && all.Min() == all.Max() ? $"{Number(all[0])}{unit}" : $"{Number(all.Min())}-{Number(all.Max())}{unit}";

    static string Number(double value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>What counts as dark: as dark as the outline that most of the edge has, or without one, as the darkest color.</summary>
    static (int Brightness, string Why) Dark(Style[] styles)
    {
        var outlines = styles.SelectMany(s => s.OutlinePixels).GroupBy(c => c.Key).OrderByDescending(g => g.Sum(c => c.Value)).ThenBy(g => g.Key).Select(g => g.Key).ToArray();
        var color = outlines.Length > 0 ? outlines[0] : styles.SelectMany(s => s.Colors).Select(c => c.Color).MinBy(c => (Grid.Brightness(c), c));
        return (Math.Min(100, Grid.Brightness(color) + Similar), $", like {(outlines.Length > 0 ? "the most common outline" : "the darkest color")} {Grid.Hex(color)}; --dark sets another");
    }
}
