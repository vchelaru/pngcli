using System.Globalization;

namespace PngCli.Commands;

static class ResizeCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("resize", argv, 1, "left top right bottom");
        var file = args.Positional[0];
        var (left, top, right, bottom) = (Side("left"), Side("top"), Side("right"), Side("bottom"));
        if ((left, top, right, bottom) == (0, 0, 0, 0)) throw new CliError("nothing to change; give the pixels to add with --left, --top, --right or --bottom");
        var sprite = Sprite.LoadToEdit(file);
        Sprite.Replace(file, sprite.Resized(left, top, right, bottom));
        // Where what was the whole sprite is now, for comparing it with an older version.
        var before = new Box(left, top, sprite.Width, sprite.Height);
        return $$"""{"width":{{sprite.Width + left + right}},"height":{{sprite.Height + top + bottom}},"before":"{{before}}"}""";

        int Side(string option) => args.Get(option) is not { } text ? 0
            : int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var pixels) && Math.Abs((long)pixels) <= Image.MaxSide ? pixels
            : throw new CliError($"--{option} must be a whole number of pixels to add, or to take away when negative: {text}");
    }
}
