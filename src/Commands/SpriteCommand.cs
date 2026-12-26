namespace PngCli.Commands;

static class SpriteCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("sprite", argv, 2, "box empty", output: 1);
        var (file, output) = (args.Positional[0], args.Positional[1]);
        if (!Sprite.IsSprite(output)) throw new CliError($"the output must be a {Sprite.Extension}: {output}");
        CheckNew(output);
        var (_, sheet, box, _) = Picture.Read(file, args.Get("box"));
        var empty = args.Get("empty") is { } given ? Empty.Parse(given) : [];
        var image = Empty.Clear(sheet, empty);
        var text = Sprite.Create(image, box);
        File.WriteAllText(output, text);
        var (colors, hidden) = Grid.Count(image, box);
        return $$"""{"width":{{box.Width}},"height":{{box.Height}},"colors":{{colors.Length}},"hiddenColorPixels":{{hidden}}{{(empty.Length == 0 ? "" : "," + Enclosed([("", sheet, box)], empty))}}}""";
    }

    /// <summary>JSON for the areas in the middle of sprites that became transparent, those of a sprite together, in its own pixels.</summary>
    /// <param name="sprites">The name to put in front of its areas, and where it is.</param>
    public static string Enclosed(IEnumerable<(string Name, Image Sheet, Box Box)> sprites, uint[] empty)
    {
        const int most = 5;
        var found = sprites.Select(s => (s.Name, s.Box, Areas: Empty.Enclosed(s.Sheet, s.Box, empty).OrderByDescending(r => r.Pixels).ToArray()))
            .Where(s => s.Areas.Length > 0).Select(s => (s.Name, s.Box, s.Areas, Pixels: s.Areas.Sum(r => r.Pixels))).OrderByDescending(s => s.Pixels).ToArray();
        return $"\"enclosedPixels\":{found.Sum(s => s.Pixels)},\"enclosed\":[{string.Join(",", found.Select(s => $"\"{$"{s.Name} {s.Pixels} pixels: {Places(s.Box, s.Areas)}".Trim()}\""))}]";

        static string Places(Box box, Region[] areas) =>
            string.Join(' ', areas.Take(most).Select(r => r.Box with { Left = r.Box.Left - box.Left, Top = r.Box.Top - box.Top })) + (areas.Length > most ? $" and {areas.Length - most} smaller" : "");
    }

    /// <summary>Refuses to replace a file, which may hold layers that nothing else does.</summary>
    public static void CheckNew(string path)
    {
        if (File.Exists(path)) throw new CliError($"{path} already exists; delete it first to make it anew");
        var folder = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!Directory.Exists(folder)) throw new CliError($"folder not found: {folder}");
    }
}
