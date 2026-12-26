namespace PngCli.Commands;

static class DrawCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("draw", argv, 2);
        var (file, output) = (args.Positional[0], args.Positional[1]);
        if (!File.Exists(file)) throw new CliError($"file not found: {file}");
        var image = Grid.Parse(File.ReadAllText(file), file);
        image.Write(output);
        return $$"""{"width":{{image.Width}},"height":{{image.Height}}}""";
    }
}
