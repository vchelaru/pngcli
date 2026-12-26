namespace PngCli.Commands;

static class PlaceCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("place", argv, 3, repeatable: "at", output: 2, more: true);
        var (sheetFile, output) = (args.Positional[0], args.Positional[^1]);
        var images = args.Positional[1..^1].Select(i => Picture.Read(i)).ToArray();
        Image.CheckOutput(output, [sheetFile, .. images.Select(i => i.File)]);
        var sheet = Image.Read(sheetFile);
        var positions = args.All("at").Select(Box.ParsePoint).ToArray();
        if (positions.Length > 0 && positions.Length != images.Length) throw new CliError($"{images.Length} image(s) and {positions.Length} --at; give each image its own, in the same order, or leave them all out to use free spots");

        var placed = new List<Box>();
        var lines = new List<string>();
        for (var i = 0; i < images.Length; i++)
        {
            var (box, covered) = Place(sheet, images[i].Image.Part(images[i].Box), positions.Length > 0 ? positions[i] : null, placed);
            placed.Add(box);
            lines.Add($$"""{"rect":"{{box}}","covered":{{covered}}}""");
        }
        sheet.Write(output);
        return string.Join('\n', lines);
    }

    /// <param name="placed">Where earlier images went.</param>
    static (Box Box, int Covered) Place(Image sheet, Image image, (int X, int Y)? at, List<Box> placed)
    {
        if (image.Width > sheet.Width || image.Height > sheet.Height) throw new CliError($"the {image.Width}x{image.Height} image is bigger than the {sheet.Width}x{sheet.Height} sheet");
        var (x, y) = at ?? sheet.FindFree(image.Width, image.Height, placed) ?? throw new CliError($"no transparent {image.Width}x{image.Height} spot at a multiple of {Image.Step} pixels");
        var box = new Box(x, y, image.Width, image.Height);
        if (!box.FitsIn(sheet)) throw new CliError($"{image.Width}x{image.Height} at {x},{y} does not fit the {sheet.Width}x{sheet.Height} sheet");
        if (placed.FindIndex(box.Overlaps) is >= 0 and var other) throw new CliError($"image {placed.Count + 1} at {box} would cover image {other + 1} at {placed[other]}");

        var covered = 0;
        for (var row = 0; row < image.Height; row++)
        {
            var target = sheet.Pixels.AsSpan(((y + row) * sheet.Width + x) * 4, image.Width * 4);
            for (var i = 3; i < target.Length; i += 4) if (target[i] != 0) covered++;
            image.Pixels.AsSpan(row * image.Width * 4, image.Width * 4).CopyTo(target);
        }
        return (box, covered);
    }
}
