namespace PngCli.Commands;

static class BandCommand
{
    const int MaxThickness = 256;

    public static string Run(string[] argv)
    {
        var args = new Arguments("band", argv, 1, "through thickness outline fill inside");
        var edit = new LayerEdit(args.Positional[0], canAdd: true);
        var points = (args.Get("through") ?? throw new CliError("--through is needed: the points the middle of the band goes through, such as \"2,10 16,7 30,10\"")).Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Box.ParsePoint).ToArray();
        if (points.Length < 2) throw new CliError("--through needs at least 2 points, in one pair of quotes, such as \"2,10 30,10\"");
        for (var i = 0; i < points.Length; i++)
        {
            if (Math.Max(Math.Abs((long)points[i].X), Math.Abs((long)points[i].Y)) > 2 * Image.MaxSide) throw new CliError($"point {points[i].X},{points[i].Y} is too far away from the sprite; use one near it");
            if (i > 0 && points[i] == points[i - 1]) throw new CliError($"point {points[i].X},{points[i].Y} is in --through twice in a row; leave one out");
        }
        var thickness = Box.ParsePixels("thickness", args.Get("thickness") ?? "1", 1, MaxThickness);
        var (outline, fill) = (Color("outline"), Color("fill"));
        if (outline == null && fill == null) throw new CliError("--outline, --fill or both are needed: a character of the sprite, or a color as RRGGBB or RRGGBBAA");
        if (outline != null && fill != null && thickness < 3) throw new CliError($"--thickness {thickness} has no room for a fill between two outlines; use 3 or more, or leave out --outline");

        var band = Curve.Pixels(points, thickness);
        if (args.Get("inside") is { } around)
        {
            var silhouette = edit.Sprite.PixelsOf(edit.Sprite.Layer(around));
            band.RemoveWhere(p => !silhouette.IsVisible(p.X, p.Y));
        }
        if (edit.Box is { } box) band.RemoveWhere(p => !box.Holds(p.X, p.Y));
        if (band.Count == 0) throw new CliError("no part of the band is in the box or layer to stay inside; check the points with \"pngcli pixels\", which numbers the rows and columns");
        var (left, top) = (band.Min(p => p.X), band.Min(p => p.Y));
        edit.Sprite.CheckRoom("the band", new(left, top, band.Max(p => p.X) + 1 - left, band.Max(p => p.Y) + 1 - top));

        foreach (var (x, y) in band)
        {
            var isInside = band.Contains((x - 1, y)) && band.Contains((x + 1, y)) && band.Contains((x, y - 1)) && band.Contains((x, y + 1));
            if ((isInside || outline == null ? fill : outline) is { } color) edit.Pixels[x, y] = color;
        }
        return edit.Save();

        // As in "shape", "." is no fill.
        char? Color(string option) => args.Get(option) is not { } text || text == $"{Grid.Transparent}" ? null : edit.Character(text);
    }
}
