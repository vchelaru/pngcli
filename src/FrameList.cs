namespace PngCli;

/// <summary>A .frames file as text: a drawing, what it goes on, then a line for each frame of that with the drawing's place in it. More drawings can follow, each with its own frames.</summary>
class FrameList
{
    public const string Extension = ".frames";
    const string Header = "drawing ", HeaderForm = "\"drawing <image> on <animation or picture>\", such as \"drawing head.sprite#hat on hero.achj\"";

    /// <param name="X">Where the left edge of the drawing's picture goes in the frame.</param>
    public record Entry(int Line, string DrawingText, Picture Drawing, Frame Frame, int X, int Y)
    {
        /// <summary>The visible part of the drawing, in the frame.</summary>
        public Box Visible { get; } = Drawing.Image.Visible(Drawing.Box) is { } box
            ? box with { Left = box.Left - Drawing.Box.Left + X, Top = box.Top - Drawing.Box.Top + Y } : throw new CliError($"nothing is visible in {DrawingText}");

        /// <summary>Draws the drawing over the frame.</summary>
        /// <param name="left">Where the frame's left edge is in the target.</param>
        public void Paint(Image target, int left, int top)
        {
            for (var y = Visible.Top; y < Visible.Bottom; y++)
                for (var x = Visible.Left; x < Visible.Right; x++)
                    if (Drawing.Image.At(Drawing.Box.Left + x - X, Drawing.Box.Top + y - Y) is var pixel && pixel[3] != 0) Sprite.Blend(target.At(left + x, top + y), pixel);
        }
    }

    public List<Entry> Entries { get; } = [];

    public static bool IsFrameList(string path) => path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);

    public static FrameList Load(string path, ReadFiles files) => File.Exists(path) ? new(File.ReadAllText(path), path, files) : throw new CliError($"file not found: {path}");

    FrameList(string text, string path, ReadFiles files)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        (string Text, Picture Picture, string Source)? drawing = null;
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var (line, content) = (i + 1, lines[i].Trim());
            if (content == "") continue;
            try
            {
                if (content.StartsWith(Header, StringComparison.Ordinal))
                {
                    var on = content.LastIndexOf(" on ", StringComparison.Ordinal);
                    if (on < Header.Length) throw new CliError($"expected {HeaderForm}");
                    var name = content[Header.Length..on].Trim();
                    drawing = (name, Picture.Read(Path.Combine(folder, name), files: files), Path.Combine(folder, content[(on + 4)..].Trim()));
                    continue;
                }
                if (drawing is not { } current) throw new CliError($"expected {HeaderForm}");
                var at = content.LastIndexOf(" at ", StringComparison.Ordinal);
                if (at < 0 || Box.TryParsePoint(content[(at + 4)..].Trim()) is not var (x, y)) throw new CliError("expected \"<frame> at x,y\", such as \"WalkDown/0 at 0,-6\", or \"32,0,32,48 at 0,-6\" for a box of a picture");
                var frame = content[..at].Trim();
                if (Frame.Find($"{current.Source}{(Animation.IsAnimation(current.Source) ? "#" : ":")}{frame}", files) is not [var only]) throw new CliError($"{frame} is more than one frame; give each its own line");
                if (Entries.Find(e => e.Frame.IsSame(only)) is { } other) throw new CliError($"{frame} already is on line {other.Line}");
                Entries.Add(new(line, current.Text, current.Picture, only, x, y));
            }
            catch (CliError e) { throw Grid.Error(path, line, e.Message); }
        }
        if (Entries.Count == 0) throw new CliError($"{path} has no frames");
    }

    /// <summary>Adds lines to the end of a file, or makes it. What is already there stays as it is.</summary>
    public static void Append(string path, string drawing, IEnumerable<(Frame Frame, int X, int Y)> frames)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var old = File.Exists(path) ? File.ReadAllText(path) : "";
        var newLine = old.Contains("\r\n") ? "\r\n" : "\n";
        if (old != "" && !old.EndsWith('\n')) old += newLine;
        var last = old.Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.StartsWith(Header, StringComparison.Ordinal));
        foreach (var (frame, x, y) in frames)
        {
            var header = $"{Header}{Relative(drawing)} on {Relative(frame.Source)}";
            if (header != last) old += $"{(old == "" ? "" : newLine)}{header}{newLine}{newLine}";
            last = header;
            old += $"{frame.Name} at {x},{y}{newLine}";
        }
        File.WriteAllText(path, old);

        // The "#" and ":" after the file name are no part of a path, but come through unchanged.
        string Relative(string text) => Path.GetRelativePath(folder, text).Replace('\\', '/');
    }
}
