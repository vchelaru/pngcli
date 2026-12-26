namespace PngCli.Commands;

static class BoxesCommand
{
    /// <summary>Longest side of the picture. A bigger one gets shrunk when it is looked at.</summary>
    const int MaxSide = 2000, MaxZoom = 4;

    static ReadOnlySpan<byte> SpriteColor => [0, 90, 255, 255];
    static ReadOnlySpan<byte> LeftOutColor => [255, 0, 0, 255];
    static ReadOnlySpan<byte> EnclosedColor => [255, 230, 0, 255];

    public static string Run(string[] argv)
    {
        var args = new Arguments("boxes", argv, 1, "gap box out empty names", "grid");
        var text = args.Positional[0];
        var files = new ReadFiles();
        var output = args.Get("out");
        if (Animation.FileEnd(text) >= 0)
        {
            if (new[] { "gap", "box", "empty", "grid", "names" }.FirstOrDefault(o => args.Get(o) != null) is { } option)
                throw new CliError($"--{option} is for finding sprites in a picture; an animation has its frames written down");
            var frames = Frame.Find(text, files);
            if (output != null)
            {
                Image.CheckOutput(output, [.. frames.Select(f => f.Picture.File)]);
                PreviewCommand.Write(output, [.. frames.Select(f => new PreviewCommand.View(f.Name, [new(f.Picture, 0, 0)]))], null);
            }
            return string.Join('\n', frames.Select(f => $"{f.Name} {f.Picture.File}:{f.Picture.Box}"));
        }

        var picture = Picture.Read(text, args.Get("box"), files);
        if (output != null) Image.CheckOutput(output, picture.File);
        var gap = args.Get("gap") is { } number ? Box.ParsePixels("gap", number, 0, 64) : 0;
        var (grid, areas) = ReadGrids(args, picture);

        var suggested = args.Get("empty") == null ? Empty.Suggest(picture.Image) : null;
        // On a transparent sheet a cell's color is a guess that would change what is found, so it is only mentioned.
        var empty = args.Get("empty") is { } given ? Empty.Of(picture.Image, Empty.Parse(given)) : suggested?.Around != null ? suggested : null;
        var layout = Layout.Find(picture.Image, picture.Box, empty, gap, grid, areas);
        if (layout.Sprites.Count == 0 && layout.LeftOut.Count == 0) throw new CliError($"nothing is visible in {text}");
        var names = Names(layout, args.Get("names"));
        if (grid == null) AddGrids(layout, names, text, args, picture, empty, areas);
        AddSplit(layout, names, gap, areas);
        var specks = layout.Sprites.Count(b => b is { Width: 1, Height: 1 });
        if (specks >= 5) layout.Notes.Add($"{specks} sprites are a single pixel. If they are parts of bigger drawings, such as sparks, a --grid with the cells of those keeps them together");
        if (suggested != null)
        {
            var doubtful = empty == null ? [.. suggested.Colors, .. suggested.Doubtful] : suggested.Doubtful;
            if (doubtful.Length > 0) layout.Notes.Add($"sprites may have cells with a background of {string.Join(" or ", doubtful.Take(4).Select(Grid.Hex))}; look, and if so add --empty {string.Join(",", (empty?.Colors ?? []).Append(doubtful[0]).Select(Grid.Hex))}");
        }
        if (args.Get("empty") == null && suggested == null)
            layout.Notes.Add("no color fills most of the picture's edge, so only transparent pixels are empty; if it has a background color, name it with --empty");

        if (output != null) Draw(picture.Image, picture.Box, empty?.Colors ?? [], layout.Sprites, [.. layout.LeftOut.Select(l => l.Box)], []).Write(output);
        return string.Join('\n', [
            .. empty is { Colors.Length: > 0 } ? [$"{Empty.Word} {string.Join(' ', empty.Colors.Select(Grid.Hex))}"] : Array.Empty<string>(),
            .. layout.Sprites.Select((b, i) => $"{names[i]} {b}"),
            .. layout.LeftOut.Select(l => $"{BoxList.Note} {l.Kind} {l.Box}"),
            .. layout.Notes.Select(n => $"{BoxList.Note} {n}")]);
    }

    /// <summary>The size for all cells, and the parts that have their own.</summary>
    static ((int, int)?, GridArea[]) ReadGrids(Arguments args, Picture picture)
    {
        (int, int)? grid = null;
        var areas = new List<GridArea>();
        foreach (var text in args.All("grid"))
        {
            var parts = text.Split(':');
            if (parts.Length > 2 || Box.TryParsePoint(parts[0]) is not ( > 0, > 0) || Box.TryParsePoint(parts[0]) is not { } size)
                throw new CliError($"--grid needs the width and height of a cell, such as 16,16, or with the part to split, such as 16,16:0,96,256,48: {text}");
            var (width, height) = size;
            if (parts.Length == 1)
            {
                if (grid != null) throw new CliError($"only one --grid can be for the whole picture; add the part to split to the others, such as {text}:0,96,256,48");
                grid = (width, height);
                continue;
            }
            var area = new GridArea(width, height, Box.Parse(parts[1]));
            area.Area.CheckInside(picture.Image, picture.File);
            if (areas.FirstOrDefault(a => a.Area.Overlaps(area.Area)) is { Width: > 0 } other) throw new CliError($"--grid {other} and --grid {area} overlap; a pixel can be in one cell only");
            areas.Add(area);
        }
        return (grid, [.. areas]);
    }

    /// <summary>Notes the sprites that look like several cells, and the command that splits them.</summary>
    static void AddGrids(Layout layout, string[] names, string text, Arguments args, Picture picture, Empty? empty, GridArea[] given)
    {
        var known = given.SelectMany(g => g.Cells()).ToHashSet();
        var found = Grids.Suggest(picture.Image, picture.Box, empty, [.. layout.Sprites.Where(s => !known.Contains(s))]);
        found.RemoveAll(f => given.Any(g => g.Area.Overlaps(f.Area)));
        if (found.Count == 0) return;
        foreach (var grid in found)
            layout.Notes.Add($"{string.Join(", ", layout.Sprites.Zip(names, (b, n) => (Box: b, Name: n)).Where(s => s.Box.Overlaps(grid.Area)).Take(6).Select(s => s.Name))}: {grid.Area} looks like {grid.Width}x{grid.Height} cells");
        var options = new[] { "box", "empty", "gap" }.Where(o => args.Get(o) != null).Select(o => $" --{o} {args.Get(o)}");
        layout.Notes.Add($"if so, split them with: pngcli boxes {(text.AsSpan().ContainsAny(' ', '\\') ? $"\"{text}\"" : text)}{string.Concat(options)}{string.Concat(given.Concat(found).Select(g => $" --grid {g}"))}");
    }

    /// <summary>Notes two sprites that are close, and only together as high as others in their row: one that fell apart.</summary>
    static void AddSplit(Layout layout, string[] names, int gap, GridArea[] areas)
    {
        const int near = 2;
        var sprites = layout.Sprites;
        for (var i = 0; i < sprites.Count; i++)
            for (var j = i + 1; j < sprites.Count; j++)
            {
                var (a, b) = (sprites[i], sprites[j]);
                if (!new Box(a.Left - near - 1, a.Top - near - 1, a.Width + 2 * near + 2, a.Height + 2 * near + 2).Overlaps(b)) continue;
                var whole = Islands.Join([a, b], near)[0];
                if (!IsUsual(whole) || IsUsual(a) || IsUsual(b) || areas.Any(g => g.Area.Overlaps(whole)) || sprites.Any(s => s != a && s != b && s.Overlaps(whole))) continue;
                var distance = Enumerable.Range(gap + 1, near + 1).First(g => Islands.Join([a, b], g).Count == 1);
                var joined = Islands.Join([.. sprites], distance).Count;
                layout.Notes.Add($"{names[i]} and {names[j]} may be one sprite, which would be as high as others beside it. {(sprites.Count - joined <= 4 ? $"--gap {distance} joins them{(sprites.Count - joined > 1 ? $", and makes {sprites.Count - joined} fewer sprites in all" : "")}" : $"In place of both, write: {names[i]} {whole}")}");

                bool IsUsual(Box box) => sprites.Where(s => s != a && s != b && Math.Abs(s.Left - whole.Left) <= 4 * whole.Width && Math.Abs(s.Top - box.Top) <= 2 && Math.Abs(s.Height - box.Height) <= 2 && s.Width * 3 >= box.Width * 2 && s.Width * 2 <= box.Width * 3).Take(2).Count() == 2;
            }
    }

    /// <summary>The name of each sprite: that of the old list's box it has in it, or else a free number. What was left out but has an old name is a sprite again.</summary>
    static string[] Names(Layout layout, string? file)
    {
        if (file == null) return [.. layout.Sprites.Select((_, i) => $"sprite{i + 1}")];
        var old = new BoxList(file).Sprites;
        if (old.Count == 0) throw new CliError($"{file} has no names; write the new list to another file, because \"> {file}\" empties it first");

        var again = layout.LeftOut.Where(l => old.Any(o => l.Box.Holds(o.Box)) && !layout.Sprites.Any(l.Box.Overlaps)).ToArray();
        if (again.Length > 0)
        {
            layout.LeftOut.RemoveAll(again.Contains);
            var sprites = Islands.InRows([.. layout.Sprites, .. again.Select(l => l.Box)]);
            layout.Sprites.Clear();
            layout.Sprites.AddRange(sprites);
        }

        var (names, kept) = (new string[layout.Sprites.Count], new HashSet<int>());
        for (var i = 0; i < names.Length; i++)
        {
            var inside = Enumerable.Range(0, old.Count).Where(o => layout.Sprites[i].Holds(old[o].Box)).ToArray();
            kept.UnionWith(inside);
            if (inside.Length == 0) continue;
            // The biggest part is most likely what the whole is called after.
            names[i] = old[inside.MaxBy(o => old[o].Box.Width * old[o].Box.Height)].Name;
            if (inside.Length > 1) layout.Notes.Add($"{names[i]} now has in it: {string.Join(", ", inside.Select(o => old[o].Name).Where(n => n != names[i]))}");
        }
        var (taken, next) = (old.Select(o => o.Name).ToHashSet(StringComparer.OrdinalIgnoreCase), 1);
        var added = new List<string>();
        for (var i = 0; i < names.Length; i++)
        {
            if (names[i] != null) continue;
            while (taken.Contains($"sprite{next}")) next++;
            added.Add(names[i] = $"sprite{next++}");
        }
        if (added.Count > 0) layout.Notes.Add($"without an old name: {string.Join(", ", added)}");
        var lost = Enumerable.Range(0, old.Count).Where(i => !kept.Contains(i)).Select(i => $"{old[i].Name} {old[i].Box}").ToArray();
        if (lost.Length > 0) layout.Notes.Add($"old names that found no box: {string.Join(", ", lost)}");
        return names;
    }

    /// <summary>A part of a sheet without its background, with a blue line around each sprite and its number, a red one around what was left out, and enclosed areas in yellow.</summary>
    public static Image Draw(Image image, Box area, uint[] empty, List<Box> sprites, List<Box> leftOut, IEnumerable<Region> enclosed)
    {
        var zoom = Math.Min(MaxZoom, MaxSide / Math.Max(area.Width, area.Height));
        if (zoom < 1) throw new CliError($"{area.Width}x{area.Height} pixels are too many for one picture to look at; find and show a part of up to {MaxSide}x{MaxSide} at a time with \"boxes --box\"");
        var sheet = new Sheet(area.Width * zoom, area.Height * zoom);
        sheet.Checkerboard(0, 0, sheet.Image.Width, sheet.Image.Height);
        var clear = Empty.Clear(image, empty);
        for (var y = 0; y < area.Height; y++)
            for (var x = 0; x < area.Width; x++) sheet.Blend(x * zoom, y * zoom, zoom, clear.At(area.Left + x, area.Top + y));
        foreach (var (x, y) in enclosed.SelectMany(r => r.Points)) sheet.Fill((x - area.Left) * zoom, (y - area.Top) * zoom, zoom, zoom, EnclosedColor);
        foreach (var box in leftOut) Around(box, LeftOutColor);
        foreach (var box in sprites) Around(box, SpriteColor);
        for (var i = 0; i < sprites.Count; i++)
        {
            var (left, top) = ((sprites[i].Left - area.Left) * zoom, (sprites[i].Top - area.Top) * zoom);
            var number = $"{i + 1}";
            if (left + PixelFont.Width(number) + 2 > sheet.Image.Width || top + PixelFont.Height > sheet.Image.Height) continue;
            sheet.Fill(left, top, PixelFont.Width(number) + 2, PixelFont.Height, SpriteColor);
            sheet.Write(number, left + 1, top + 1, 1);
        }
        return sheet.Image;

        void Around(Box box, ReadOnlySpan<byte> color) => sheet.Frame((box.Left - area.Left) * zoom, (box.Top - area.Top) * zoom, box.Width * zoom, box.Height * zoom, 1, color);
    }
}
