namespace PngCli.Commands;

static class SpriteCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("sprite", argv, 2, "box");
        var (file, output) = (args.Positional[0], args.Positional[1]);
        if (!Sprite.IsSprite(output)) throw new CliError($"the output must be a {Sprite.Extension}: {output}");
        CheckNew(output);
        var image = Image.Read(file);
        var box = args.Get("box") is { } area ? Box.Parse(area) : image.Whole;
        box.CheckInside(image, file);
        var text = Sprite.Create(image, box);
        File.WriteAllText(output, text);
        var (colors, hidden) = Grid.Count(image, box);
        return $$"""{"width":{{box.Width}},"height":{{box.Height}},"colors":{{colors.Length}},"hiddenColorPixels":{{hidden}}}""";
    }

    /// <summary>Refuses to replace a file, which may hold layers that nothing else does.</summary>
    public static void CheckNew(string path)
    {
        if (File.Exists(path)) throw new CliError($"{path} already exists; delete it first to make it anew");
        var folder = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!Directory.Exists(folder)) throw new CliError($"folder not found: {folder}");
    }
}
