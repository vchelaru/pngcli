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
        ["grow"] = GrowCommand.Run,
        ["resize"] = ResizeCommand.Run,
        ["boxes"] = BoxesCommand.Run,
        ["cut"] = CutCommand.Run,
        ["palette"] = PaletteCommand.Run,
        ["recolors"] = RecolorsCommand.Run,
        ["follow"] = FollowCommand.Run,
        ["place"] = PlaceCommand.Run,
        ["diff"] = DiffCommand.Run,
        ["preview"] = PreviewCommand.Run,
    };

    /// <summary>Runs one command and returns what it prints.</summary>
    public static string Run(params string[] argv)
    {
        var command = argv.FirstOrDefault();
        var args = argv.Skip(1).ToArray();
        if (command is null or "" or "--help" or "-h" || (command == "help" && args.Length == 0)) return Help.Overview();
        var name = command == "help" ? args[0] : command;
        if (!Commands.TryGetValue(name, out var run)) throw new CliError($"unknown command: {name}\nRun \"pngcli --help\" for the command list.");
        if (command == "help" || args.Contains("--help") || args.Contains("-h")) return Help.For(Help.Find(name)!);
        return run(args);
    }
}
