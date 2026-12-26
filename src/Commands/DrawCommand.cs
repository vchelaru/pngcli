namespace PngCli.Commands;

static class DrawCommand
{
    public static string Run(string[] argv)
    {
        var cells = argv.Contains("--cells");
        var args = new Arguments("draw", argv, 2, "ops texture columns gap", output: 1, more: cells, flags: "cells new-boxes one-texture");
        var (ops, texture) = (args.Get("ops"), args.Get("texture"));
        if (cells && ops != null) throw new CliError("give --cells for a new PNG with only the frames, or --ops to put them into their sheet, not both");
        if (ops == null && (texture != null || args.Has("new-boxes") || args.Has("one-texture"))) throw new CliError("--texture, --new-boxes and --one-texture are only for --ops");
        if (!cells && args.Get("columns") != null) throw new CliError("--columns is only for --cells");
        if (!cells && ops == null && args.Get("gap") != null) throw new CliError("--gap is only for --cells and --ops");
        int? gap = args.Get("gap") is { } gapText ? Box.ParsePixels("gap", gapText, 0, 256) : null;
        var (file, output) = (args.Positional[0], args.Positional[^1]);
        if (cells)
            return DrawCells([.. args.Positional.SkipLast(1)], output, args.Get("columns") is { } columns ? Box.ParsePixels("columns", columns, 1, Image.MaxSide) : null,
                gap ?? 0);
        if (!File.Exists(file)) throw new CliError($"file not found: {file}");
        if (ops != null && FrameList.IsFrameList(file)) return DrawIntoSheet(file, output, ops, texture, args.Has("new-boxes"), gap ?? 1, args.Has("one-texture"));
        if (FrameList.IsFrameList(file)) return DrawFrames(FrameList.Load(file, new()).Frames, output);
        if (ops != null) throw new CliError($"--ops is for a {FrameList.Extension} file");
        if (Image.IsPng(File.ReadAllBytes(file))) throw new CliError($"{file} is a PNG; draw takes a sprite, a sheet or a grid, such as the output of \"pngcli pixels\"");
        Image.CheckOutput(output);
        var image = Sprite.IsSprite(file) || SpriteSheet.IsSheet(file) ? Image.Read(file) : Grid.Parse(File.ReadAllText(file), file);
        image.Write(output);
        return Size(image);
    }

    static string Size(Image image) => $$"""{"width":{{image.Width}},"height":{{image.Height}}}""";

    static string DrawIntoSheet(string file, string output, string opsFile, string? texture, bool newBoxes, int gap, bool oneTexture)
    {
        var files = new ReadFiles();
        var entries = FrameList.Load(file, files).Frames;
        Image.CheckOutput(output, Inputs(entries));
        if (!opsFile.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) throw new CliError($"--ops must be a .json file: {opsFile}");
        if (Path.GetDirectoryName(Path.GetFullPath(opsFile)) is var folder && !Directory.Exists(folder)) throw new CliError($"folder not found: {folder}");
        var update = new SheetUpdate(file, entries, files, newBoxes, gap, oneTexture);
        update.Image.Write(output);
        File.WriteAllText(opsFile, update.Operations(texture ?? output));
        return update.Report(opsFile, texture ?? output);
    }

    static string[] Inputs(IEnumerable<FrameList.DrawnFrame> frames) => [.. frames.SelectMany(f => f.Entries).SelectMany(e => new[] { e.Frame.Picture.File, e.Drawing.Picture.File })];

    static string DrawFrames(List<FrameList.DrawnFrame> entries, string output)
    {
        Image.CheckOutput(output, Inputs(entries));

        var source = entries[0].Frame.Picture;
        if (entries.Find(e => e.Frame.Picture.File != source.File) is { } far)
            throw new CliError($"line {far.Line}: {far.Frame.Name} is in {far.Frame.Picture.File}, and {entries[0].Frame.Name} in {source.File}; add --cells to put frames of several images on a new one");
        var sheet = source.Image.Part(source.Image.Whole);
        var drawn = new List<FrameList.DrawnFrame>();
        foreach (var entry in entries)
        {
            var (frame, visible) = (entry.Frame.Picture.Box, entry.Visible);
            var outside = new[] { ("left", -visible.Left), ("top", -visible.Top), ("right", visible.Right - frame.Width), ("bottom", visible.Bottom - frame.Height) }.Where(s => s.Item2 > 0).ToArray();
            if (outside.Length > 0)
                throw new CliError($"line {entry.Line}: the drawing sticks out of {entry.Frame.Name} ({string.Join(", ", outside.Select(s => $"{s.Item2} {s.Item1}"))}), where the sheet has other art; add --ops <ops.json> to give the frames free spots on the sheet, or --cells to put them on a new PNG");
            if (drawn.Find(d => d.Frame.Picture.Box.Overlaps(frame)) is { } other)
            {
                // An animation can show the same art twice.
                if (other.Frame.Picture.Box == frame && other.Look == entry.Look) continue;
                throw new CliError($"line {entry.Line}: {entry.Frame.Name} shares pixels of the sheet with {other.Frame.Name}, on line {other.Line}, but has the drawing in another place; make the lines the same, or add --ops <ops.json> or --cells to give each its own pixels");
            }
            entry.Paint(sheet, frame.Left, frame.Top);
            drawn.Add(entry);
        }
        sheet.Write(output);
        return Size(sheet);
    }

    /// <summary>Puts frames or images side by side, in equal cells that also hold the whole drawing. Smaller ones stand in the middle at the bottom.</summary>
    static string DrawCells(string[] files, string output, int? columnCount, int gap)
    {
        var read = new ReadFiles();
        var cells = files.SelectMany(f => FrameList.IsFrameList(f)
            ? FrameList.Load(f, read).Frames.Select(e => (e.Label, e.Frame.Picture, Drawing: (FrameList.DrawnFrame?)e))
            : Frame.Find(f, read).Select(f => (f.Label, f.Picture, Drawing: (FrameList.DrawnFrame?)null)))
            .Select(c => (c.Label, c.Picture, c.Drawing, X: -(c.Picture.Box.Width / 2), Y: -c.Picture.Box.Height)).ToArray();
        Image.CheckOutput(output, [.. cells.Select(c => c.Picture.File), .. Inputs(cells.Select(c => c.Drawing).OfType<FrameList.DrawnFrame>())]);

        // Counted from the middle of the bottom of each frame.
        var boxes = cells.SelectMany(c => new[] { c.Picture.Box with { Left = c.X, Top = c.Y }, c.Drawing?.Visible is { } v ? v with { Left = c.X + v.Left, Top = c.Y + v.Top } : c.Picture.Box with { Left = c.X, Top = c.Y } }).ToArray();
        var (left, top) = (boxes.Min(b => b.Left), boxes.Min(b => b.Top));
        var (width, height) = (boxes.Max(b => b.Right) - left, boxes.Max(b => b.Bottom) - top);
        var (columns, sheetWidth, sheetHeight) = Sheet.Arrange(cells.Length, width, height, gap, columns: columnCount);
        if (Math.Max(sheetWidth, sheetHeight) > Image.MaxSide) throw new CliError($"the picture would be {sheetWidth}x{sheetHeight}, over the limit of {Image.MaxSide} a side; draw fewer at once{(columnCount != null ? " or change --columns" : "")}");
        var sheet = new Image((int)sheetWidth, (int)sheetHeight);
        var isSame = cells.All(c => (c.X, c.Y) == (cells[0].X, cells[0].Y));
        var lines = new List<string>();
        if (isSame) lines.Add($"frame corner at {cells[0].X - left},{cells[0].Y - top} of each box");
        for (var i = 0; i < cells.Length; i++)
        {
            var (label, picture, drawing, x, y) = cells[i];
            var cell = new Box(gap + i % columns * (width + gap), gap + i / columns * (height + gap), width, height);
            picture.Image.Part(picture.Box).CopyTo(sheet, cell.Left - left + x, cell.Top - top + y);
            drawing?.Paint(sheet, cell.Left - left + x, cell.Top - top + y);
            lines.Add($"{label} {cell}{(isSame ? "" : $", frame corner at {x - left},{y - top}")}");
        }
        sheet.Write(output);
        return string.Join('\n', lines);
    }
}
