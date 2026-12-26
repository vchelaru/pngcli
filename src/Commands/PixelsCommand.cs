namespace PngCli.Commands;

static class PixelsCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("pixels", argv, 1, "box");
        var image = Image.Read(args.Positional[0]);
        var box = args.Get("box") is { } area ? Box.Parse(area) : image.Whole;
        if (!box.FitsIn(image)) throw new CliError($"box {box} is outside the {image.Width}x{image.Height} image");
        return Grid.Print(image, box);
    }
}
