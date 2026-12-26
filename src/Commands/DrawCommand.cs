namespace PngCli.Commands;

static class DrawCommand
{
    public static string Run(string[] argv)
    {
        // The one option without a value, and only for a .frames file.
        var cells = argv.Contains("--cells");
        var args = new Arguments("draw", [.. argv.Where(a => a != "--cells")], 2, "ops texture", output: 1);
        var (ops, texture) = (args.Get("ops"), args.Get("texture"));
        if (cells && ops != null) throw new CliError("give --cells for a new PNG with only the frames, or --ops to put them into their sheet, not both");
        if (texture != null && ops == null) throw new CliError("--texture is only for --ops, whose operations it changes");
        var (file, output) = (args.Positional[0], args.Positional[1]);
        if (!File.Exists(file)) throw new CliError($"file not found: {file}");
        if (ops != null && FrameList.IsFrameList(file)) return DrawIntoSheet(file, output, ops, texture);
        if (FrameList.IsFrameList(file)) return DrawFrames(FrameList.Load(file, new()).Entries, output, cells);
        if (ops != null) throw new CliError($"--ops is for a {FrameList.Extension} file");
        if (cells) throw new CliError($"--cells is for a {FrameList.Extension} file");
        if (Image.IsPng(File.ReadAllBytes(file))) throw new CliError($"{file} is a PNG; draw takes a sprite, a sheet or a grid, such as the output of \"pngcli pixels\"");
        Image.CheckOutput(output);
        var image = Sprite.IsSprite(file) || SpriteSheet.IsSheet(file) ? Image.Read(file) : Grid.Parse(File.ReadAllText(file), file);
        image.Write(output);
        return Size(image);
    }

    static string Size(Image image) => $$"""{"width":{{image.Width}},"height":{{image.Height}}}""";

    static string DrawIntoSheet(string file, string output, string opsFile, string? texture)
    {
        var files = new ReadFiles();
        var entries = FrameList.Load(file, files).Entries;
        Image.CheckOutput(output, [.. entries.SelectMany(e => new[] { e.Frame.Picture.File, e.Drawing.File })]);
        if (!opsFile.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) throw new CliError($"--ops must be a .json file: {opsFile}");
        if (Path.GetDirectoryName(Path.GetFullPath(opsFile)) is var folder && !Directory.Exists(folder)) throw new CliError($"folder not found: {folder}");
        var update = new SheetUpdate(file, entries, files);
        update.Image.Write(output);
        File.WriteAllText(opsFile, update.Operations(texture ?? output));
        return update.Report(opsFile);
    }

    static string DrawFrames(List<FrameList.Entry> entries, string output, bool cells)
    {
        Image.CheckOutput(output, [.. entries.SelectMany(e => new[] { e.Frame.Picture.File, e.Drawing.File })]);
        if (cells) return DrawCells(entries, output);

        var source = entries[0].Frame.Picture;
        if (entries.Find(e => e.Frame.Picture.File != source.File) is { } far)
            throw new CliError($"line {far.Line}: {far.Frame.Name} is in {far.Frame.Picture.File}, and {entries[0].Frame.Name} in {source.File}; add --cells to put frames of several images on a new one");
        var sheet = source.Image.Part(source.Image.Whole);
        var drawn = new List<FrameList.Entry>();
        foreach (var entry in entries)
        {
            var (frame, visible) = (entry.Frame.Picture.Box, entry.Visible);
            var outside = new[] { ("left", -visible.Left), ("top", -visible.Top), ("right", visible.Right - frame.Width), ("bottom", visible.Bottom - frame.Height) }.Where(s => s.Item2 > 0).ToArray();
            if (outside.Length > 0)
                throw new CliError($"line {entry.Line}: the drawing sticks out of {entry.Frame.Name} ({string.Join(", ", outside.Select(s => $"{s.Item2} {s.Item1}"))}), where the sheet has other art; add --ops <ops.json> to give the frames free spots on the sheet, or --cells to put them on a new PNG");
            if (drawn.Find(d => d.Frame.Picture.Box.Overlaps(frame)) is { } other)
            {
                // An animation can show the same art twice.
                if (other.Frame.Picture.Box == frame && other.Visible == visible && other.DrawingText == entry.DrawingText) continue;
                throw new CliError($"line {entry.Line}: {entry.Frame.Name} shares pixels of the sheet with {other.Frame.Name}, on line {other.Line}, but has the drawing in another place; make the lines the same, or add --ops <ops.json> or --cells to give each its own pixels");
            }
            entry.Paint(sheet, frame.Left, frame.Top);
            drawn.Add(entry);
        }
        sheet.Write(output);
        return Size(sheet);
    }

    /// <summary>Puts the frames side by side, in equal cells that also hold the whole drawing.</summary>
    static string DrawCells(List<FrameList.Entry> entries, string output)
    {
        var (left, top) = (Math.Min(0, entries.Min(e => e.Visible.Left)), Math.Min(0, entries.Min(e => e.Visible.Top)));
        var (width, height) = (entries.Max(e => Math.Max(e.Frame.Picture.Box.Width, e.Visible.Right)) - left, entries.Max(e => Math.Max(e.Frame.Picture.Box.Height, e.Visible.Bottom)) - top);
        var (columns, sheetWidth, sheetHeight) = Sheet.Arrange(entries.Count, width, height, 0);
        if (Math.Max(sheetWidth, sheetHeight) > Image.MaxSide) throw new CliError($"the picture would be {sheetWidth}x{sheetHeight}, over the limit of {Image.MaxSide} a side; split the file");
        var sheet = new Image((int)sheetWidth, (int)sheetHeight);
        var lines = new List<string> { $"frame corner at {-left},{-top} of each box" };
        for (var i = 0; i < entries.Count; i++)
        {
            var cell = new Box(i % columns * width, i / columns * height, width, height);
            var picture = entries[i].Frame.Picture;
            picture.Image.Part(picture.Box).CopyTo(sheet, cell.Left - left, cell.Top - top);
            entries[i].Paint(sheet, cell.Left - left, cell.Top - top);
            lines.Add($"{entries[i].Frame.Name} {cell}");
        }
        sheet.Write(output);
        return string.Join('\n', lines);
    }
}
