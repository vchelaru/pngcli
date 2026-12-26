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

    /// <summary>JSON for the areas in the middle of sprites that became transparent, the biggest first, each in its sprite's own pixels.</summary>
    /// <param name="sprites">The name to put in front of its areas, and where it is.</param>
    public static string Enclosed(IEnumerable<(string Name, Image Sheet, Box Box)> sprites, uint[] empty)
    {
        const int most = 20;
        var areas = sprites.SelectMany(s => Empty.Enclosed(s.Sheet, s.Box, empty).Select(r => (r.Pixels, Text: $"{s.Name} {r.Box with { Left = r.Box.Left - s.Box.Left, Top = r.Box.Top - s.Box.Top }}".Trim())))
            .OrderByDescending(a => a.Pixels).ToArray();
        return $"\"enclosedPixels\":{areas.Sum(a => a.Pixels)},\"enclosed\":[{string.Join(",", areas.Take(most).Select(a => $"\"{a.Text}\""))}{(areas.Length > most ? $",\"and {areas.Length - most} more\"" : "")}]";
    }

    /// <summary>Refuses to replace a file, which may hold layers that nothing else does.</summary>
    public static void CheckNew(string path)
    {
        if (File.Exists(path)) throw new CliError($"{path} already exists; delete it first to make it anew");
        var folder = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!Directory.Exists(folder)) throw new CliError($"folder not found: {folder}");
    }
}
