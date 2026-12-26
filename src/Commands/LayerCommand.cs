using System.Text;

namespace PngCli.Commands;

static class LayerCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("layer", argv, 3, "box at");
        var (file, imageFile, name) = (args.Positional[0], args.Positional[1], args.Positional[2]);
        if (!Sprite.IsSprite(file)) throw new CliError($"expected a {Sprite.Extension} file to add the layer to: {file}");
        var sprite = Sprite.Load(file);
        var image = Image.Read(imageFile);
        var box = args.Get("box") is { } area ? Box.Parse(area) : image.Whole;
        box.CheckInside(image, imageFile);
        var (x, y) = args.Get("at") is { } at ? Box.ParsePoint(at) : (0, 0);
        var text = sprite.WithLayer(name, image, box, x, y);
        var hasMark = File.ReadAllBytes(file).AsSpan().StartsWith(Encoding.UTF8.Preamble);
        File.WriteAllText(file, text, new UTF8Encoding(hasMark));
        var layer = Sprite.Load(file).Layers[^1];
        return $$"""{"layer":"{{layer.X}},{{layer.Y}},{{layer.Image.Width}},{{layer.Image.Height}}","line":{{layer.Line}}}""";
    }
}
