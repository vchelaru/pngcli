using System.Text.RegularExpressions;

namespace PngCli;

/// <summary>A .frames file as text: a drawing, what it goes on, then a line for each frame of that with the drawing's place in it. More drawings can follow, each with its own frames.</summary>
partial class FrameList
{
    public const string Extension = ".frames";
    const string Header = "drawing ", HeaderForm = "\"drawing <image> on <animation or picture>\", such as \"drawing head.sprite#hat on hero.achj\"";

    /// <summary>In front of a line that is left out, such as a frame that the drawing may not fit.</summary>
    const string Off = "#";

    /// <param name="X">Where the left edge of the drawing's picture goes in the frame.</param>
    /// <param name="Label">What to call the frame in a picture.</param>
    public record Entry(int Line, Drawing Drawing, Frame Frame, int X, int Y, string Label)
    {
        /// <summary>The visible part of the drawing, in the frame.</summary>
        public Box Visible { get; } = Drawing.Picture.Image.Visible(Drawing.Picture.Box) is { } box
            ? box with { Left = box.Left - Drawing.Picture.Box.Left + X, Top = box.Top - Drawing.Picture.Box.Top + Y } : throw new CliError($"nothing is visible in {Drawing.Text}");

        /// <summary>That part in the drawing's image.</summary>
        public Box Shown => Visible with { Left = Visible.Left - X + Drawing.Picture.Box.Left, Top = Visible.Top - Y + Drawing.Picture.Box.Top };

        /// <summary>Draws the drawing over and behind the frame.</summary>
        /// <param name="left">Where the frame's left edge is in the target.</param>
        public void Paint(Image target, int left, int top)
        {
            for (var y = Visible.Top; y < Visible.Bottom; y++)
                for (var x = Visible.Left; x < Visible.Right; x++)
                {
                    var (fromX, fromY) = (Shown.Left + x - Visible.Left, Shown.Top + y - Visible.Top);
                    var art = target.At(left + x, top + y);
                    if (Drawing.Back != null && Drawing.Back.At(fromX, fromY) is var back && back[3] != 0)
                    {
                        byte[] pixel = [.. back];
                        if (art[3] != 0) Sprite.Blend(pixel, art);
                        pixel.CopyTo(art);
                    }
                    if (Drawing.Front != null && Drawing.Front.At(fromX, fromY) is var front && front[3] != 0) Sprite.Blend(art, front);
                }
        }
    }

    public List<Entry> Entries { get; } = [];
    readonly List<(string Drawing, string Source, string Frame)> off = [];

    /// <summary>A frame, the drawing's place in it, and maybe a name.</summary>
    [GeneratedRegex(@"^(.+?)\s+at\s+(-?\d+,-?\d+)(?:\s+(.+))?$")]
    private static partial Regex FrameLine { get; }

    /// <summary>Whether a drawing already has a line for a frame that is left out.</summary>
    public bool IsOff(string drawing, Frame frame) => off.Exists(o => o.Frame == frame.Name && IsPath(o.Drawing, drawing) && IsPath(o.Source, frame.Source));

    static bool IsPath(string a, string b) => Path.GetFullPath(a).Equals(Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    public static bool IsFrameList(string path) => path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);

    public static FrameList Load(string path, ReadFiles files) => File.Exists(path) ? new(File.ReadAllText(path), path, files) : throw new CliError($"file not found: {path}");

    FrameList(string text, string path, ReadFiles files)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        (Drawing Drawing, string Source)? drawing = null;
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var (line, content) = (i + 1, lines[i].Trim());
            if (content == "") continue;
            if (content.StartsWith(Off, StringComparison.Ordinal))
            {
                if (drawing is { } above && FrameLine.Match(content[Off.Length..].Trim()) is { Success: true } left) off.Add((Path.Combine(folder, above.Drawing.Text), above.Source, left.Groups[1].Value));
                continue;
            }
            try
            {
                if (content.StartsWith(Header, StringComparison.Ordinal))
                {
                    var on = content.LastIndexOf(" on ", StringComparison.Ordinal);
                    if (on < Header.Length) throw new CliError($"expected {HeaderForm}");
                    var name = content[Header.Length..on].Trim();
                    drawing = (Drawing.Parse(name, folder, files), Path.Combine(folder, content[(on + 4)..].Trim()));
                    continue;
                }
                if (drawing is not { } current) throw new CliError($"expected {HeaderForm}");
                var match = FrameLine.Match(content);
                if (!match.Success || Box.TryParsePoint(match.Groups[2].Value) is not var (x, y)) throw new CliError("expected \"<frame> at x,y\", such as \"WalkDown/0 at 0,-6\", or \"32,0,32,48 at 0,-6\" for a box of a picture");
                var frame = match.Groups[1].Value;
                if (Frame.Find($"{current.Source}{(Animation.IsAnimation(current.Source) ? "#" : ":")}{frame}", files) is not [var only]) throw new CliError($"{frame} is more than one frame; give each its own line");
                if (Entries.Find(e => e.Frame.IsSame(only)) is { } other) throw new CliError($"{frame} already is on line {other.Line}");
                Entries.Add(new(line, current.Drawing, only, x, y, match.Groups[3] is { Success: true } label ? label.Value : only.Label));
            }
            catch (CliError e) { throw Grid.Error(path, line, e.Message); }
        }
        if (Entries.Count == 0) throw new CliError($"{path} has no frames");
    }

    /// <summary>Adds lines to the end of a file, or makes it. What is already there stays as it is.</summary>
    /// <param name="frames">With whether to leave the frame out until someone deletes the "#".</param>
    public static void Append(string path, string drawing, IEnumerable<(Frame Frame, int X, int Y, bool IsOff)> frames)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var old = File.Exists(path) ? File.ReadAllText(path) : "";
        var newLine = old.Contains("\r\n") ? "\r\n" : "\n";
        if (old != "" && !old.EndsWith('\n')) old += newLine;
        var last = old.Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.StartsWith(Header, StringComparison.Ordinal));
        foreach (var (frame, x, y, isOff) in frames)
        {
            var header = $"{Header}{Relative(drawing)} on {Relative(frame.Source)}";
            if (header != last) old += $"{(old == "" ? "" : newLine)}{header}{newLine}{newLine}";
            last = header;
            old += $"{(isOff ? $"{Off} " : "")}{frame.Name} at {x},{y}{newLine}";
        }
        File.WriteAllText(path, old);

        // The "#" and ":" after the file name are no part of a path, but come through unchanged.
        string Relative(string text) => Path.GetRelativePath(folder, text).Replace('\\', '/');
    }
}
