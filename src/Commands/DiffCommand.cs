namespace PngCli.Commands;

static class DiffCommand
{
    /// <summary>How far a drawing is looked for, and in how many pixels at most: a frame, not a sheet.</summary>
    const int MaxMove = 16, MaxMovePixels = 256 * 256;

    public static string Run(string[] argv)
    {
        if (argv.Contains("--relation")) return Relations(argv);
        var args = new Arguments("diff", argv, 2, "out empty", repeatable: "ignore");
        var files = new ReadFiles();
        var (first, second) = (Picture.Read(args.Positional[0], files: files), Picture.Read(args.Positional[1], files: files));
        if (args.Get("out") is { } path) Image.CheckOutput(path, first.File, second.File);
        var lists = args.All("ignore").Where(IsBoxList).ToDictionary(i => i, i => new BoxList(i));
        var empty = args.Get("empty") is { } colors ? Empty.Parse(colors) : lists.Values.FirstOrDefault(l => l.Empty != null)?.Empty ?? [];
        var (a, b) = (Empty.Clear(first.Image.Part(first.Box), empty), Empty.Clear(second.Image.Part(second.Box), empty));
        if (a.Width != b.Width || a.Height != b.Height) throw new CliError($"sizes differ: {a.Width}x{a.Height} and {b.Width}x{b.Height}; to compare a part, put its box after the file, as in {second.File}:x,y,w,h");

        var ignored = new bool[a.Width * a.Height];
        foreach (var box in args.All("ignore").Distinct().SelectMany(Ignored))
        {
            box.CheckInside(first.Image, first.File);
            for (var y = Math.Max(box.Top, first.Box.Top); y < Math.Min(box.Bottom, first.Box.Bottom); y++)
                for (var x = Math.Max(box.Left, first.Box.Left); x < Math.Min(box.Right, first.Box.Right); x++) ignored[(y - first.Box.Top) * a.Width + x - first.Box.Left] = true;
        }

        var picture = new Image(a.Width, a.Height);
        var ignoredCount = 0;
        var (count, left, top, right, bottom) = (0, a.Width, a.Height, 0, 0);
        for (var y = 0; y < a.Height; y++)
            for (var x = 0; x < a.Width; x++)
            {
                var from = a.At(x, y);
                var to = b.At(x, y);
                var mark = picture.At(x, y);
                var same = from.SequenceEqual(to) || (from[3] == 0 && to[3] == 0);
                if (!same && ignored[y * a.Width + x]) ignoredCount++;
                if (same || ignored[y * a.Width + x])
                {
                    from.CopyTo(mark);
                    mark[3] /= 4;
                    continue;
                }
                (mark[0], mark[1], mark[2], mark[3]) = (255, 0, 255, 255);
                count++;
                (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x + 1), y + 1);
            }
        if (args.Get("out") is { } output) picture.Write(output);
        var bounds = count == 0 ? "null" : $"\"{new Box(first.Box.Left + left, first.Box.Top + top, right - left, bottom - top)}\"";
        var ignoredPart = args.Get("ignore") == null ? "" : $",\"ignored\":{ignoredCount}";
        var movedPart = FindMove(a, b, ignored, count) is { } move ? $",\"moved\":\"{move.X},{move.Y}\",\"differentAfterMove\":{move.Different}" : "";
        // A background covers the drawing's own place, and a move can't bring it along.
        var hintPart = count > 0 && movedPart == "" && args.Get("empty") == null && a.Width * a.Height <= MaxMovePixels && Empty.Background(a) is { } around && Empty.Background(b) == around
            ? $",\"hint\":\"if {Grid.Hex(around)} is a background, add --empty {Grid.Hex(around)}\"" : "";
        return $$"""{"different":{{count}},"bounds":{{bounds}}{{ignoredPart}}{{movedPart}}{{hintPart}}}""";

        IEnumerable<Box> Ignored(string text) => FrameList.IsFrameList(text) ? FrameList.Load(text, files).Entries.Select(e => e.Frame.Picture.Box)
            : Animation.FileEnd(text) >= 0 ? Frame.Find(text, files).Select(f => f.Picture.Box)
            : lists.TryGetValue(text, out var list) ? list.LeftOut
            : [Box.Parse(text)];

        static bool IsBoxList(string text) => !FrameList.IsFrameList(text) && Animation.FileEnd(text) < 0 && Box.TryParse(text) == null && File.Exists(text);
    }

    /// <summary>How each picture relates to the first one. Those with the same answer are on one line.</summary>
    static string Relations(string[] argv)
    {
        var args = new Arguments("diff", argv, 1, "out empty", repeatable: "ignore", more: true, flags: "relation");
        if (new[] { "out", "ignore" }.FirstOrDefault(o => args.Get(o) != null) is { } option) throw new CliError($"--{option} can't be used with --relation");
        var files = new ReadFiles();
        var given = args.Get("empty");
        var empty = given != null ? Empty.Parse(given) : [];
        var frames = args.Positional.SelectMany(t => Frame.Find(t, files).Select(f => (Name: Animation.IsAnimation(f.Source) ? f.Text : t, Image: Empty.Clear(f.Picture.Image.Part(f.Picture.Box), empty)))).ToArray();
        if (frames.Length < 2) throw new CliError("--relation needs at least two pictures or frames");
        var names = Picture.ShortNames([.. frames.Select(f => f.Name)]);
        var first = frames[0].Image;
        var lines = frames.Zip(names).Skip(1).Select(f => (Name: f.Second, Text: Relation.Describe(first, f.First.Image))).GroupBy(f => f.Text)
            .Select(g => $"{string.Join(", ", g.Select(f => f.Name))}: {g.Key}");
        var hint = given == null && Empty.Background(first) is { } around && frames.Skip(1).Any(f => !f.Image.LooksLike(first) && Empty.Background(f.Image) == around)
            ? $"\nnote: {Grid.Hex(around)} is at least half of the edge of these pictures; --empty {Grid.Hex(around)} treats it as transparent" : "";
        return $"first: {names[0]}, {first.Width}x{first.Height}\n{string.Join('\n', lines)}{hint}";
    }

    /// <summary>How far the second image is the first one moved, when that explains most of what differs, and how many pixels differ then.</summary>
    static (int X, int Y, int Different)? FindMove(Image a, Image b, bool[] ignored, int different)
    {
        if (different == 0 || a.Width * a.Height > MaxMovePixels) return null;
        var (from, to) = (a.Colors(), b.Colors());
        var most = different / 2;
        (int X, int Y, int Different)? best = null;
        // Of two moves that explain as much, the shorter one is right.
        var range = Enumerable.Range(-MaxMove, 2 * MaxMove + 1).ToArray();
        foreach (var (x, y) in range.SelectMany(y => range.Select(x => (x, y))).Where(m => m != (0, 0)).OrderBy(m => Math.Abs(m.x) + Math.Abs(m.y)))
            if (Count(x, y, best is { } found ? found.Different - 1 : most) is { } count) best = (x, y, count);
        return best;

        // Null when there are more than the limit.
        int? Count(int moveX, int moveY, int limit)
        {
            var (count, same) = (0, 0);
            for (var y = 0; y < a.Height; y++)
                for (var x = 0; x < a.Width; x++)
                {
                    var i = y * a.Width + x;
                    if (ignored[i]) continue;
                    // What the move takes out of the picture is lost, and differs too.
                    if (from[i] != 0 && !a.Whole.Holds(x + moveX, y + moveY)) count++;
                    var old = a.Whole.Holds(x - moveX, y - moveY) ? from[i - moveY * a.Width - moveX] : 0;
                    if (old != to[i]) count++;
                    else if (old != 0) same++;
                    if (count > limit) return null;
                }
            // Otherwise little of the drawing is there again.
            return same > count ? count : null;
        }
    }
}
