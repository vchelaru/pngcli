using System.Globalization;

namespace PngCli.Commands;

static class BoxesCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("boxes", argv, 1, "gap box out");
        var text = args.Positional[0];
        var files = new ReadFiles();
        var output = args.Get("out");
        PreviewCommand.View[] views;
        string[] lines;
        string[] inputs;
        if (Animation.FileEnd(text) >= 0)
        {
            if (args.Get("gap") != null || args.Get("box") != null) throw new CliError("--gap and --box are for finding sprites in a picture; an animation has its frames written down");
            var frames = Frame.Find(text, files);
            lines = [.. frames.Select(f => $"{f.Name} {f.Picture.File}:{f.Picture.Box}")];
            (views, inputs) = ([.. frames.Select(View)], [.. frames.Select(f => f.Picture.File)]);
        }
        else
        {
            var picture = Picture.Read(text, args.Get("box"), files);
            var gap = args.Get("gap") is not { } number ? 0
                : int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var given) && given <= 64 ? given
                : throw new CliError($"--gap must be a whole number from 0 to 64: {number}");
            var found = Islands.Find(picture.Image, picture.Box, gap);
            if (found.Count == 0) throw new CliError($"nothing is visible in {text}");
            lines = [.. found.Select((b, i) => $"sprite{i + 1} {b}")];
            (views, inputs) = ([.. found.Select((b, i) => View(new("", $"sprite{i + 1}", picture with { Box = b })))], [picture.File]);
        }
        if (output != null)
        {
            Image.CheckOutput(output, inputs);
            PreviewCommand.Write(output, views, null);
        }
        return string.Join('\n', lines);

        static PreviewCommand.View View(Frame frame) => new(frame.Name, [new(frame.Picture, 0, 0)]);
    }
}
