using System.Globalization;

namespace PngCli.Commands;

static class MoveCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("move", argv, 1, "by rows");
        var target = args.Positional[0];
        var (x, y) = Box.ParsePoint(args.Get("by") ?? throw new CliError("--by is needed: how far to move it to the right and down, such as 1,0, or -1,-2 for left and up"));
        var source = new LayerEdit(target);
        if ((x, y) == (0, 0)) throw new CliError("--by 0,0 moves nothing");
        if (Math.Abs((long)x) > source.Sprite.Width || Math.Abs((long)y) > source.Sprite.Height) throw new CliError($"--by {x},{y} is further than the {source.Sprite.Width}x{source.Sprite.Height} sprite is big");
        if (source.Box != null && args.Get("rows") != null) throw new CliError($"give a box or --rows, not both: {target}");
        var layer = source.Sprite.Layer(source.Name);
        var part = args.Get("rows") is { } rows ? Rows(rows, source.Sprite.Area)
            : source.Box ?? throw new CliError($"say what to move: a box, as {target}:x,y,w,h, or --rows 4-9; to move the whole layer, change line {layer.Line} of the file to \"layer {layer.Name} at {(long)layer.X + x},{(long)layer.Y + y}{(layer.Hidden ? " hidden" : "")}\"");
        if (source.Pixels.Visible(part) == null) throw new CliError($"nothing is visible in {part} of layer \"{source.Name}\"");

        // What sticks out of the sprite is refused by Save, so there has to be room for it until then.
        var edit = new LayerEdit(target, Math.Max(Math.Abs(x), Math.Abs(y)));
        ForEach((column, row) => edit.Pixels[column, row] = Grid.Transparent);
        ForEach((column, row) => edit.Pixels[column + x, row + y] = source.Pixels[column, row]);
        return edit.Save();

        void ForEach(Action<int, int> action)
        {
            for (var row = part.Top; row < part.Bottom; row++)
                for (var column = part.Left; column < part.Right; column++)
                    if (source.Pixels.IsVisible(column, row)) action(column, row);
        }
    }

    /// <summary>The box of rows given as "4-9" or "4".</summary>
    static Box Rows(string text, Box area)
    {
        var numbers = text.Split('-').Select(t => int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var row) ? row : -1).ToArray();
        return numbers is [var first, ..] && numbers.Length <= 2 && numbers[^1] >= first && first >= 0 && numbers[^1] < area.Bottom ? new(area.Left, first, area.Width, numbers[^1] - first + 1)
            : throw new CliError($"--rows must be the first and last row of the sprite to move, such as 4-9, or one row, from 0 to {area.Bottom - 1}: {text}");
    }
}
