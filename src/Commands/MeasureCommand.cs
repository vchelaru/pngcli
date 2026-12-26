using System.Globalization;

namespace PngCli.Commands;

static class MeasureCommand
{
    /// <summary>How many colors a list has, next to those that are marked.</summary>
    const int MaxColors = 12;
    const string Mark = "*";

    record Measured(string Name, string At, double[] Values, (uint Color, int Percent)[] Colors);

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

        int? dark = args.Get("dark") is { } text ? Box.ParsePixels("dark", text, 0, 100) : null;
        string[] numbers = ["width", "height", "pixels", "colors", .. dark == null ? Array.Empty<string>() : ["dark"], "straight-left", "straight-top", "straight-right", "straight-bottom", "single", "changes"];
        var (rows, compared) = (Measure(sprites), Measure(references));

        var table = new List<string[]> { (string[])["sprite", "at", .. numbers, "colors"] };
        if (compared.Length > 0) table.Add([$"{compared.Length} reference{(compared.Length == 1 ? "" : "s")}", "-", .. numbers.Select((_, i) => Range(compared.Select(c => c.Values[i]), "")), Ranges()]);
        table.AddRange(rows.Select(r => (string[])[r.Name, r.At, .. r.Values.Select((v, i) => $"{(IsOutside(v, compared.Select(c => c.Values[i])) ? Mark : "")}{Number(v)}"), List(r)]));
        var widths = Enumerable.Range(0, table[0].Length).Select(c => table.Max(r => r[c].Length)).ToArray();
        return string.Join('\n', [
            .. dark == null ? Array.Empty<string>() : [$"dark is a brightness up to {dark}"],
            .. compared.Length > 0 ? [$"{Mark} is outside the range of the references"] : Array.Empty<string>(),
            .. both.Length > 0 ? [$"left out of the references: {string.Join(", ", both.Select(b => b.Name))}"] : Array.Empty<string>(),
            .. table.Select(r => string.Join("  ", r.Select((cell, c) => c == 0 || c >= numbers.Length + 2 ? cell.PadRight(widths[c]) : cell.PadLeft(widths[c]))).TrimEnd())]);

        (string Name, string Key, string At, Style Style)[] Read(IEnumerable<string> texts)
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
                return (names[i], key, $"{at.X},{at.Y}", new Style(image, visible));
            })];
        }

        Measured[] Measure((string Name, string Key, string At, Style Style)[] found) => [.. found.Select(f => (f.Name, f.At, S: f.Style)).Select(f =>
            new Measured(f.Name, f.At, [f.S.Box.Width, f.S.Box.Height, f.S.Pixels, f.S.Colors.Length, .. dark is { } most ? [f.S.Dark(most)] : Array.Empty<double>(), .. f.S.Straight, f.S.Single, f.S.Changes], f.S.Colors))];

        // A sprite without a color that every reference has is outside their range with 0% of it.
        string List(Measured sprite)
        {
            var own = sprite.Colors;
            var missing = compared.SelectMany(c => c.Colors).Select(c => c.Color).Distinct().Where(c => Shares(c).Min() > 0 && !own.Any(o => o.Color == c)).Select(c => (Color: c, Percent: 0));
            var all = own.Concat(missing).Select((c, i) => (Index: i, IsMarked: IsOutside(c.Percent, Shares(c.Color)), c.Color, c.Percent)).ToArray();
            return Join(all.Where(c => c.Index < MaxColors || c.IsMarked).Select(c => $"{(c.IsMarked ? Mark : "")}{Grid.Hex(c.Color)} {c.Percent}%{(c.IsMarked ? $" ({Range(Shares(c.Color), "%")})" : "")}"), all.Length);
        }

        string Ranges()
        {
            var all = compared.SelectMany(c => c.Colors).GroupBy(c => c.Color).OrderByDescending(g => g.Sum(c => c.Percent)).ThenBy(g => g.Key).Select(g => g.Key).ToArray();
            return Join(all.Take(MaxColors).Select(c => $"{Grid.Hex(c)} {Range(Shares(c), "%")}"), all.Length);
        }

        double[] Shares(uint color) => [.. compared.Select(c => (double)c.Colors.FirstOrDefault(s => s.Color == color).Percent)];
    }

    static string Join(IEnumerable<string> colors, int all) => colors.ToArray() is var shown ? string.Join(", ", shown) + (all > shown.Length ? $", {all - shown.Length} more" : "") : "";

    static bool IsOutside(double value, IEnumerable<double> range) => range.ToArray() is { Length: > 0 } values && (value < values.Min() || value > values.Max());

    static string Range(IEnumerable<double> values, string unit) => values.ToArray() is var all && all.Min() == all.Max() ? $"{Number(all[0])}{unit}" : $"{Number(all.Min())}-{Number(all.Max())}{unit}";

    static string Number(double value) => value.ToString(CultureInfo.InvariantCulture);
}
