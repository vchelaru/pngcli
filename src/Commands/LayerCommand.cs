namespace PngCli.Commands;

static class LayerCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("layer", argv, 3, "box at behind", flags: "replace");
        var (file, imageFile, name) = (args.Positional[0], args.Positional[1], args.Positional[2]);
        var sprite = Sprite.LoadToEdit(file);
        var (behind, replaces) = (args.Get("behind"), args.Has("replace"));
        if (replaces && behind != null) throw new CliError("--replace keeps the layer where it is between the others; leave out --behind, or move its lines in the file");
        (int X, int Y)? at = args.Get("at") is { } place ? Box.ParsePoint(place) : null;
        if (Picture.IsKnown(imageFile))
        {
            var picture = Picture.Read(imageFile, args.Get("box"), all: true);
            return Save(file, sprite.WithLayer(name, picture.Image, picture.Box, (at?.X ?? 0) + picture.Box.Left - picture.Anchor.X, (at?.Y ?? 0) + picture.Box.Top - picture.Anchor.Y, behind, replaces), name);
        }

        if (args.Get("box") != null) throw new CliError("--box is for images; a grid is used whole");
        if (!File.Exists(imageFile)) throw new CliError($"file not found: {imageFile}");
        var (rows, colors, box) = Grid.Read(File.ReadAllText(imageFile), imageFile, sprite.Colors);
        // Checks the characters too.
        var image = Grid.Paint(rows, colors, imageFile);
        // A grid of only the drawing, without the box that "pixels" prints above one, is the layer's own.
        if (at == null && box is { } b) at = (b.Left, b.Top);
        if (at == null && replaces && (image.Width, image.Height) != (sprite.Width, sprite.Height) && sprite.Layer(name) is var old) at = (old.X, old.Y);
        return Save(file, sprite.WithLayer(name, image, image.Whole, at?.X ?? 0, at?.Y ?? 0, behind, replaces, [.. rows.Select(r => r.Pixels)]), name);
    }

    /// <summary>Writes a sprite that got a layer, and returns what to print about that layer.</summary>
    public static string Save(string file, string text, string name)
    {
        var layer = Sprite.Replace(file, text).Layer(name);
        return $$"""{"layer":"{{layer.X}},{{layer.Y}},{{layer.Image.Width}},{{layer.Image.Height}}","line":{{layer.Line}}}""";
    }
}
