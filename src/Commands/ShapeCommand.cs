using System.Globalization;

namespace PngCli.Commands;

static class ShapeCommand
{
    const int MaxGrow = 64;

    public static string Run(string[] argv)
    {
        var args = new Arguments("shape", argv, 3, "outline fill grow box round symmetrical");
        var (file, from, name) = (args.Positional[0], args.Positional[1], args.Positional[2]);
        var grow = args.Get("grow") is not { } text ? 1
            : int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var given) && given <= MaxGrow ? given
            : throw new CliError($"--grow must be a whole number from 0 to {MaxGrow}: {text}");
        int? round = args.Get("round") is { } percent ? Box.ParsePixels("round", percent, 1, 100) : null;
        var sides = args.Get("symmetrical");
        if (sides is not (null or Outline.LeftRight or Outline.TopBottom)) throw new CliError($"--symmetrical must be {Outline.LeftRight} or {Outline.TopBottom}, the sides to make alike: {sides}");
        var sprite = Sprite.LoadToEdit(file);
        Box? box = args.Get("box") is { } area ? Box.Parse(area) : null;
        if (box is { } b && (b.Left < 0 || b.Top < 0 || b.Width > sprite.Width - b.Left || b.Height > sprite.Height - b.Top)) throw new CliError($"box {b} is outside the {sprite.Width}x{sprite.Height} sprite {file}");
        return LayerCommand.Save(file, sprite.WithShape(name, from, grow, box, Color("outline"), Color("fill"), round, sides), name);

        string Color(string option) => args.Get(option) ?? throw new CliError($"--{option} is needed: a character of the sprite, or a color as RRGGBB or RRGGBBAA");
    }
}
