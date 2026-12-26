using System.Globalization;

namespace PngCli.Commands;

static class PreviewCommand
{
    /// <summary>Longest side of a picture. A bigger one gets shrunk when it is looked at, and pixels blur or vanish.</summary>
    public const int MaxSide = 2000;
    public const int DefaultZoom = 10, TextScale = 2, LineHeight = (PixelFont.Height + 1) * TextScale;
    const int Gap = 16;
    /// <summary>What a column is at least wide enough for. Longer titles go on in the next line.</summary>
    public const int TitleCharacters = 12;
    const double GhostOpacity = 0.4;
    /// <summary>In a table, between the cells and between the parts it is split into.</summary>
    const int CellGap = 8, PartGap = 32;
    /// <summary>A --view that ends the row.</summary>
    const string NewRow = "new-row";
    const string NoFrame = "no frame";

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
        int? columns = args.Get("columns") is { } given ? Box.ParsePixels("columns", given, 1, 1000) : null;
        var views = InRows([.. args.All("view")], files, ref columns);
        if (views.Length > 0 && args.All("frames").Any()) throw new CliError("give --view or --frames, not both");
        // Frames of several files are for comparing them, so each file or name is a column. Boxes of pictures have no names to put in a row.
        var columnsOfFrames = Columns(args.All("frames"));
        var isTable = columnsOfFrames.Length > 1 || columnsOfFrames.Any(c => c.HasName);
        if (isTable && args.All("frames").Any(f => SourceOf(f) == ""))
        {
            if (columnsOfFrames.Any(c => c.HasName)) throw new CliError("a name in --frames is for a column with frames of an animation or a .frames file; for boxes of a picture, use --view \"<title>=<image>\"");
            isTable = false;
        }
        if (isTable) return WriteTable(Output(), columnsOfFrames, args, files);
        View[] frames = [.. args.All("frames").SelectMany(f => FrameViews(f, files))];
        if (frames.Length > 0) views = frames;
        if (!views.Any(v => v != null)) throw new CliError("nothing to show; give at least one --view \"<title>=<image>\", or --frames");
        Image.CheckOutput(Output(), [.. views.SelectMany(v => v?.Layers ?? []).Select(l => l.Picture.File)]);
        var pairs = args.All("frames").Any(IsPairs);
        if (pairs && !args.All("frames").All(IsPairs)) throw new CliError($"give {FrameList.Extension} files or frames to --frames, not both in one picture");
        if (pairs && columns % 2 == 1) throw new CliError($"--columns must be even for a {FrameList.Extension} file, because each frame is shown before and after its drawing, side by side: {columns}");
        var group = pairs ? 2 : 1;
        if (args.Has("onion"))
        {
            // Of a pair, only the picture with the drawing gets one, and it is the one of the pair before.
            View?[] plain = [.. views];
            for (var i = group; i < views.Length; i++)
                if (plain[i] is { } view && (!pairs || i % 2 == 1) && (pairs ? plain[i - group] : plain[..i].LastOrDefault(v => v != null)) is { } before && before.Group == view.Group) views[i] = view with { Ghost = before };
            if (!views.Any(v => v?.Ghost != null)) throw NoOnion();
        }
        return Write(Output(), views, args.Get("zoom"), group, columns, crops: frames.Length > 0, hasRows: args.All("view").Contains(NewRow));

        // A file with only points shows each frame once.
        bool IsPairs(string text) => FrameList.IsFrameList(text) && FrameList.Load(text, files, withPoints: true).Frames.Count > 0;
        string Output() => args.Positional[0];
    }

    /// <summary>What --view was given, with null for each cell to leave empty: the ones asked for, and those up to the end of a row that was ended early.</summary>
    /// <param name="columns">Left out, and with rows that were ended, it becomes the length of the longest.</param>
    static View?[] InRows(string[] given, ReadFiles files, ref int? columns)
    {
        if (given.Contains(NewRow) && columns == null)
        {
            var (longest, length) = (1, 0);
            foreach (var view in given) longest = Math.Max(longest, length = view == NewRow ? 0 : length + 1);
            columns = longest;
        }
        var views = new List<View?>();
        foreach (var view in given)
            if (view == NewRow) while (views.Count % columns!.Value != 0) views.Add(null);
            else views.Add(view == "empty" ? null : ParseView(view, files));
        return [.. views];
    }

    static CliError NoOnion() => new("--onion shows the view before faintly behind each view, and needs two views or two frames of one animation chain");

    /// <summary>The file that frames are from, or nothing for a picture.</summary>
    static string SourceOf(string frames) => SplitName(frames).Frames is var text && FrameList.IsFrameList(text) ? Path.GetFullPath(text) : Animation.FileEnd(text) is >= 0 and var end ? Path.GetFullPath(text[..end]) : "";

    /// <summary>The name of a column, as in "Before=hero.achx#Walk*", and what comes after it.</summary>
    static (string? Name, string Frames) SplitName(string text)
    {
        var file = Animation.FileEnd(text) is >= 0 and var end ? text[..end] : text;
        // A path can have the sign in it too.
        if (file.IndexOf('=') is not (>= 0 and var equals) || File.Exists(file)) return (null, text);
        return text[..equals].Trim() is { Length: > 0 } name ? (name, text[(equals + 1)..].Trim()) : throw new CliError($"expected --frames \"<name>=<frames>\": {text}");
    }

    /// <summary>What was given to --frames, by column: the same name, or without one the same file. A file that has one name elsewhere belongs there.</summary>
    static (string Name, bool HasName, string[] Frames)[] Columns(IEnumerable<string> given)
    {
        var parts = given.Select(f => (SplitName(f).Name, SplitName(f).Frames, Source: SourceOf(f).ToUpperInvariant())).ToArray();
        var columns = parts.Select(p => (Name: p.Name ?? NameOf(p.Source), p.Frames, p.Source)).GroupBy(p => (p.Name, Source: p.Name == null ? p.Source : ""))
            .Select(g => (g.Key.Name, Frames: g.Select(p => p.Frames).ToArray())).ToArray();
        string[] files = [.. columns.Where(c => c.Name == null).Select(c => SourceOf(c.Frames[0]))];
        var isShort = files.Select(Path.GetFileNameWithoutExtension).Distinct().Count() == files.Length;
        string? NameOf(string source) => parts.Where(p => p.Source == source && p.Name != null).Select(p => p.Name).Distinct().ToArray() is [var only] ? only : null;
        return [.. columns.Select(c => (c.Name ?? (isShort ? Path.GetFileNameWithoutExtension(SourceOf(c.Frames[0])) : Path.GetFileName(SourceOf(c.Frames[0]))), c.Name != null, c.Frames))];
    }

    /// <summary>A picture with a column for each file and a row for each frame, with every title only once. When it is long, it goes on in a second part next to the first.</summary>
    static string WriteTable(string output, (string Name, bool HasName, string[] Frames)[] given, Arguments args, ReadFiles files)
    {
        var columns = given.Select(c => (c.Name, Frames: c.Frames.SelectMany(f => NamedViews(f, files)).DistinctBy(v => v.Frame.Name).ToArray())).ToArray();
        foreach (var (name, frames) in given.Select(c => (c.Name, c.Frames.SelectMany(f => NamedViews(f, files)).Select(v => v.Frame).ToArray())))
            if (frames.GroupBy(f => f.Name).FirstOrDefault(g => g.DistinctBy(f => Path.GetFullPath(f.Source).ToUpperInvariant()).Count() > 1) is { } twice)
                throw new CliError($"column \"{name}\" has {twice.Key} from {string.Join(" and ", twice.Select(f => f.Source).Distinct())}; give each file a name of its own");
        var (count, rows) = (columns.Length, Rows(columns));
        Image.CheckOutput(output, [.. rows.SelectMany(r => r.Cells).SelectMany(v => v?.Layers ?? []).Select(l => l.Picture.File)]);
        if (args.Has("onion"))
        {
            for (var row = rows.Length - 1; row > 0; row--)
                for (var i = 0; i < count; i++)
                    if (rows[row].Cells[i] is { } view && rows[row - 1].Cells[i] is { } before && before.Group == view.Group) rows[row].Cells[i] = view with { Ghost = before };
            if (!rows.Any(r => r.Cells.Any(v => v?.Ghost != null))) throw NoOnion();
        }
        int? parts = args.Get("columns") is not { } text ? null : Box.ParsePixels("columns", text, 1, 1000) is var wanted && wanted % count == 0 ? Math.Min(wanted / count, rows.Length)
            : throw new CliError($"--columns must be a multiple of {count}, because each frame is shown in {count} columns, side by side: {wanted}");

        // Views are lined up all at once, so that the area is the same for every cell.
        var (views, area) = LineUp([.. rows.SelectMany(r => r.Cells).OfType<View>()], crops: true);
        var shown = new Queue<View>(views);
        var cells = rows.Select(r => r.Cells.Select(c => c == null ? null : shown.Dequeue()).ToArray()).ToArray();
        var hasGap = cells.Any(r => r.Contains(null));

        var asIs = args.Get("zoom") is { } zoomText ? ParseZoom(zoomText) : (int?)null;
        var most = asIs ?? DefaultZoom;
        var zoom = asIs ?? Largest(DefaultZoom, parts) ?? 1;
        var split = parts ?? Parts(zoom) ?? 1;
        var (width, height) = Size(zoom, split);
        if (Math.Max(width, height) > MaxSide)
        {
            var fits = new List<string>();
            if (parts is { } asked && Largest(most, asked) is { } smaller) fits.Add($"--columns {asked * count} --zoom {smaller}");
            if (Largest(most, null) is { } best) fits.Add($"--columns {Parts(best) * count} --zoom {best}");
            throw TooLarge(width, height, zoom, parts * count, fits, (area.Width, area.Height));
        }

        var sheet = new Sheet((int)width, (int)height);
        var perPart = (rows.Length + split - 1) / split;
        for (var i = 0; i < rows.Length; i++)
        {
            var left = Gap + i / perPart * (int)(PartWidth(zoom) + PartGap);
            var top = Gap + HeaderHeight(zoom) + i % perPart * (RowHeight(zoom) + CellGap);
            var title = Wrap(rows[i].Title, TitleCharacters);
            WriteLines(sheet, title, left, (int)top + (RowHeight(zoom) - title.Count * LineHeight) / 2);
            left += RowTitleWidth() + CellGap;
            for (var column = 0; column < count; column++, left += (int)CellWidth(zoom) + CellGap)
            {
                if (i % perPart == 0) WriteLines(sheet, Lines(columns[column].Name, zoom), left, Gap);
                if (cells[i][column] is { } view) Show(sheet, view, left, (int)top, zoom, area);
                else WriteLines(sheet, [NoFrame], left, (int)top + (RowHeight(zoom) - LineHeight) / 2);
            }
        }
        sheet.Image.Write(output);
        return Printed(width, height, zoom, area);

        long CellWidth(int z) => Math.Max(area.Width * z, columns.Select(c => c.Name).Concat(hasGap ? [NoFrame] : []).Max(t => PixelFont.Width(t[..Math.Min(t.Length, TitleCharacters)])) * TextScale);
        List<string> Lines(string title, int z) => Wrap(title, (int)Math.Min(title.Length, (CellWidth(z) / TextScale + 1) / PixelFont.Advance));
        int HeaderHeight(int z) => columns.Max(c => Lines(c.Name, z).Count) * LineHeight;
        int RowTitleWidth() => rows.SelectMany(r => Wrap(r.Title, TitleCharacters)).Max(PixelFont.Width) * TextScale;
        int RowHeight(int z) => (int)Math.Max(area.Height * z, rows.Max(r => Wrap(r.Title, TitleCharacters).Count) * LineHeight);
        long PartWidth(int z) => RowTitleWidth() + count * (CellGap + CellWidth(z));
        (long Width, long Height) Size(int z, int p) => (2 * Gap + p * PartWidth(z) + (p - 1) * PartGap, 2 * Gap + HeaderHeight(z) + (rows.Length + p - 1) / p * (long)(RowHeight(z) + CellGap) - CellGap);
        bool Fits(int z, int p) => Size(z, p) is var s && Math.Max(s.Width, s.Height) <= MaxSide;
        int? Parts(int z) => Enumerable.Range(1, rows.Length).Where(p => Fits(z, p)).Select(p => (int?)p).FirstOrDefault();
        int? Largest(int from, int? p) => Enumerable.Range(1, Math.Min(from, MaxSide)).Reverse().Where(z => p is { } one ? Fits(z, one) : Parts(z) != null).Select(z => (int?)z).FirstOrDefault();
    }

    public static int ParseZoom(string text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var given) && given > 0 ? given : throw new CliError($"--zoom must be a whole number above 0: {text}");

    static string Printed(long width, long height, int zoom, Box area) => $$"""{"width":{{width}},"height":{{height}},"zoom":{{zoom}},"area":"{{area}}"}""";

    /// <param name="fits">The options that make it small enough, or none when nothing does.</param>
    static CliError TooLarge(long width, long height, int zoom, int? columns, List<string> fits, (long Width, long Height) area) =>
        new($"the picture would be {width}x{height} at zoom {zoom}{(columns != null ? $" with {columns} columns" : "")}, over the limit of {MaxSide}x{MaxSide}; "
            + (fits.Count > 0 ? $"what fits: {string.Join(", or ", fits.Distinct())}" : $"each view is {area.Width}x{area.Height} pixels, so show a smaller box or fewer views"));

    static void WriteLines(Sheet sheet, List<string> lines, int left, int top)
    {
        for (var i = 0; i < lines.Count; i++) sheet.Write(lines[i], left, top + i * LineHeight, TextScale);
    }

    /// <summary>Draws a view enlarged over the squares that show where it is transparent.</summary>
    static void Show(Sheet sheet, View view, int left, int top, int zoom, Box area)
    {
        sheet.Checkerboard(left, top, area.Width * zoom, area.Height * zoom);
        foreach (var layer in view.Ghost?.Layers ?? []) Paint(layer, GhostOpacity);
        foreach (var layer in view.Layers) Paint(layer, 1);

        void Paint(Layer layer, double opacity)
        {
            for (var y = 0; y < layer.Box.Height; y++)
                for (var x = 0; x < layer.Box.Width; x++)
                {
                    // Only empty pixels are outside.
                    if (layer.Picture.Image.At(layer.Box.Left + x, layer.Box.Top + y)[3] == 0) continue;
                    byte[] pixel = [.. layer.Picture.Image.At(layer.Box.Left + x, layer.Box.Top + y)];
                    pixel[3] = (byte)(pixel[3] * opacity);
                    sheet.Blend(left + (layer.X - area.Left + x) * zoom, top + (layer.Y - area.Top + y) * zoom, zoom, pixel);
                }
        }
    }

    /// <summary>Puts views on the same ground, and finds the area that all of them show, so that the same pixel is at the same place in each.</summary>
    /// <param name="crops">Whether to leave out what is empty in all of them, but for a margin of a pixel.</param>
    static (View[] Views, Box Area) LineUp(View[] views, bool crops)
    {
        // What stands on the ground does so in every view, also when one has more room above it.
        if (!views.Any(v => v.IsPlaced))
        {
            var floor = views.Max(v => v.Floor);
            views = [.. views.Select(v => Lower(v) with { Ghost = v.Ghost is { } ghost ? Lower(ghost) : null })];
            View Lower(View view) => view with { Layers = [.. view.Layers.Select(l => l with { Y = l.Y + floor - view.Floor })] };
        }
        var layers = views.SelectMany(v => v.Layers).ToArray();
        var (left, top) = (layers.Min(l => l.X), layers.Min(l => l.Y));
        var (right, bottom) = (layers.Max(l => (long)l.X + l.Box.Width), layers.Max(l => (long)l.Y + l.Box.Height));
        if (crops && layers.Select(l => l.Picture.Image.Visible(l.Box) is { } v ? v with { Left = l.X + v.Left - l.Box.Left, Top = l.Y + v.Top - l.Box.Top } : (Box?)null).OfType<Box>().ToArray() is { Length: > 0 } seen)
        {
            var used = Box.Around(seen);
            (right, bottom) = (Math.Min(right, used.Right + 1), Math.Min(bottom, used.Bottom + 1));
            (left, top) = (Math.Max(left, used.Left - 1), Math.Max(top, used.Top - 1));
        }
        if (Math.Max(right - left, bottom - top) > int.MaxValue) throw TooLarge(right - left, bottom - top, 1, null, [], (right - left, bottom - top));
        return (views, new(left, top, (int)(right - left), (int)(bottom - top)));
    }

    /// <param name="cells">What to show, with null for a cell to leave empty.</param>
    /// <param name="zoomText">The value of --zoom, or null for the most that fits.</param>
    /// <param name="group">How many views belong together and have to stay side by side.</param>
    /// <param name="crops">Whether to leave out what is empty in all of them, but for a margin of a pixel.</param>
    /// <param name="hasRows">Whether other columns would take apart rows that were ended early.</param>
    public static string Write(string output, View?[] cells, string? zoomText, int group = 1, int? columnCount = null, bool crops = false, bool hasRows = false)
    {
        var (views, area) = LineUp([.. cells.OfType<View>()], crops);
        long width = area.Width, height = area.Height;
        var zoom = zoomText is { } text ? ParseZoom(text) : Largest(DefaultZoom, columnCount) ?? 1;
        var (columns, sheetWidth, sheetHeight) = Layout(zoom, columnCount);
        if (Math.Max(sheetWidth, sheetHeight) > MaxSide)
        {
            // With the columns that were asked for, and with the zoom that was.
            var fits = new List<string>();
            if (columnCount != null && Largest(zoom, columnCount) is { } smaller) fits.Add($"--columns {columnCount} --zoom {smaller}");
            // Other columns would take apart the rows that leave cells empty.
            if (!hasRows && (zoomText != null && Fits(zoom, null) ? zoom : Largest(zoomText == null ? DefaultZoom : zoom, null)) is { } best) fits.Add($"--columns {Layout(best, null).Columns} --zoom {best}");
            throw TooLarge(sheetWidth, sheetHeight, zoom, columnCount != null ? columns : null, fits, (area.Width, area.Height));
        }

        var sheet = new Sheet((int)sheetWidth, (int)sheetHeight);
        var titleHeight = TitleHeight(zoom);
        var shown = new Queue<View>(views);
        for (var i = 0; i < cells.Length; i++)
        {
            if (cells[i] == null) continue;
            var view = shown.Dequeue();
            var viewLeft = Gap + i % columns * ((int)CellWidth(zoom) + Gap);
            var viewTop = Gap + i / columns * (titleHeight + (int)height * zoom + Gap);
            WriteLines(sheet, Lines(view.Title, zoom), viewLeft, viewTop);
            Show(sheet, view, viewLeft, viewTop + titleHeight, zoom, area);
        }
        sheet.Image.Write(output);
        return Printed(sheetWidth, sheetHeight, zoom, area);

        long CellWidth(int z) => Math.Max(width * z, Math.Min(TitleCharacters * PixelFont.Advance - 1, views.Max(v => PixelFont.Width(v.Title))) * TextScale);
        int TitleHeight(int z) => views.Max(v => Lines(v.Title, z).Count) * LineHeight;
        List<string> Lines(string title, int z) => Wrap(title, (int)Math.Min(title.Length, (CellWidth(z) / TextScale + 1) / PixelFont.Advance));
        (int Columns, long Width, long Height) Layout(int z, int? columns) => Sheet.Arrange(cells.Length, CellWidth(z), TitleHeight(z) + height * z, Gap, group, columns);
        bool Fits(int z, int? columns) => Layout(z, columns) is var l && Math.Max(l.Width, l.Height) <= MaxSide;
        int? Largest(int most, int? columns) => Enumerable.Range(1, Math.Min(most, MaxSide)).Reverse().Where(z => Fits(z, columns)).Select(z => (int?)z).FirstOrDefault();
    }

    /// <summary>A title in lines of at most this many characters, broken at spaces where it can be.</summary>
    public static List<string> Wrap(string title, int most)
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

    /// <summary>A row for each frame, with a view of it for each column that has it.</summary>
    static (string Title, View?[] Cells)[] Rows((string Name, (Frame Frame, View View)[] Frames)[] columns) =>
        [.. columns.SelectMany(c => c.Frames).Select(f => f.Frame).DistinctBy(f => f.Name).Select(first =>
        {
            var found = columns.Select(c => (c.Name, Shown: Array.Find(c.Frames, f => f.Frame.Name == first.Name))).ToArray();
            var flips = found.Where(f => f.Shown.View != null).GroupBy(f => f.Shown.View.Title).ToArray();
            return ($"{first.Name}{(flips is [var all] ? all.Key : string.Concat(flips.Where(f => f.Key != "").Select(f => $"{f.Key} in {string.Join(" and ", f.Select(c => c.Name))}")))}", found.Select(f => At(first, f.Shown)).ToArray());
        })];

    /// <summary>A box that got bigger for a drawing has another offset, so its art goes where the game shows it next to the first one.</summary>
    static View? At(Frame first, (Frame Frame, View View) shown)
    {
        if (shown.View is not { } view) return null;
        var (x, y) = ((int)Math.Floor(shown.Frame.Corner.X - first.Corner.X), (int)Math.Floor(shown.Frame.Corner.Y - first.Corner.Y));
        return view with { Layers = [.. view.Layers.Select(l => l with { X = l.X + x, Y = l.Y + y })], Height = first.Size.Height };
    }

    /// <summary>One view for each frame, with the drawing of a .frames file on it. Its title is only how the game turns it.</summary>
    static IEnumerable<(Frame Frame, View View)> NamedViews(string text, ReadFiles files) => !FrameList.IsFrameList(text)
        ? Frame.Find(text, files).Select(f => (f, new View(Flipped(f), InGame(f, [new(f.Picture, 0, 0)]), Group: Motion(f))))
        : FrameList.Load(text, files).Frames.Select(e => (e.Frame, new View(Flipped(e.Frame), InGame(e.Frame, Drawn(e)), Group: Motion(e.Frame))));

    /// <summary>One view for each frame, or for a .frames file two: the frame, and the frame with its drawing.</summary>
    static IEnumerable<View> FrameViews(string text, ReadFiles files)
    {
        if (!FrameList.IsFrameList(text)) return Frame.Find(text, files).Select(f => new View(f.Label + Flipped(f), InGame(f, [new(f.Picture, 0, 0)]), Group: Motion(f)));
        var list = FrameList.Load(text, files, withPoints: true);
        if (list.Frames.Count == 0) return list.Points.GroupBy(p => (Path.GetFullPath(p.Frame.Source).ToUpperInvariant(), p.Frame.Name)).Select(Pointed);
        return list.Frames.SelectMany(e => new View[]
        {
            new($"{e.Label} before{Flipped(e.Frame)}", InGame(e.Frame, [new(e.Frame.Picture, 0, 0)])),
            new(e.Entries is [var one] ? $"after, at {one.Place}" : $"after, {e.Entries.Length} drawings",
                InGame(e.Frame, Drawn(e)), Height: e.Frame.Size.Height, Group: Motion(e.Frame)),
        });
    }

    /// <summary>A frame with a dot for each of its points, for a file without drawings.</summary>
    static View Pointed(IEnumerable<FrameList.Entry> points)
    {
        var frame = points.First().Frame;
        return new($"{points.First().Label}{Flipped(frame)}: {string.Join(", ", points.Select(p => $"{p.Drawing.File} {p.Place}"))}",
            InGame(frame, [new(frame.Picture, 0, 0), .. points.SelectMany(p => Part(p, p.Drawing.Front))]), Height: frame.Size.Height, Group: Motion(frame));
    }

    static Layer[] Drawn(FrameList.DrawnFrame e) => [.. e.Entries.SelectMany(d => Part(d, d.Drawing.Back)), new(e.Frame.Picture, 0, 0), .. e.Entries.SelectMany(d => Part(d, d.Drawing.Front))];

    /// <summary>A frame, and what is drawn on it, turned the way the game shows it.</summary>
    static Layer[] InGame(Frame frame, Layer[] layers)
    {
        if (frame.Turn.IsNone) return layers;
        return [.. layers.Select(l =>
        {
            var image = frame.Turn.ToGame(l.Picture.Image.Part(l.Box));
            var place = frame.Turn.ToGame(l.Box with { Left = l.X, Top = l.Y }, frame.Picture.Box.Width, frame.Picture.Box.Height);
            return new Layer(l.Picture with { Image = image, Box = image.Whole }, place.Left, place.Top);
        })];
    }

    /// <summary>Only what is visible of the drawing, so that its empty parts don't make every view bigger.</summary>
    static Layer[] Part(FrameList.Entry entry, Image? image) => image == null ? [] : [new(entry.Drawing.Picture with { Image = image, Box = entry.Shown }, entry.Visible.Left, entry.Visible.Top)];

    /// <summary>The chain a frame is in. Boxes of pictures are one motion together.</summary>
    static string Motion(Frame frame) => frame.Name.LastIndexOf('/') is >= 0 and var slash ? $"{frame.Source}#{frame.Name[..slash]}" : "";

    /// <summary>The title says it, because positions and edits are for the picture as it is on the sheet.</summary>
    static string Flipped(Frame frame) => frame.Turn.IsNone ? "" : $", {frame.Turn.Title}";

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
