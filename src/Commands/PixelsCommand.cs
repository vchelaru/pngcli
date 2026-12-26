namespace PngCli.Commands;

static class PixelsCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("pixels", argv, 1, "box");
        var picture = Picture.Read(args.Positional[0], args.Get("box"));
        return Grid.Print(picture.Image, picture.Box, picture.Characters);
    }
}
