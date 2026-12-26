namespace PngCli.Commands;

static class LineupCommand
{
    const int Gap = 16, TitleGap = 6;
    /// <summary>The first that no sprite has is used.</summary>
    static readonly uint[] Backgrounds = [0xA0A0A0FF, 0x8098B0FF, 0xB09880FF];

    public static string Run(string[] argv)
    {
        var args = new Arguments("lineup", argv, 2, "zoom background empty", output: 0, more: true, flags: "numbered");
        var (output, files) = (args.Positional[0], new ReadFiles());
        var empty = args.Get("empty") is { } given ? Empty.Parse(given) : [];
        var chosen = args.Get("background") is not { } color ? (uint?)null : Grid.ParseColor(color) is { } parsed && (parsed & 0xFF) == 0xFF ? parsed : throw new CliError($"--background must be a color as RRGGBB: {color}");

        var pictures = args.Positional.Skip(1).SelectMany(t => Picture.ReadEach(t, files, asShown: true)).ToArray();
        Image.CheckOutput(output, [.. pictures.Select(p => p.Picture.File)]);
        var sprites = pictures.Select(p =>
        {
            var image = Empty.Clear(p.Picture.Image.Part(p.Picture.Box), empty);
            return image.Part(image.Visible(image.Whole) ?? throw new CliError($"nothing is visible in {p.Name}"));
        }).ToArray();
        int Hidden(uint color) => sprites.Sum(s => Enumerable.Range(0, s.Width * s.Height).Count(i => Grid.Color(s.At(i % s.Width, i / s.Width)) == color));
        var background = chosen ?? Backgrounds.MinBy(Hidden);
        var hidden = Hidden(background);
        var names = Picture.ShortNames([.. pictures.Select(p => p.Name)]);
        var isNumbered = args.Has("numbered");
        // Without the extension, and with a space where a name can go on in the next line.
        string[] shown = [.. names.Select(n => Picture.FileEnd(n) is > 0 and var end ? $"{Path.GetFileNameWithoutExtension(n[..end])} {n[end..].TrimStart(':', '#')}".TrimEnd() : n)];
        if (shown.Distinct().Count() < names.Distinct().Count()) shown = names;
        var titles = shown.Select((n, i) => PreviewCommand.Wrap(isNumbered ? $"{i + 1}" : n, PreviewCommand.TitleCharacters)).ToArray();
        var (titleHeight, highest) = (TitleGap + titles.Max(t => t.Count) * PreviewCommand.LineHeight, sprites.Max(s => s.Height));

        var zooms = args.Get("zoom") is { } text ? text.Split(',').Select(PreviewCommand.ParseZoom).ToArray() : [Largest(PreviewCommand.DefaultZoom) ?? 1];
        var (width, height) = Size(zooms);
        if (Math.Max(width, height) > PreviewCommand.MaxSide)
            throw new CliError($"the picture would be {width}x{height}, over the limit of {PreviewCommand.MaxSide}x{PreviewCommand.MaxSide}; "
                + (Enumerable.Range(1, Math.Min(zooms.Max(), PreviewCommand.MaxSide)).Reverse().Select(z => zooms.Select(own => Math.Min(own, z)).Distinct().ToArray()).FirstOrDefault(Fits) is { } fits ? $"what fits: --zoom {string.Join(',', fits)}" : $"show fewer sprites{(isNumbered ? "" : ", or use --numbered, which takes less room than names")}"));

        var sheet = new Sheet((int)width, (int)height);
        sheet.Fill(0, 0, (int)width, (int)height, Bytes(background));
        var ink = Bytes(Grid.Brightness(background) > 50 ? 0x000000FF : 0xFFFFFFFF);
        var floor = 0;
        foreach (var zoom in zooms)
        {
            floor += Gap + highest * zoom;
            var left = Gap + ((int)width - (int)Size([zoom]).Width) / 2;
            for (var i = 0; i < sprites.Length; i++)
            {
                var (sprite, cell) = (sprites[i], (int)CellWidth(i, zoom));
                var (spriteLeft, top) = (left + (cell - sprite.Width * zoom) / 2, floor - sprite.Height * zoom);
                for (var y = 0; y < sprite.Height; y++)
                    for (var x = 0; x < sprite.Width; x++) sheet.Blend(spriteLeft + x * zoom, top + y * zoom, zoom, sprite.At(x, y));
                for (var line = 0; line < titles[i].Count; line++)
                    sheet.Write(titles[i][line], left + (cell - TitleWidth(titles[i][line])) / 2, floor + TitleGap + line * PreviewCommand.LineHeight, PreviewCommand.TextScale, ink);
                left += cell + Gap;
            }
            floor += titleHeight;
        }
        sheet.Image.Write(output);
        return $$"""{"width":{{width}},"height":{{height}},"zoom":"{{string.Join(',', zooms)}}"}""" + (isNumbered ? string.Concat(names.Select((n, i) => $"\n{i + 1} {n}")) : "")
            + (hidden > 0 ? $"\nnote: {(hidden == 1 ? "1 pixel has" : $"{hidden} pixels have")} the color of the background, so {(hidden == 1 ? "it" : "they")} can't be seen; use another --background" : "");

        static int TitleWidth(string line) => PixelFont.Width(line) * PreviewCommand.TextScale;
        long CellWidth(int i, int zoom) => Math.Max((long)sprites[i].Width * zoom, titles[i].Max(TitleWidth));
        (long Width, long Height) Size(int[] rows) => (Gap + rows.Max(z => sprites.Select((_, i) => CellWidth(i, z) + Gap).Sum()), Gap + rows.Sum(z => (long)highest * z + titleHeight + Gap));
        int? Largest(int most) => Enumerable.Range(1, Math.Min(most, PreviewCommand.MaxSide)).Reverse().Where(z => Fits([z])).Select(z => (int?)z).FirstOrDefault();
        bool Fits(int[] rows) => Size(rows) is var s && Math.Max(s.Width, s.Height) <= PreviewCommand.MaxSide;
        static byte[] Bytes(uint color) => [(byte)(color >> 24), (byte)(color >> 16), (byte)(color >> 8), (byte)color];
    }
}
