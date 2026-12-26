namespace PngCli.Commands;

static class PixelsCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("pixels", argv, 1, "box over at", flags: "in-game");
        var (target, box) = (args.Positional[0], args.Get("box"));
        if (args.Get("over") is { } over) return Over(target, box, over, args.Get("at"), args.Has("in-game"));
        if (args.Get("at") != null) throw new CliError("--at is only for --over");
        if (Animation.FileEnd(target) < 0 && args.Has("in-game")) throw InGameNeedsAnimation(target);
        var picture = Picture.Read(target, box, all: true);
        // A frame is counted from its own corner, as every x,y of a .frames file is.
        if (Animation.FileEnd(target) >= 0)
        {
            var frame = Frame.Find(target, new())[0];
            if (args.Has("in-game")) return Mark(Grid.Print(frame.AsShown.Image.Part(frame.AsShown.Box), new(0, 0, frame.Size.Width, frame.Size.Height), []), frame, isInGame: true);
            return Mark(Grid.Print(picture.Image.Part(picture.Box), picture.Box with { Left = 0, Top = 0 }, picture.Characters), frame, isInGame: false);
        }
        return Grid.Print(picture.Image, picture.Box, picture.Characters, origin: picture.Origin);
    }

    static CliError InGameNeedsAnimation(string text) => new($"--in-game is for a frame of an animation, which the game can mirror or turn: {text}");

    /// <summary>Says in the first line of a grid which way round the frame is, when there is a difference or someone asked.</summary>
    static string Mark(string grid, Frame frame, bool isInGame)
    {
        if (frame.Turn.IsNone && !isInGame) return grid;
        var end = grid.IndexOf('\n');
        return $"{grid[..end]} {(!isInGame ? $"on the sheet; the game shows it {frame.Turn.Title}, as --in-game does" : frame.Turn.IsNone ? "in-game, the same as on the sheet" : $"in-game, {frame.Turn.Title}")}{grid[end..]}";
    }

    /// <summary>A sprite or a layer of it with the art of a frame around it, to draw against its edges.</summary>
    static string Over(string target, string? box, string frameText, string? at, bool isInGame)
    {
        var (file, layer, given) = Picture.Split(target);
        var sprite = Sprite.IsSprite(file) ? Sprite.Load(file) : throw new CliError($"--over shows a {Sprite.Extension} or a layer of it over other art: {file}");
        if (given != null && box != null) throw new CliError($"give the box once, as --box or after the file: {target}");
        var isNew = layer != null && !sprite.Layers.Exists(l => l.Name == layer);
        if (isNew) sprite.CheckNewName(layer!);
        var drawn = sprite.DrawAll(layer == null ? [.. sprite.Layers.Where(l => !l.Hidden)] : isNew ? [] : [sprite.Layer(layer)]);
        // A box can start left of the sprite or above, for drawing there.
        var area = (box ?? given) is { } text ? Box.Parse(text) : sprite.Area;
        if (area.Left < -Image.MaxSide || area.Top < -Image.MaxSide || area.Right > sprite.Width || area.Bottom > sprite.Height) throw new CliError($"box {area} is outside the {sprite.Width}x{sprite.Height} sprite {file}");
        var all = Box.Around([area, sprite.Area]);
        var image = new Image(all.Width, all.Height);
        drawn.CopyTo(image, sprite.Area.Left - all.Left, sprite.Area.Top - all.Top);

        var animated = Animation.FileEnd(frameText) >= 0 ? Frame.Find(frameText, new()) : [];
        if (isInGame && animated.Length == 0) throw InGameNeedsAnimation(frameText);
        var frame = isInGame && animated is [var turned] ? turned.AsShown : Picture.Read(frameText);
        // As in a .frames file, --at is where the sprite's corner goes in the frame.
        var (x, y) = at != null ? Box.ParsePoint(at) : (frame.Box.Width, frame.Box.Height) == (sprite.Width, sprite.Height) ? (0, 0)
            : throw new CliError($"give --at x,y, where the top-left corner of the {sprite.Width}x{sprite.Height} sprite goes in the {frame.Box.Width}x{frame.Box.Height} frame");
        var under = new Image(image.Width, image.Height);
        for (var row = 0; row < under.Height; row++)
            for (var column = 0; column < under.Width; column++)
                if ((column + all.Left + x, row + all.Top + y) is var (left, top) && new Box(0, 0, frame.Box.Width, frame.Box.Height).Holds(left, top)) frame.Image.At(frame.Box.Left + left, frame.Box.Top + top).CopyTo(under.At(column, row));
        var grid = Grid.Print(image, area with { Left = area.Left - all.Left, Top = area.Top - all.Top }, sprite.Characters(), under, (-all.Left, -all.Top)) + (isNew ? $"\nnote: {file} has no layer \"{layer}\" yet, only {sprite.LayerNames}" : "");
        if (animated is not [var one]) return grid;
        return Mark(grid, one, isInGame) + (isInGame ? $"\nnote: this is drawn the way the game shows it, so put it on the frame in a {FrameList.Extension} file below \"drawing {target} in-game on {frameText[..Animation.FileEnd(frameText)]}\"" : "");
    }
}
