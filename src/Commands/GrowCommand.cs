namespace PngCli.Commands;

static class GrowCommand
{
    const int Most = 256;
    static readonly string[] Sides = ["left", "top", "right", "bottom"];

    public static string Run(string[] argv)
    {
        var args = new Arguments("grow", argv, 1, string.Join(' ', Sides));
        var amounts = Sides.Select(s => (Side: s, Pixels: args.Get(s) is { } text ? Box.ParsePixels(s, text, -Most, Most) : 0)).Where(a => a.Pixels != 0).ToArray();
        if (amounts.Length == 0) throw new CliError("nothing to change; give the pixels to grow with --left, --top, --right or --bottom, negative to shrink");
        var edit = new LayerEdit(args.Positional[0], amounts.Max(a => Math.Abs(a.Pixels)));
        var pixels = edit.Pixels;
        var box = edit.Box ?? pixels.Area;
        if (pixels.Visible(box) is null) throw new CliError($"nothing is visible in {args.Positional[0]}");

        var (main, outline) = MainColors(pixels, box);
        var unsure = new HashSet<(int X, int Y)>();
        foreach (var (side, amount) in amounts)
        {
            Stretch(pixels, box, side, amount, main, outline, unsure);
            // What went past the box still belongs to the part when the next side is done.
            if (amount > 0) box = side switch
            {
                "left" => new(box.Left - amount, box.Top, box.Width + amount, box.Height),
                "top" => new(box.Left, box.Top - amount, box.Width, box.Height + amount),
                "right" => new(box.Left, box.Top, box.Width + amount, box.Height),
                _ => new(box.Left, box.Top, box.Width, box.Height + amount),
            };
        }
        if (pixels.Visible(box) is null) throw new CliError("nothing would be left; shrink by less, or delete the layer from the file");
        return edit.Save($",\"unsure\":[{string.Join(',', Boxes(unsure).Select(b => LayerEdit.Json(b)))}]");
    }

    /// <summary>A box around each group of pixels that touch, so that two columns far apart don't seem to include all between them.</summary>
    static IEnumerable<Box> Boxes(HashSet<(int X, int Y)> pixels)
    {
        var left = new HashSet<(int X, int Y)>(pixels);
        foreach (var first in pixels.OrderBy(p => p.Y).ThenBy(p => p.X))
        {
            if (!left.Remove(first)) continue;
            var (group, open) = (new List<(int X, int Y)> { first }, new Stack<(int X, int Y)>([first]));
            while (open.TryPop(out var p))
                foreach (var next in new[] { (p.X - 1, p.Y), (p.X + 1, p.Y), (p.X, p.Y - 1), (p.X, p.Y + 1) })
                    if (left.Remove(next)) { group.Add(next); open.Push(next); }
            var (x, y) = (group.Min(p => p.X), group.Min(p => p.Y));
            yield return new(x, y, group.Max(p => p.X) + 1 - x, group.Max(p => p.Y) + 1 - y);
        }
    }

    /// <summary>The most common characters inside the part and on its edge.</summary>
    static (char Main, char Outline) MainColors(LayerPixels pixels, Box box)
    {
        var (inside, edge) = (new Dictionary<char, int>(), new Dictionary<char, int>());
        for (var y = box.Top; y < box.Bottom; y++)
            for (var x = box.Left; x < box.Right; x++)
                if (pixels.IsVisible(x, y) && (pixels.IsInside(x, y) ? inside : edge) is var counts) counts[pixels[x, y]] = counts.GetValueOrDefault(pixels[x, y]) + 1;
        var outline = Most(edge, Grid.Transparent);
        // A part so thin that it is all edge.
        return (Most(inside, Most(new(edge.Where(c => c.Key != outline)), outline)), outline);

        static char Most(Dictionary<char, int> counts, char none) => counts.Count == 0 ? none : counts.OrderByDescending(c => c.Value).ThenBy(c => c.Key).First().Key;
    }

    /// <summary>
    /// In each column (or row, for left and right), repeats or removes pixels of the main color nearest to the side, so that the
    /// shading and the outline beyond them move along unchanged.
    /// </summary>
    static void Stretch(LayerPixels pixels, Box box, string side, int amount, char main, char outline, HashSet<(int X, int Y)> unsure)
    {
        var sideways = side is "left" or "right";
        // Steps from the side of the box inwards.
        (int X, int Y) At(int line, int step) => side switch
        {
            "left" => (box.Left + step, line),
            "right" => (box.Right - 1 - step, line),
            "top" => (line, box.Top + step),
            _ => (line, box.Bottom - 1 - step),
        };
        char Get(int line, int step) => At(line, step) is var (x, y) ? pixels[x, y] : default;

        for (var line = sideways ? box.Top : box.Left; line < (sideways ? box.Bottom : box.Right); line++)
        {
            var length = sideways ? box.Width : box.Height;
            var start = 0;
            while (start < length && Get(line, start) == Grid.Transparent) start++;
            if (start == length) continue;
            // From the side inwards, up to the first gap.
            var run = Enumerable.Range(start, length - start).Select(s => Get(line, s)).TakeWhile(c => c != Grid.Transparent).ToList();
            var (end, isUnsure) = (start + run.Count, false);
            for (var i = 0; i < Math.Abs(amount) && run.Count > 0; i++)
            {
                var (index, sure) = Pick(run, main, outline, amount < 0);
                isUnsure |= !sure;
                if (amount > 0) run.Insert(index, run[index]);
                else run.RemoveAt(index);
            }
            for (var step = end - run.Count; step < start; step++)
                if (Get(line, step) != Grid.Transparent)
                    throw new CliError($"growing to the {side} would cover the layer's own pixel at {At(line, step).X},{At(line, step).Y}, outside the box; grow by less, or use a box that has it too");
            for (var step = Math.Min(start, end - run.Count); step < end; step++)
            {
                var (x, y) = At(line, step);
                var index = step - (end - run.Count);
                pixels[x, y] = index < 0 ? Grid.Transparent : run[index];
                if (isUnsure && index >= 0) unsure.Add((x, y));
            }
        }
    }

    /// <summary>Which pixel to repeat or remove, and whether the main color decided it.</summary>
    static (int Index, bool IsSure) Pick(List<char> run, char main, char outline, bool isRemoving)
    {
        var pieces = new List<(char Character, int Start, int Length)>();
        for (var i = 0; i < run.Count; i++)
            if (i > 0 && run[i] == run[i - 1]) pieces[^1] = pieces[^1] with { Length = pieces[^1].Length + 1 };
            else pieces.Add((run[i], i, 1));

        var mains = pieces.Where(p => p.Character == main).ToArray();
        if (mains.Length > 0)
        {
            // Taking away all of a piece would join what is on both sides of it.
            var piece = isRemoving && mains.Any(p => p.Length > 1) ? mains.First(p => p.Length > 1) : mains[0];
            var isLast = isRemoving && mains.Sum(p => p.Length) == 1 && run.Any(c => c != main && c != outline);
            return (piece.Start, !isLast && (piece.Length > 1 || mains.Length == 1));
        }
        // One piece that is more than half of the run is the main one there, such as in the side of a rim, which is all outline.
        var most = pieces.Where(p => 2 * p.Length > run.Count).ToArray();
        var others = most.Length > 0 ? most : [.. pieces.Where(p => p.Character != outline)];
        // OrderByDescending keeps the order of equals, so the one nearest to the side wins.
        return ((others.Length > 0 ? others : [.. pieces]).OrderByDescending(p => p.Length).First().Start, most.Length > 0);
    }
}
