using PngCli.Commands;

namespace PngCli;

static class Cli
{
    static readonly Dictionary<string, Func<string[], string>> Commands = new()
    {
        ["pixels"] = PixelsCommand.Run,
        ["draw"] = DrawCommand.Run,
        ["sprite"] = SpriteCommand.Run,
        ["layer"] = LayerCommand.Run,
        ["shape"] = ShapeCommand.Run,
        ["band"] = BandCommand.Run,
        ["fill"] = FillCommand.Run,
        ["recolor"] = RecolorCommand.Run,
        ["flip"] = FlipCommand.Run,
        ["mirror"] = MirrorCommand.Run,
        ["move"] = MoveCommand.Run,
        ["grow"] = GrowCommand.Run,
        ["resize"] = ResizeCommand.Run,
        ["boxes"] = BoxesCommand.Run,
        ["cut"] = CutCommand.Run,
        ["palette"] = PaletteCommand.Run,
        ["measure"] = MeasureCommand.Run,
        ["recolors"] = RecolorsCommand.Run,
        ["follow"] = FollowCommand.Run,
        ["repaint"] = RepaintCommand.Run,
        ["place"] = PlaceCommand.Run,
        ["diff"] = DiffCommand.Run,
        ["tiles"] = TilesCommand.Run,
        ["preview"] = PreviewCommand.Run,
        ["lineup"] = LineupCommand.Run,
        ["animate"] = AnimateCommand.Run,
    };

    /// <summary>Runs one command and returns what it prints.</summary>
    public static string Run(params string[] argv)
    {
        var command = argv.FirstOrDefault();
        var args = argv.Skip(1).ToArray();
        if (command is null or "" or "--help" or "-h" || (command == "help" && args.Length == 0)) return Help.Overview();
        var name = command == "help" ? args[0] : command;
        if (!Commands.TryGetValue(name, out var run)) throw new CliError((name switch
        {
            "sheet" => "sheet is a file type and not a command: \"pngcli cut\" makes a .sheet from a PNG, and \"pngcli draw\" a PNG from a .sheet",
            "frames" => "frames is a file type and not a command: \"pngcli follow\" makes a .frames file, and \"pngcli draw\" a PNG from it",
            _ => $"unknown command: {name}",
        }) + "\nRun \"pngcli --help\" for the command list.");
        if (command == "help" || args.Contains("--help") || args.Contains("-h")) return Help.For(Help.Find(name)!);
        return run(args);
    }
}
