namespace PngCli.Commands;

static class RepaintCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("repaint", argv, 3, "on", output: 0, more: true, flags: "mirrored");
        var (output, example) = (args.Positional[0], args.Positional[1]);
        if (!FrameList.IsFrameList(output)) throw new CliError($"the first argument must be a {FrameList.Extension} file to make or add to: {output}");
        var files = new ReadFiles();
        var frames = args.Positional.Skip(2).SelectMany(f => Frame.Find(f, files)).ToArray();
        if (args.Has("mirrored")) frames = Frame.WithMirrored(frames, files);
        var on = args.Get("on") is not { } onText ? frames[0]
            : Frame.Find(onText, files) is [var one] ? one : throw new CliError($"--on takes the one frame that {example} is a copy of: {onText}");
        var change = new ColorChange(on.Picture, Picture.Read(example, files: files), example);

        // The layers go in a sprite with the same name, where each can be corrected.
        var spriteFile = Path.ChangeExtension(output, Sprite.Extension);
        var list = File.Exists(output) ? FrameList.Load(output, files) : null;
        if (list == null) SpriteCommand.CheckNew(output);
        if (!File.Exists(spriteFile)) SpriteCommand.CheckNew(spriteFile);
        else if (list == null) throw new CliError($"{spriteFile} already exists, and would get the new colors; delete it or use another name for {output}");
        var size = Box.Around(frames.Select(f => new Box(0, 0, f.Picture.Box.Width, f.Picture.Box.Height)));
        var sprite = File.Exists(spriteFile) ? Sprite.Load(spriteFile) : Sprite.Parse(Sprite.Create(new(size.Width, size.Height), size), spriteFile);

        var done = (list?.Entries ?? []).Where(e => Path.GetFullPath(e.Drawing.Picture.File) == Path.GetFullPath(spriteFile)).Select(e => (e.Frame, Drawing: list!.TextOf(e.Drawing))).ToList();
        var (lines, placed) = (new List<string>(), new List<(string Drawing, Frame Frame)>());
        foreach (var frame in frames.DistinctBy(f => (Path.GetFullPath(f.Source), f.Name)))
        {
            if (done.Exists(d => d.Frame.IsSame(frame)))
            {
                lines.Add($"{frame.Label} already is in {output}, and stays as it is");
                continue;
            }
            if (done.Find(d => d.Frame.LooksLike(frame)) is { Frame: not null } same)
            {
                lines.Add($"{frame.Label} - the same picture as {same.Frame.Label}");
                placed.Add((same.Drawing, frame));
                done.Add((frame, same.Drawing));
                continue;
            }
            var (pixels, unsure) = change.Find(frame.Picture);
            var (painted, left) = (unsure.Where(pixels.ContainsKey).ToArray(), unsure.Where(p => !pixels.ContainsKey(p)).ToArray());
            lines.Add($"{frame.Label} - {pixels.Count} pixels recolored" + (unsure.Count == 0 ? ", sure"
                : $", NOT SURE of {unsure.Count}:{(painted.Length > 0 ? $" recolored {Boxes(painted)}" : "")}{(left.Length > 0 ? $"{(painted.Length > 0 ? ";" : "")} left as they were {Boxes(left)}" : "")}")
                + string.Concat(change.Unknown(frame.Picture).Select(c => $"; {Grid.Hex(c.Key)} is not in {on.Label}, and stays as it is at {Boxes([.. c])}")));
            if (pixels.Count == 0) continue;

            var image = new Image(frame.Picture.Box.Width, frame.Picture.Box.Height);
            foreach (var ((x, y), color) in pixels)
                for (var c = 0; c < 4; c++) image.At(x, y)[c] = (byte)(color >> 24 - 8 * c);
            var name = string.Concat(frame.Label.Select(c => char.IsWhiteSpace(c) || c is ':' or '#' ? '-' : c));
            sprite = sprite.With(sprite.WithLayer(name, image, image.Whole, 0, 0), spriteFile);
            placed.Add(($"{spriteFile}#{name}", frame));
            done.Add((frame, $"{spriteFile}#{name}"));
        }

        File.WriteAllText(spriteFile, sprite.Text);
        foreach (var layer in placed.GroupBy(p => p.Drawing)) FrameList.Append(output, layer.Key, layer.Select(p => (p.Frame, 0, 0, false)));
        if (lines.Exists(l => l.Contains("NOT SURE") || l.Contains("is not in")))
            lines.Add($"To correct a place, fill its box in the frame's layer: pngcli fill {spriteFile}#<frame>:x,y,w,h --color <the new color, or \".\" for the old one>");
        return string.Join('\n', lines);
    }

    /// <summary>Pixels as boxes, those next to each other in a row together.</summary>
    static string Boxes((int X, int Y)[] pixels)
    {
        var boxes = new List<Box>();
        foreach (var (x, y) in pixels)
            if (boxes.Count > 0 && boxes[^1] is var last && last.Top == y && last.Right == x) boxes[^1] = last with { Width = last.Width + 1 };
            else boxes.Add(new(x, y, 1, 1));
        const int most = 12;
        return string.Join(' ', boxes.Take(most)) + (boxes.Count > most ? $" and {boxes.Count - most} more places" : "");
    }
}
