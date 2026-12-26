namespace PngCli.Commands;

static class DrawCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("draw", argv, 2, output: 1);
        var (file, output) = (args.Positional[0], args.Positional[1]);
        if (!File.Exists(file)) throw new CliError($"file not found: {file}");
        if (Image.IsPng(File.ReadAllBytes(file))) throw new CliError($"{file} is a PNG; draw takes a sprite, a sheet or a grid, such as the output of \"pngcli pixels\"");
        Image.CheckOutput(output);
        var image = Sprite.IsSprite(file) || SpriteSheet.IsSheet(file) ? Image.Read(file) : Grid.Parse(File.ReadAllText(file), file);
        image.Write(output);
        return $$"""{"width":{{image.Width}},"height":{{image.Height}}}""";
    }
}
