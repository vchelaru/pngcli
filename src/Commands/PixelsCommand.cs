namespace PngCli.Commands;

static class PixelsCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("pixels", argv, 1, "box over at");
        var (target, box) = (args.Positional[0], args.Get("box"));
        if (args.Get("over") is { } over) return Over(target, box, over, args.Get("at"));
        if (args.Get("at") != null) throw new CliError("--at is only for --over");
        var picture = Picture.Read(target, box);
        // A frame is counted from its own corner, as every x,y of "follow" is.
        if (Animation.FileEnd(target) >= 0) picture = picture with { Image = picture.Image.Part(picture.Box), Box = picture.Box with { Left = 0, Top = 0 } };
        return Grid.Print(picture.Image, picture.Box, picture.Characters);
    }

    /// <summary>A sprite or a layer of it with the art of a frame around it, to draw against its edges.</summary>
    static string Over(string target, string? box, string frameText, string? at)
    {
        var (file, layer, given) = Picture.Split(target);
        var sprite = Sprite.IsSprite(file) ? Sprite.Load(file) : throw new CliError($"--over shows a {Sprite.Extension} or a layer of it over other art: {file}");
        if (given != null && box != null) throw new CliError($"give the box once, as --box or after the file: {target}");
        var isNew = layer != null && !sprite.Layers.Exists(l => l.Name == layer);
        if (isNew) sprite.CheckNewName(layer!);
        var image = layer == null ? sprite.Draw() : isNew ? sprite.Draw([]) : sprite.Draw(sprite.Layer(layer));
        var area = (box ?? given) is { } text ? Box.Parse(text) : image.Whole;
        area.CheckInside(image, file);

        var frame = Picture.Read(frameText);
        // As in "follow", --at is where the sprite's corner goes in the frame.
        var (x, y) = at != null ? Box.ParsePoint(at) : (frame.Box.Width, frame.Box.Height) == (image.Width, image.Height) ? (0, 0)
            : throw new CliError($"give --at x,y, where the top-left corner of the {image.Width}x{image.Height} sprite goes in the {frame.Box.Width}x{frame.Box.Height} frame");
        var under = new Image(image.Width, image.Height);
        for (var row = 0; row < under.Height; row++)
            for (var column = 0; column < under.Width; column++)
                if (new Box(0, 0, frame.Box.Width, frame.Box.Height).Holds(column + x, row + y)) frame.Image.At(frame.Box.Left + column + x, frame.Box.Top + row + y).CopyTo(under.At(column, row));
        return Grid.Print(image, area, sprite.Characters(), under) + (isNew ? $"\nnote: {file} has no layer \"{layer}\" yet, only {sprite.LayerNames}" : "");
    }
}
