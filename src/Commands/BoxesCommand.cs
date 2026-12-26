namespace PngCli.Commands;

static class BoxesCommand
{
    /// <summary>Starts a line that is not a sprite.</summary>
    public const string Note = "note:";
    /// <summary>Longest side of the picture. A bigger one gets shrunk when it is looked at.</summary>
    const int MaxSide = 2000, MaxZoom = 4;

    static ReadOnlySpan<byte> SpriteColor => [0, 90, 255, 255];
    static ReadOnlySpan<byte> LeftOutColor => [255, 0, 0, 255];

    public static string Run(string[] argv)
    {
        var args = new Arguments("boxes", argv, 1, "gap box out empty grid");
        var text = args.Positional[0];
        var files = new ReadFiles();
        var output = args.Get("out");
        if (Animation.FileEnd(text) >= 0)
        {
            if (new[] { "gap", "box", "empty", "grid" }.FirstOrDefault(o => args.Get(o) != null) is { } option)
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
        (int, int)? grid = args.Get("grid") is not { } size ? null
            : Box.TryParsePoint(size) is ( > 0, > 0) and var cell ? cell : throw new CliError($"--grid needs the width and height of a cell, such as 16,16: {size}");

        var suggested = args.Get("empty") == null ? Empty.Suggest(picture.Image) : null;
        // On a transparent sheet a cell's color is a guess that would change what is found, so it is only mentioned.
        var empty = args.Get("empty") is { } given ? Empty.Of(picture.Image, Empty.Parse(given)) : suggested?.Around != null ? suggested : null;
        var layout = Layout.Find(picture.Image, picture.Box, empty, gap, grid);
        if (layout.Sprites.Count == 0 && layout.LeftOut.Count == 0) throw new CliError($"nothing is visible in {text}");
        if (suggested != null)
        {
            var doubtful = empty == null ? [.. suggested.Colors, .. suggested.Doubtful] : suggested.Doubtful;
            if (doubtful.Length > 0) layout.Notes.Add($"sprites may have cells with a background of {string.Join(" or ", doubtful.Take(4).Select(Grid.Hex))}; look, and if so add --empty {string.Join(",", (empty?.Colors ?? []).Append(doubtful[0]).Select(Grid.Hex))}");
        }
        if (args.Get("empty") == null && suggested == null)
            layout.Notes.Add("no color fills most of the picture's edge, so only transparent pixels are empty; if it has a background color, name it with --empty");

        if (output != null) Draw(picture, empty, layout).Write(output);
        return string.Join('\n', [
            .. empty is { Colors.Length: > 0 } ? [$"{Empty.Word} {string.Join(' ', empty.Colors.Select(Grid.Hex))}"] : Array.Empty<string>(),
            .. layout.Sprites.Select((b, i) => $"sprite{i + 1} {b}"),
            .. layout.LeftOut.Select(l => $"{Note} {l.Kind} {l.Box}"),
            .. layout.Notes.Select(n => $"{Note} {n}")]);
    }

    /// <summary>The picture without its background, with a blue line around each sprite and its number, and a red one around what was left out.</summary>
    static Image Draw(Picture picture, Empty? empty, Layout layout)
    {
        var area = picture.Box;
        var zoom = Math.Min(MaxZoom, MaxSide / Math.Max(area.Width, area.Height));
        // Lines are drawn between the pixels, so at least two for each keep it readable.
        if (zoom < 1) throw new CliError($"{area.Width}x{area.Height} pixels are too many for one picture to look at; find and show a part of up to {MaxSide}x{MaxSide} at a time with --box");
        var sheet = new Sheet(area.Width * zoom, area.Height * zoom);
        sheet.Checkerboard(0, 0, sheet.Image.Width, sheet.Image.Height);
        var clear = Empty.Clear(picture.Image, empty?.Colors ?? []);
        for (var y = 0; y < area.Height; y++)
            for (var x = 0; x < area.Width; x++) sheet.Blend(x * zoom, y * zoom, zoom, clear.At(area.Left + x, area.Top + y));
        foreach (var (_, box) in layout.LeftOut) Around(box, LeftOutColor);
        foreach (var box in layout.Sprites) Around(box, SpriteColor);
        for (var i = 0; i < layout.Sprites.Count; i++)
        {
            var (left, top) = ((layout.Sprites[i].Left - area.Left) * zoom, (layout.Sprites[i].Top - area.Top) * zoom);
            var number = $"{i + 1}";
            if (left + PixelFont.Width(number) + 2 > sheet.Image.Width || top + PixelFont.Height > sheet.Image.Height) continue;
            sheet.Fill(left, top, PixelFont.Width(number) + 2, PixelFont.Height, SpriteColor);
            sheet.Write(number, left + 1, top + 1, 1);
        }
        return sheet.Image;

        void Around(Box box, ReadOnlySpan<byte> color) => sheet.Frame((box.Left - area.Left) * zoom, (box.Top - area.Top) * zoom, box.Width * zoom, box.Height * zoom, 1, color);
    }
}
