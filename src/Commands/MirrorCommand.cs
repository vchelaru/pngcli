namespace PngCli.Commands;

static class MirrorCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("mirror", argv, 2, "middle");
        var side = args.Positional[1];
        if (side is not ("left" or "right" or "top" or "bottom")) throw new CliError($"expected left, right, top or bottom, the side to put the other half on: {side}");
        var box = new LayerEdit(args.Positional[0]).BoxOrVisible;
        var sideways = side is "left" or "right";
        var length = sideways ? box.Width : box.Height;
        var middle = args.Get("middle") is { } text ? Box.ParsePixels("middle", text, 0, length) : 0;
        if (middle == length) throw new CliError($"--middle {middle} is all of {box}, so there is nothing to mirror; use a smaller number");

        // Only the half next to the sprite's edge can stick out, by no more than its own length.
        var edit = new LayerEdit(args.Positional[0], length);
        for (var y = box.Top; y < box.Bottom; y++)
            for (var x = box.Left; x < box.Right; x++)
            {
                var (toX, toY) = side switch
                {
                    "right" => (2 * box.Right - middle - 1 - x, y),
                    "left" => (2 * box.Left + middle - 1 - x, y),
                    "bottom" => (x, 2 * box.Bottom - middle - 1 - y),
                    _ => (x, 2 * box.Top + middle - 1 - y),
                };
                // The middle itself stays as it is.
                if (!box.Holds(toX, toY)) edit.Pixels[toX, toY] = edit.Pixels[x, y];
            }
        return edit.Save();
    }
}
