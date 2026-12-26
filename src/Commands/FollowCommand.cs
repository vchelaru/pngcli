namespace PngCli.Commands;

static class FollowCommand
{
    /// <summary>
    /// The shares of the same art from which a frame is sure, and below which it shows something else. In real walk cycles, frames of the same direction
    /// have 100% of a head in common, and those of another one 49% to 58%, or up to 97% on a plain round head.
    /// </summary>
    const double Sure = 0.98, Other = 0.6;

    public static string Run(string[] argv)
    {
        var args = new Arguments("follow", argv, 3, "on at", output: 0, more: true);
        var (output, drawingText) = (args.Positional[0], args.Positional[1]);
        if (!FrameList.IsFrameList(output)) throw new CliError($"the first argument must be a {FrameList.Extension} file to make or add to: {output}");
        var files = new ReadFiles();
        var drawing = Picture.Read(drawingText, files: files);
        if (drawing.Image.Visible(drawing.Box) is not { } visible) throw new CliError($"nothing is visible in {drawingText}");
        var frames = args.Positional.Skip(2).SelectMany(f => Frame.Find(f, files)).ToArray();
        var entries = File.Exists(output) ? FrameList.Load(output, files).Entries : [];
        if (entries.Count == 0) SpriteCommand.CheckNew(output);

        var on = args.Get("on") is not { } onText ? frames[0]
            : Frame.Find(onText, files) is [var one] ? one : throw new CliError($"--on takes the one frame the drawing was made for: {onText}");
        // The file already says where the drawing goes in a frame that is in it.
        var known = entries.Find(e => e.Frame.IsSame(on));
        if (known != null && args.Get("at") != null) throw new CliError($"{on.Name} already is on line {known.Line} of {output}; change its place there, and leave out --at");
        var (left, top) = known != null ? (known.X, known.Y) : args.Get("at") is { } at ? Box.ParsePoint(at) : FindPlace(drawingText, drawing, on);
        var part = visible with { Left = visible.Left - drawing.Box.Left + left, Top = visible.Top - drawing.Box.Top + top };

        var placed = new List<(Frame Frame, int X, int Y)>();
        var (lines, others) = (new List<string>(), new List<string>());
        if (known == null) Add(on, left, top, "the frame it was drawn on");
        var done = new List<Frame> { on };
        foreach (var frame in frames)
        {
            if (done.Exists(frame.IsSame)) continue;
            done.Add(frame);
            if (entries.Find(e => e.Frame.IsSame(frame)) is { } entry)
            {
                lines.Add($"{frame.Name} already is on line {entry.Line}, and stays as it is");
                continue;
            }
            var match = Match.Find(on.Picture, part, frame.Picture);
            var (x, y, same) = (left + match.X, top + match.Y, $"{(int)(match.Same * 100)}% of the art around it is the same");
            if (match.Same < Other) others.Add($"{frame.Name} at {x},{y} - {same}");
            else Add(frame, x, y, match.Same >= Sure ? $"sure, {same}" : $"CHECK, {same}; the frame may show another direction or pose");
        }

        if (others.Count > 0)
        {
            others.Insert(0, $"NOT PLACED, because these frames show another direction or pose than {on.Name}, and need a drawing of their own:");
            others.Add($"Draw it for one of them, such as in a new layer, and run follow again with that drawing and --on that frame. Where the old drawing does fit, copy the line into {output}, up to the \" - \".");
            if (placed.Count == (known == null ? 1 : 0)) throw new CliError(string.Join('\n', others) + $"\nNothing was written.");
        }
        FrameList.Append(output, drawingText, placed);
        return string.Join('\n', lines.Concat(others));

        void Add(Frame frame, int x, int y, string why)
        {
            placed.Add((frame, x, y));
            lines.Add($"{frame.Name} at {x},{y} - {why}");
        }
    }

    /// <summary>Where the drawing's picture goes in the frame, found from a copy of the frame in another layer of its sprite.</summary>
    static (int X, int Y) FindPlace(string text, Picture drawing, Frame on)
    {
        var frame = on.Picture;
        if (Sprite.IsSprite(drawing.File) && frame.Image.Visible(frame.Box) is { } art)
        {
            var shown = frame.Image.Part(art);
            foreach (var layer in Sprite.Load(drawing.File).Layers)
                if (layer.Image.Visible(layer.Image.Whole) is { } box && layer.Image.Part(box).LooksLike(shown))
                    return (art.Left - frame.Box.Left - layer.X - box.Left + drawing.Box.Left, art.Top - frame.Box.Top - layer.Y - box.Top + drawing.Box.Top);
        }
        if ((drawing.Box.Width, drawing.Box.Height) == (frame.Box.Width, frame.Box.Height)) return (0, 0);
        throw new CliError($"give --at x,y, where the top-left corner of {text} goes in the frame {on.Name}; it is only found when the sprite has that frame as another layer, or when both are the same size");
    }
}
