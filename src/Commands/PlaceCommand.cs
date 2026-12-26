namespace PngCli.Commands;

static class PlaceCommand
{
    /// <summary>Free spots are looked for at multiples of this many pixels.</summary>
    const int Step = 16;

    public static string Run(string[] argv)
    {
        var args = new Arguments("place", argv, 3, "at", output: 2);
        var (sheetFile, output) = (args.Positional[0], args.Positional[2]);
        Image.CheckOutput(output, sheetFile, args.Positional[1]);
        var (sheet, image) = (Image.Read(sheetFile), Image.Read(args.Positional[1]));
        if (image.Width > sheet.Width || image.Height > sheet.Height) throw new CliError($"the {image.Width}x{image.Height} image is bigger than the {sheet.Width}x{sheet.Height} sheet");
        var (x, y) = args.Get("at") is { } at ? Box.ParsePoint(at) : FindFree(sheet, image.Width, image.Height);
        var box = new Box(x, y, image.Width, image.Height);
        if (!box.FitsIn(sheet)) throw new CliError($"{image.Width}x{image.Height} at {x},{y} does not fit the {sheet.Width}x{sheet.Height} sheet");

        var covered = 0;
        for (var row = 0; row < image.Height; row++)
        {
            var target = sheet.Pixels.AsSpan(((y + row) * sheet.Width + x) * 4, image.Width * 4);
            for (var i = 3; i < target.Length; i += 4) if (target[i] != 0) covered++;
            image.Pixels.AsSpan(row * image.Width * 4, image.Width * 4).CopyTo(target);
        }
        sheet.Write(output);
        return $$"""{"rect":"{{box}}","covered":{{covered}}}""";
    }

    /// <summary>The first spot, rows top to bottom and then left to right, where every pixel is transparent.</summary>
    static (int X, int Y) FindFree(Image sheet, int width, int height)
    {
        // The number of visible pixels above and to the left of each corner.
        var stride = sheet.Width + 1;
        var sums = new int[stride * (sheet.Height + 1)];
        for (var y = 0; y < sheet.Height; y++)
            for (var (x, row) = (0, 0); x < sheet.Width; x++)
            {
                if (sheet.At(x, y)[3] != 0) row++;
                sums[(y + 1) * stride + x + 1] = sums[y * stride + x + 1] + row;
            }
        for (var y = 0; y + height <= sheet.Height; y += Step)
            for (var x = 0; x + width <= sheet.Width; x += Step)
                if (sums[(y + height) * stride + x + width] - sums[y * stride + x + width] - sums[(y + height) * stride + x] + sums[y * stride + x] == 0) return (x, y);
        throw new CliError($"no transparent {width}x{height} spot at a multiple of {Step} pixels");
    }
}
