namespace PngCli.Commands;

static class DiffCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("diff", argv, 2, "out");
        var (first, second) = (Picture.Read(args.Positional[0]), Picture.Read(args.Positional[1]));
        if (args.Get("out") is { } path) Image.CheckOutput(path, first.File, second.File);
        var (a, b) = (first.Image.Part(first.Box), second.Image.Part(second.Box));
        if (a.Width != b.Width || a.Height != b.Height) throw new CliError($"sizes differ: {a.Width}x{a.Height} and {b.Width}x{b.Height}; to compare a part, put its box after the file, as in {second.File}:x,y,w,h");

        var picture = new Image(a.Width, a.Height);
        var (count, left, top, right, bottom) = (0, a.Width, a.Height, 0, 0);
        for (var y = 0; y < a.Height; y++)
            for (var x = 0; x < a.Width; x++)
            {
                var from = a.At(x, y);
                var to = b.At(x, y);
                var mark = picture.At(x, y);
                if (from.SequenceEqual(to) || (from[3] == 0 && to[3] == 0))
                {
                    from.CopyTo(mark);
                    mark[3] /= 4;
                    continue;
                }
                (mark[0], mark[1], mark[2], mark[3]) = (255, 0, 255, 255);
                count++;
                (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x + 1), y + 1);
            }
        if (args.Get("out") is { } output) picture.Write(output);
        var bounds = count == 0 ? "null" : $"\"{new Box(first.Box.Left + left, first.Box.Top + top, right - left, bottom - top)}\"";
        return $$"""{"different":{{count}},"bounds":{{bounds}}}""";
    }
}
