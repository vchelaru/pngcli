namespace PngCli.Commands;

static class FillCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("fill", argv, 1, "at color");
        var edit = new LayerEdit(args.Positional[0]);
        var color = edit.Character(args.Get("color") ?? throw new CliError("--color is needed: a character of the sprite, \".\" for transparent, or a color as RRGGBB or RRGGBBAA"));
        if (args.Get("at") is { } at) FillConnected(edit, Box.ParsePoint(at), color);
        else if (edit.Box is { } box)
            for (var y = box.Top; y < box.Bottom; y++)
                for (var x = box.Left; x < box.Right; x++) edit.Pixels[x, y] = color;
        else throw new CliError($"say what to fill: --at x,y for the connected area of one character around that pixel, or a box, as {args.Positional[0]}:x,y,w,h; to replace a color everywhere in the layer, use \"pngcli recolor\"");
        return edit.Save();
    }

    static void FillConnected(LayerEdit edit, (int X, int Y) start, char color)
    {
        var (pixels, limit) = (edit.Pixels, edit.Box ?? edit.Sprite.Area);
        if (!limit.Holds(start.X, start.Y)) throw new CliError($"--at {start.X},{start.Y} is outside {(edit.Box == null ? $"the {limit.Width}x{limit.Height} sprite" : $"box {limit}")}");
        var old = pixels[start.X, start.Y];
        if (old == color) return;
        var open = new Stack<(int X, int Y)>([start]);
        while (open.TryPop(out var pixel))
        {
            var (x, y) = pixel;
            if (!limit.Holds(x, y))
            {
                // Transparent pixels around the picture belong to no part, so an area that reaches the edge has leaked out.
                if (old == Grid.Transparent && edit.Box == null) throw new CliError($"the transparent area at {start.X},{start.Y} is open to the edge of the sprite; close the gap in the outline around it first, or give the box to stay in after the layer, as :x,y,w,h");
                continue;
            }
            if (pixels[x, y] != old) continue;
            pixels[x, y] = color;
            foreach (var next in new[] { (x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1) }) open.Push(next);
        }
    }
}
