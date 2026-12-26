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
        var args = new Arguments("follow", argv, 3, "on at around track", output: 0, more: true, flags: "behind mirrored in-game");
        var (output, drawingText) = (args.Positional[0], args.Positional[1]);
        if (!FrameList.IsFrameList(output)) throw new CliError($"the first argument must be a {FrameList.Extension} file to make or add to: {output}");
        var files = new ReadFiles();
        var inGame = args.Has("in-game");
        if (inGame && args.Has("mirrored")) throw new CliError("--mirrored is for a drawing that is mirrored along with the art; leave out --in-game for that, or --mirrored and draw the other direction as it looks in the game");
        var isPoint = drawingText.StartsWith(Drawing.PointHeader, StringComparison.Ordinal);
        if (isPoint && (args.Has("behind") || args.Get("around") != null)) throw new CliError("--behind and --around are for a drawing; a point is only a place");
        var drawn = isPoint ? Drawing.Point(drawingText[Drawing.PointHeader.Length..].Trim(), inGame) : Drawing.Read(drawingText, Drawing.OptionsOf(args.Has("behind"), args.Get("around"), inGame), "", files);
        var drawing = drawn.Picture;
        if (drawing.Image.Visible(drawing.Box) is not { } visible) throw new CliError($"nothing is visible in {drawingText}");
        var frames = args.Positional.Skip(2).SelectMany(f => Frame.Find(f, files)).ToArray();
        if (args.Has("mirrored")) frames = Frame.WithMirrored(frames, files);
        var list = File.Exists(output) ? FrameList.Load(output, files, withPoints: true) : null;
        if (list == null) SpriteCommand.CheckNew(output);
        // A frame can have other drawings too, each with a place of its own.
        var entries = list?.EntriesOf(drawn) ?? [];

        var on = args.Get("on") is not { } onText ? frames[0]
            : Frame.Find(onText, files) is [var one] ? one : throw new CliError($"--on takes the one frame the drawing was made for: {onText}");
        // The file already says where the drawing goes in a frame that is in it.
        var known = entries.Find(e => e.Frame.IsSame(on));
        if (isPoint && entries.Find(e => e.Drawing.IsInGame != inGame) is { } otherWay) throw new CliError($"{drawingText} is in {output} {(inGame ? "without" : "with")} in-game, on line {otherWay.Line}; {(inGame ? "leave out" : "add")} --in-game to count its places the same way");
        if (known != null && args.Get("at") != null) throw new CliError($"{on.Name} already is on line {known.Line} of {output}; change its place there, and leave out --at");
        var (left, top) = known != null ? known.Given : args.Get("at") is { } at ? Box.ParsePoint(at) : isPoint ? throw new CliError($"give --at x,y, where the {drawingText} is in {on.Name}") : FindPlace(drawingText, drawing, on, Shown(on));
        var part = visible with { Left = visible.Left - drawing.Anchor.X + left, Top = visible.Top - drawing.Anchor.Y + top };
        Box? track = args.Get("track") is { } trackText ? Tracked(Box.Parse(trackText), on, Shown(on)) : null;
        var art = track != null ? "tracked art" : "art around it";

        var placed = new List<(Frame Frame, int X, int Y, bool IsOff)>();
        var (lines, others) = (new List<string>(), new List<string>());
        if (known == null) Add(on, left, top, "the frame it was drawn on");
        var done = new List<Frame> { on };
        foreach (var frame in frames)
        {
            if (done.Exists(frame.IsSame)) continue;
            done.Add(frame);
            if (entries.Find(e => e.Frame.IsSame(frame)) is { } entry)
            {
                lines.Add($"{frame.Label} already is on line {entry.Line}, and stays as it is");
                continue;
            }
            var (match, next) = Match.Find(Shown(on), track ?? part, Shown(frame), isExact: track != null);
            var (x, y, same) = (left + match.X, top + match.Y, $"{(int)(match.Same * 100)}% of the {art} is the same");
            var unsure = $"{same}, and {(int)(next.Same * 100)}% at {left + next.X},{top + next.Y}";
            if (match.Same < Other)
            {
                others.Add($"{frame.Label} at {x},{y}{(inGame ? " in-game" : "")} - {unsure}{SameAs(frame)}");
                if (list?.IsOff(drawn, frame) != true) placed.Add((frame, x, y, true));
            }
            else Add(frame, x, y, (match.Same >= Sure ? $"sure, {same}" : $"NOT SURE, {unsure}") + SameAs(frame));
        }

        if (others.Count > 0)
        {
            others.Insert(0, $"NOT PLACED, because less than {Other * 100}% of the {art} is the same as in {on.Label}:");
            others.Add($"They are in {output} with a \"#\" in front, which leaves them out. For the same view in another pose, delete the \"#\", correct the place and look at it, or run follow again with --track on a part that doesn't change. For another direction, draw it for one of the frames, such as in a new layer, and run follow with that drawing and --on that frame.");
        }
        FrameList.Append(output, drawn.Text, placed, isPoint);
        lines.AddRange(others);
        lines.AddRange(NotGiven());
        return string.Join('\n', lines);

        // The places are counted in what is compared.
        Picture Shown(Frame frame) => inGame ? frame.AsShown : frame.Picture;

        // Two frames that show the same pixels need the drawing in the same place.
        string SameAs(Frame frame) => done.Concat(entries.Select(e => e.Frame)).Where(f => !f.IsSame(frame)).ToArray() is var earlier
            && earlier.FirstOrDefault(f => IsSameBox(f, frame.Picture.File, frame.Picture.Box, frame.Turn)) is { } box ? $"; the same box as {box.Label}"
            : earlier.FirstOrDefault(f => (!inGame || f.Turn == frame.Turn) && frame.LooksLike(f)) is { } picture
                ? $"; the same picture as {picture.Label}" : "";

        // Other frames of the animations that show a box that now has the drawing.
        IEnumerable<string> NotGiven() => done.Where(f => Animation.IsAnimation(f.Source)).GroupBy(f => f.Source).SelectMany(source => files.Animation(source.Key).Find("")
            .Where(f => !done.Concat(entries.Select(e => e.Frame)).Any(d => d.Name == f.Name && d.Source == source.Key) && done.Exists(d => IsSameBox(d, f.Image, f.Box, f.Turn)))
            .GroupBy(f => f.Chain).Select(c => $"NOT GIVEN: {c.Key} (frames {string.Join(' ', c.Select(f => f.Number))}) shows some of the same boxes{(files.Animation(source.Key).Mirrored(c.Key).Any(m => done.Exists(d => d.Source == source.Key && d.Name.StartsWith($"{m}/", StringComparison.Ordinal))) && !inGame ? "; add --mirrored to include it" : "")}"));

        bool IsSameBox(Frame frame, string file, Box box, Turn turn) => frame.Picture.Box == box && frame.Picture.File == file && (!inGame || frame.Turn == turn);

        void Add(Frame frame, int x, int y, string why)
        {
            placed.Add((frame, x, y, false));
            lines.Add($"{frame.Label} at {x},{y}{(inGame ? " in-game" : "")} - {why}");
        }
    }

    /// <param name="box">Counted from the frame's corner, as --at is.</param>
    /// <param name="shown">The frame as the places are counted.</param>
    static Box Tracked(Box box, Frame on, Picture shown)
    {
        var frame = shown.Box;
        if (box.Left < 0 || box.Top < 0 || box.Right > frame.Width || box.Bottom > frame.Height)
            throw new CliError($"--track {box} is outside the {frame.Width}x{frame.Height} frame {on.Name}; count from the frame's top-left corner" +
                (box.Left >= frame.Left && box.Top >= frame.Top && box.Right <= frame.Right && box.Bottom <= frame.Bottom ? $", which makes that place on the sheet {box with { Left = box.Left - frame.Left, Top = box.Top - frame.Top }}" : ""));
        return shown.Image.Visible(box with { Left = box.Left + frame.Left, Top = box.Top + frame.Top }) != null ? box : throw new CliError($"nothing is visible in --track {box} of {on.Name}");
    }

    /// <summary>Where the drawing's picture goes in the frame, found from a copy of the frame in another layer of its sprite.</summary>
    static (int X, int Y) FindPlace(string text, Picture drawing, Frame on, Picture frame)
    {
        if (Sprite.IsSprite(drawing.File) && frame.Image.Visible(frame.Box) is { } art)
        {
            var shown = frame.Image.Part(art);
            foreach (var layer in Sprite.Load(drawing.File).Layers)
                if (layer.Image.Visible(layer.Image.Whole) is { } box && layer.Image.Part(box).LooksLike(shown))
                    return (art.Left - frame.Box.Left - layer.X - box.Left + drawing.Anchor.X - drawing.Origin.X, art.Top - frame.Box.Top - layer.Y - box.Top + drawing.Anchor.Y - drawing.Origin.Y);
        }
        if (drawing.Size == (frame.Box.Width, frame.Box.Height)) return (0, 0);
        throw new CliError($"give --at x,y, where the top-left corner of {text} goes in the frame {on.Name}; it is only found when the sprite has that frame as another layer, or when both are the same size");
    }
}
