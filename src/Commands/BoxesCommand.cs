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

        if (args.Get("empty") == null && args.Get("grid") == null && Grid.Count(picture.Image, picture.Image.Whole).Colors.Sum(c => c.Count) == picture.Image.Width * picture.Image.Height)
            throw new CliError($"{picture.File} has no transparent pixels, so all of it is one group; name its background colors with --empty, such as --empty FF00FF, or \"none\" when it has none, or give the size of its cells with --grid");
        var empty = args.Get("empty") is { } given ? Empty.Parse(given) : [];
        var sprites = Find(Empty.Clear(picture.Image, empty), picture.Box, gap, grid, areas);
        if (sprites.Count == 0) throw new CliError($"nothing is visible in {text}");
        var (names, notes) = Names(sprites, args.Get("names"));

        if (output != null) Draw(picture.Image, picture.Box, empty, sprites, [], []).Write(output);
        return string.Join('\n', [
            .. empty.Length > 0 ? [$"{Empty.Word} {string.Join(' ', empty.Select(Grid.Hex))}"] : Array.Empty<string>(),
            .. sprites.Select((b, i) => $"{names[i]} {b}"),
            .. notes.Select(n => $"{BoxList.Note} {n}")]);
    }

    /// <summary>The groups of visible pixels in an area, or its cells that have any. A part with cells of its own is split into those, and the rest is looked at without it.</summary>
    static List<Box> Find(Image image, Box area, int gap, (int Width, int Height)? grid, GridArea[] areas)
    {
        var rest = image;
        if (areas.Length > 0)
        {
            rest = new(image.Width, image.Height, [.. image.Pixels]);
            foreach (var part in areas) new Image(part.Area.Width, part.Area.Height).CopyTo(rest, part.Area.Left, part.Area.Top);
        }
        var found = grid is { } size ? [.. new GridArea(size.Width, size.Height, area).Cells().Where(c => rest.Visible(c) != null)] : Islands.Find(rest, area, gap);
        return areas.Length == 0 ? found : Islands.InRows([.. found, .. areas.SelectMany(a => a.Cells()).Where(c => image.Visible(c) != null)]);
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

    /// <summary>The name of each sprite, and what to say about them: that of the one box of the old list it has in it, or else a free number.</summary>
    static (string[] Names, List<string> Notes) Names(List<Box> sprites, string? file)
    {
        if (file == null) return ([.. sprites.Select((_, i) => $"sprite{i + 1}")], []);
        var old = new BoxList(file).Sprites;
        if (old.Count == 0) throw new CliError($"{file} has no names; write the new list to another file, because \"> {file}\" empties it first");

        var (names, notes, found) = (new string[sprites.Count], new List<string>(), new HashSet<int>());
        var (taken, next) = (old.Select(o => o.Name).ToHashSet(StringComparer.OrdinalIgnoreCase), 1);
        var added = new List<string>();
        for (var i = 0; i < names.Length; i++)
        {
            var inside = Enumerable.Range(0, old.Count).Where(o => sprites[i].Holds(old[o].Box)).ToArray();
            found.UnionWith(inside);
            if (inside.Length == 1)
            {
                names[i] = old[inside[0]].Name;
                continue;
            }
            while (taken.Contains($"sprite{next}")) next++;
            names[i] = $"sprite{next++}";
            if (inside.Length == 0) added.Add(names[i]);
            else notes.Add($"{names[i]} has several old names in it: {string.Join(", ", inside.Select(o => old[o].Name))}");
        }
        if (added.Count > 0) notes.Add($"without an old name: {string.Join(", ", added)}");
        var lost = Enumerable.Range(0, old.Count).Where(i => !found.Contains(i)).Select(i => $"{old[i].Name} {old[i].Box}").ToArray();
        if (lost.Length > 0) notes.Add($"old names that found no box: {string.Join(", ", lost)}");
        return (names, notes);
    }

    /// <summary>A part of a sheet without its background, with a blue line around each sprite and its number, a red one around the boxes of notes, and enclosed areas in yellow.</summary>
    public static Image Draw(Image image, Box area, uint[] empty, List<Box> sprites, List<Box> leftOut, IEnumerable<Region> enclosed)
    {
        var zoom = Math.Min(MaxZoom, MaxSide / Math.Max(area.Width, area.Height));
        if (zoom < 1) throw new CliError($"{area.Width}x{area.Height} pixels are too many for one picture to look at; show a part of up to {MaxSide}x{MaxSide} at a time with \"boxes --box\"");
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
