using System.Globalization;

namespace PngCli.Commands;

static class PreviewCommand
{
    /// <summary>Longest side of a picture. A bigger one gets shrunk when it is looked at, and pixels blur or vanish.</summary>
    const int MaxSide = 2000;
    const int DefaultZoom = 10, TextScale = 2, LineHeight = (PixelFont.Height + 1) * TextScale, Gap = 16;
    /// <summary>What a column is at least wide enough for. Longer titles go on in the next line.</summary>
    const int TitleCharacters = 12;
    const double GhostOpacity = 0.4;

    /// <param name="X">Where the left edge of the picture's box goes.</param>
    public record Layer(Picture Picture, int X, int Y)
    {
        public Box Box => Picture.Box;
    }

    /// <param name="IsPlaced">Whether the first image was given a position.</param>
    /// <param name="Height">Of the frame, when that isn't the first image.</param>
    /// <param name="Group">What the views that show one motion have in common, for --onion.</param>
    /// <param name="Ghost">The view before it, to show faintly behind it.</param>
    public record View(string Title, Layer[] Layers, bool IsPlaced = false, int? Height = null, string Group = "", View? Ghost = null)
    {
        public int Floor => Height ?? Layers.FirstOrDefault()?.Box.Height ?? 0;
    }

    public static string Run(string[] argv)
    {
        var args = new Arguments("preview", argv, 1, "zoom columns", repeatable: "view frames", output: 0, flags: "onion");
        var files = new ReadFiles();
        var views = args.All("view").Select(v => ParseView(v, files)).ToArray();
        // Frames of several files are for comparing them, so each file is a column. Boxes of pictures have no names to put in a row.
        var sources = args.All("frames").GroupBy(f => FrameList.IsFrameList(f) ? Path.GetFullPath(f) : Animation.FileEnd(f) is >= 0 and var end ? Path.GetFullPath(f[..end]) : "", StringComparer.OrdinalIgnoreCase).ToArray();
        var isTable = sources.Length > 1 && !sources.Any(s => s.Key == "");
        var frames = isTable ? Table([.. sources.Select(s => (s.Key, s.SelectMany(f => NamedViews(f, files)).DistinctBy(v => v.Frame.Name).ToArray()))])
            : [.. args.All("frames").SelectMany(f => FrameViews(f, files))];
        if (views.Length > 0 && frames.Length > 0) throw new CliError("give --view or --frames, not both");
        if (frames.Length > 0) views = frames;
        if (views.Length == 0) throw new CliError("nothing to show; give at least one --view \"<title>=<image>\", or --frames");
        var output = args.Positional[0];
        Image.CheckOutput(output, [.. views.SelectMany(v => v.Layers).Select(l => l.Picture.File)]);
        var pairs = !isTable && args.All("frames").Any(FrameList.IsFrameList);
        if (pairs && args.All("frames").Any(f => !FrameList.IsFrameList(f))) throw new CliError($"give {FrameList.Extension} files or frames to --frames, not both in one picture");
        int? columns = args.Get("columns") is { } given ? Box.ParsePixels("columns", given, 1, 1000) : null;
        if (pairs && columns % 2 == 1) throw new CliError($"--columns must be even for a {FrameList.Extension} file, because each frame is shown before and after its drawing, side by side: {columns}");
        if (isTable && columns % sources.Length > 0) throw new CliError($"--columns must be a multiple of {sources.Length}, because each frame is shown for {sources.Length} files, side by side: {columns}");
        var group = isTable ? sources.Length : pairs ? 2 : 1;
        if (args.Has("onion"))
        {
            // Of a pair, only the picture with the drawing gets one, and it is the one of the pair before.
            views = [.. views.Select((v, i) => i >= group && (!pairs || i % 2 == 1) && views[i - group].Group == v.Group ? v with { Ghost = views[i - group] } : v)];
            if (!views.Any(v => v.Ghost != null)) throw new CliError("--onion shows the view before faintly behind each view, and needs two views or two frames of one animation chain");
        }
        return Write(output, views, args.Get("zoom"), group, columns ?? (isTable ? group : null), crops: frames.Length > 0);
    }

    /// <param name="zoomText">The value of --zoom, or null for the most that fits.</param>
    /// <param name="group">How many views belong together and have to stay side by side.</param>
    /// <param name="crops">Whether to leave out what is empty in all of them, but for a margin of a pixel.</param>
    public static string Write(string output, View[] views, string? zoomText, int group = 1, int? columnCount = null, bool crops = false)
    {
        // What stands on the ground does so in every view, also when one has more room above it.
        if (!views.Any(v => v.IsPlaced))
        {
            var floor = views.Max(v => v.Floor);
            views = [.. views.Select(v => Lower(v) with { Ghost = v.Ghost is { } ghost ? Lower(ghost) : null })];
            View Lower(View view) => view with { Layers = [.. view.Layers.Select(l => l with { Y = l.Y + floor - view.Floor })] };
        }
        var layers = views.SelectMany(v => v.Layers).ToArray();

        // Every view shows the same area, so the same pixel is at the same place in each.
        var (left, top) = (layers.Min(l => l.X), layers.Min(l => l.Y));
        var (width, height) = (layers.Max(l => (long)l.X + l.Box.Width) - left, layers.Max(l => (long)l.Y + l.Box.Height) - top);
        if (crops && layers.Select(l => l.Picture.Image.Visible(l.Box) is { } v ? v with { Left = l.X + v.Left - l.Box.Left, Top = l.Y + v.Top - l.Box.Top } : (Box?)null).OfType<Box>().ToArray() is { Length: > 0 } seen)
        {
            var used = Box.Around(seen);
            var (right, bottom) = (Math.Min(left + width, used.Right + 1), Math.Min(top + height, used.Bottom + 1));
            (left, top) = (Math.Max(left, used.Left - 1), Math.Max(top, used.Top - 1));
            (width, height) = (right - left, bottom - top);
        }
        var zoom = zoomText is { } text
            ? int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var given) && given > 0 ? given : throw new CliError($"--zoom must be a whole number above 0: {text}")
            : Largest(DefaultZoom, columnCount) ?? 1;
        var (columns, sheetWidth, sheetHeight) = Layout(zoom, columnCount);
        if (Math.Max(sheetWidth, sheetHeight) > MaxSide)
        {
            // With the columns that were asked for, and with the zoom that was.
            var fits = new List<string>();
            if (columnCount != null && Largest(zoom, columnCount) is { } smaller) fits.Add($"--columns {columnCount} --zoom {smaller}");
            if ((zoomText != null && Fits(zoom, null) ? zoom : Largest(zoomText == null ? DefaultZoom : zoom, null)) is { } best) fits.Add($"--columns {Layout(best, null).Columns} --zoom {best}");
            throw new CliError($"the picture would be {sheetWidth}x{sheetHeight} at zoom {zoom}{(columnCount != null ? $" with {columns} columns" : "")}, over the limit of {MaxSide}x{MaxSide}; "
                + (fits.Count > 0 ? $"what fits: {string.Join(", or ", fits.Distinct())}" : $"each view is {width}x{height} pixels, so show a smaller box or fewer views"));
        }

        var sheet = new Sheet((int)sheetWidth, (int)sheetHeight);
        var titleHeight = TitleHeight(zoom);
        for (var i = 0; i < views.Length; i++)
        {
            var viewLeft = Gap + i % columns * ((int)CellWidth(zoom) + Gap);
            var viewTop = Gap + i / columns * (titleHeight + (int)height * zoom + Gap);
            foreach (var (line, number) in Lines(views[i].Title, zoom).Select((l, n) => (l, n))) sheet.Write(line, viewLeft, viewTop + number * LineHeight, TextScale);
            viewTop += titleHeight;
            if (views[i].Layers.Length == 0) continue;
            sheet.Checkerboard(viewLeft, viewTop, (int)width * zoom, (int)height * zoom);
            foreach (var layer in views[i].Ghost?.Layers ?? []) Paint(layer, GhostOpacity);
            foreach (var layer in views[i].Layers) Paint(layer, 1);

            void Paint(Layer layer, double opacity)
            {
                for (var y = 0; y < layer.Box.Height; y++)
                    for (var x = 0; x < layer.Box.Width; x++)
                    {
                        // Only empty pixels are outside.
                        if (layer.Picture.Image.At(layer.Box.Left + x, layer.Box.Top + y)[3] == 0) continue;
                        byte[] pixel = [.. layer.Picture.Image.At(layer.Box.Left + x, layer.Box.Top + y)];
                        pixel[3] = (byte)(pixel[3] * opacity);
                        sheet.Blend(viewLeft + (layer.X - left + x) * zoom, viewTop + (layer.Y - top + y) * zoom, zoom, pixel);
                    }
            }
        }
        sheet.Image.Write(output);
        return $$"""{"width":{{sheetWidth}},"height":{{sheetHeight}},"zoom":{{zoom}},"area":"{{left}},{{top}},{{width}},{{height}}"}""";

        long CellWidth(int z) => Math.Max(width * z, Math.Min(TitleCharacters * PixelFont.Advance - 1, views.Max(v => PixelFont.Width(v.Title))) * TextScale);
        int TitleHeight(int z) => views.Max(v => Lines(v.Title, z).Count) * LineHeight;
        List<string> Lines(string title, int z) => Wrap(title, (int)Math.Min(title.Length, (CellWidth(z) / TextScale + 1) / PixelFont.Advance));
        (int Columns, long Width, long Height) Layout(int z, int? columns) => Sheet.Arrange(views.Length, CellWidth(z), TitleHeight(z) + height * z, Gap, group, columns);
        bool Fits(int z, int? columns) => Layout(z, columns) is var l && Math.Max(l.Width, l.Height) <= MaxSide;
        int? Largest(int most, int? columns) => Enumerable.Range(1, Math.Min(most, MaxSide)).Reverse().Where(z => Fits(z, columns)).Select(z => (int?)z).FirstOrDefault();
    }

    /// <summary>A title in lines of at most this many characters, broken at spaces where it can be.</summary>
    static List<string> Wrap(string title, int most)
    {
        var lines = new List<string>();
        while (title.Length > most)
        {
            var space = title.LastIndexOf(' ', most);
            var end = space > 0 ? space : most;
            lines.Add(title[..end]);
            title = title[end..].TrimStart();
        }
        lines.Add(title);
        return lines;
    }

    /// <summary>A row for each frame, with a view of it for each file.</summary>
    static View[] Table((string File, (Frame Frame, View View)[] Frames)[] columns)
    {
        var names = columns.Select(c => Path.GetFileNameWithoutExtension(c.File)).ToArray();
        if (names.Distinct().Count() < names.Length) names = [.. columns.Select(c => Path.GetFileName(c.File))];
        return [.. columns.SelectMany(c => c.Frames).Select(f => f.Frame).DistinctBy(f => f.Name).SelectMany(first => columns.Select((c, i) =>
        {
            var (frame, view) = Array.Find(c.Frames, f => f.Frame.Name == first.Name);
            if (view == null) return new View($"no {first.Name} in {names[i]}", []);
            // A box that got bigger for a drawing has another offset, so the art is where the game shows it next to the first one.
            var (x, y) = ((int)Math.Floor(frame.Corner.X - first.Corner.X), (int)Math.Floor(frame.Corner.Y - first.Corner.Y));
            return view with { Title = $"{first.Name} {names[i]}{view.Title}", Layers = [.. view.Layers.Select(l => l with { X = l.X + x, Y = l.Y + y })], Height = first.Size.Height };
        }))];
    }

    /// <summary>One view for each frame, with the drawing of a .frames file on it. Its title is only what comes after the names.</summary>
    static IEnumerable<(Frame Frame, View View)> NamedViews(string text, ReadFiles files) => !FrameList.IsFrameList(text)
        ? Frame.Find(text, files).Select(f => (f, new View(Flipped(f), InGame(f, [new(f.Picture, 0, 0)]), Group: Motion(f))))
        : FrameList.Load(text, files).Frames.Select(e => (e.Frame, new View(Flipped(e.Frame), InGame(e.Frame, Drawn(e)), Group: Motion(e.Frame))));

    /// <summary>One view for each frame, or for a .frames file two: the frame, and the frame with its drawing.</summary>
    static IEnumerable<View> FrameViews(string text, ReadFiles files) => !FrameList.IsFrameList(text)
        ? Frame.Find(text, files).Select(f => new View(f.Label + Flipped(f), InGame(f, [new(f.Picture, 0, 0)]), Group: Motion(f)))
        : FrameList.Load(text, files).Frames.SelectMany(e => new View[]
        {
            new($"{e.Label} before{Flipped(e.Frame)}", InGame(e.Frame, [new(e.Frame.Picture, 0, 0)])),
            new(e.Entries is [var one] ? $"after, at {one.X},{one.Y}" : $"after, {e.Entries.Length} drawings",
                InGame(e.Frame, Drawn(e)), Height: e.Frame.Size.Height, Group: Motion(e.Frame)),
        });

    static Layer[] Drawn(FrameList.DrawnFrame e) => [.. e.Entries.SelectMany(d => Part(d, d.Drawing.Back)), new(e.Frame.Picture, 0, 0), .. e.Entries.SelectMany(d => Part(d, d.Drawing.Front))];

    /// <summary>A frame, and what is drawn on it, turned the way the game shows it. The diagonal flip comes first.</summary>
    static Layer[] InGame(Frame frame, Layer[] layers)
    {
        if (!frame.IsFlipped) return layers;
        var (width, height) = frame.Size;
        return [.. layers.Select(l =>
        {
            var (x, y, image) = (l.X, l.Y, l.Picture.Image.Part(l.Box));
            if (frame.FlipDiagonal) (x, y, image) = (y, x, image.Mapped(image.Height, image.Width, (i, j) => (j, i)));
            if (frame.FlipHorizontal) (x, image) = (width - x - image.Width, image.Mapped(image.Width, image.Height, (i, j) => (image.Width - 1 - i, j)));
            if (frame.FlipVertical) (y, image) = (height - y - image.Height, image.Mapped(image.Width, image.Height, (i, j) => (i, image.Height - 1 - j)));
            return new Layer(l.Picture with { Image = image, Box = image.Whole }, x, y);
        })];
    }

    /// <summary>Only what is visible of the drawing, so that its empty parts don't make every view bigger.</summary>
    static Layer[] Part(FrameList.Entry entry, Image? image) => image == null ? [] : [new(entry.Drawing.Picture with { Image = image, Box = entry.Shown }, entry.Visible.Left, entry.Visible.Top)];

    /// <summary>The chain a frame is in. Boxes of pictures are one motion together.</summary>
    static string Motion(Frame frame) => frame.Name.LastIndexOf('/') is >= 0 and var slash ? $"{frame.Source}#{frame.Name[..slash]}" : "";

    /// <summary>The title says it, because positions and edits are for the picture as it is on the sheet.</summary>
    static string Flipped(Frame frame) => frame.FlipDiagonal ? ", turned" : (frame.FlipHorizontal ? ", mirrored" : "") + (frame.FlipVertical ? ", upside down" : "");

    static View ParseView(string text, ReadFiles files)
    {
        var equals = text.IndexOf('=');
        var title = equals < 0 ? "" : text[..equals].Trim();
        if (title == "") throw new CliError($"expected --view \"<title>=<image>\": {text}");
        var images = text[(equals + 1)..].Split(" + ");
        return new(title, [.. images.Select(l => ParseLayer(l.Trim(), files))], images[0].LastIndexOf('@') is >= 0 and var at && at >= Picture.FileEnd(images[0]));
    }

    /// <summary>A file, then a layer of it as "#name", the box to show as ":x,y,w,h" and where that goes as "@x,y", all optional.</summary>
    static Layer ParseLayer(string text, ReadFiles files)
    {
        var end = Picture.FileEnd(text);
        if (end < 0) throw new CliError($"expected a .png, {Sprite.Extension}, {SpriteSheet.Extension}, .achj or .achx file: \"{text}\"");
        var at = text.IndexOf('@', end);
        var (x, y) = at < 0 ? (0, 0) : Box.ParsePoint(text[(at + 1)..]);
        var picture = Picture.Read(at < 0 ? text : text[..at], files: files, all: true);
        return new(picture, x + picture.Box.Left - picture.Anchor.X, y + picture.Box.Top - picture.Anchor.Y);
    }
}
