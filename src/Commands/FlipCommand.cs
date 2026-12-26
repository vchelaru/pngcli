namespace PngCli.Commands;

static class FlipCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("flip", argv, 2);
        var sideways = args.Positional[1] switch
        {
            "left-right" => true,
            "top-bottom" => false,
            var other => throw new CliError($"expected left-right or top-bottom, the sides to swap: {other}"),
        };
        var (edit, source) = (new LayerEdit(args.Positional[0]), new LayerEdit(args.Positional[0]).Pixels);
        var box = edit.BoxOrVisible;
        for (var y = box.Top; y < box.Bottom; y++)
            for (var x = box.Left; x < box.Right; x++)
                edit.Pixels[x, y] = sideways ? source[box.Left + box.Right - 1 - x, y] : source[x, box.Top + box.Bottom - 1 - y];
        return edit.Save();
    }
}
