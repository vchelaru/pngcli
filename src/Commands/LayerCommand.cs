namespace PngCli.Commands;

static class LayerCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("layer", argv, 3, "box at behind");
        var (file, imageFile, name) = (args.Positional[0], args.Positional[1], args.Positional[2]);
        var sprite = Sprite.LoadToEdit(file);
        var picture = Picture.Read(imageFile, args.Get("box"));
        var (x, y) = args.Get("at") is { } at ? Box.ParsePoint(at) : (0, 0);
        return Save(file, sprite.WithLayer(name, picture.Image, picture.Box, x, y, args.Get("behind")), name);
    }

    /// <summary>Writes a sprite that got a layer, and returns what to print about that layer.</summary>
    public static string Save(string file, string text, string name)
    {
        var layer = Sprite.Replace(file, text).Layer(name);
        return $$"""{"layer":"{{layer.X}},{{layer.Y}},{{layer.Image.Width}},{{layer.Image.Height}}","line":{{layer.Line}}}""";
    }
}
