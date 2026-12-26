using System.Text.RegularExpressions;

namespace PngCli;

/// <summary>
/// A .frames file as text: a drawing, what it goes on, then a line for each frame of that with the drawing's place in it. More drawings can follow, each with
/// its own frames. A point, such as a hand, is written the same way, and drawings can then go to it instead of to a place of their own.
/// </summary>
partial class FrameList
{
    public const string Extension = ".frames";
    const string Header = Drawing.Header, PointHeader = Drawing.PointHeader, FromHeader = "points from ",
        HeaderForm = "\"drawing <image> on <animation or picture>\", such as \"drawing head.sprite#hat on hero.achj\", or \"point <name> on <animation or picture>\"";

    /// <summary>In front of a line that is left out, such as a frame that the drawing may not fit.</summary>
    const string Off = "#";

    /// <param name="X">Where the anchor of the drawing's picture goes in the frame.</param>
    /// <param name="Label">What to call the frame in a picture.</param>
    /// <param name="Given">The place that the file or the command said, which for a drawing in game direction is not X,Y on the sheet.</param>
    public record Entry(int Line, Drawing Drawing, Frame Frame, int X, int Y, string Label, (int X, int Y) Given)
    {
        public static Entry At(int line, Drawing drawing, Frame frame, (int X, int Y) place, string label) =>
            drawing.On(frame, place.X, place.Y) is var (turned, x, y) ? new(line, turned, frame, x, y, label, place) : throw new InvalidOperationException();

        /// <summary>The place, with which way round it is counted when that isn't as on the sheet.</summary>
        public string Place => $"{Given.X},{Given.Y}{(Drawing.IsInGame ? " in-game" : "")}";

        /// <summary>The visible part of the drawing, in the frame.</summary>
        public Box Visible { get; } = Drawing.Picture.Image.Visible(Drawing.Picture.Box) is { } box
            ? box with { Left = box.Left - Drawing.Picture.Anchor.X + X, Top = box.Top - Drawing.Picture.Anchor.Y + Y } : throw new CliError($"nothing is visible in {Drawing.Text}");

        /// <summary>That part in the drawing's image.</summary>
        public Box Shown => Visible with { Left = Visible.Left - X + Drawing.Picture.Anchor.X, Top = Visible.Top - Y + Drawing.Picture.Anchor.Y };

        /// <summary>Draws the part that goes behind the art, or the one in front of it.</summary>
        /// <param name="left">Where the frame's left edge is in the target.</param>
        public void Paint(Image target, int left, int top, bool isBack)
        {
            if ((isBack ? Drawing.Back : Drawing.Front) is not { } image) return;
            for (var y = Visible.Top; y < Visible.Bottom; y++)
                for (var x = Visible.Left; x < Visible.Right; x++)
                {
                    var drawn = image.At(Shown.Left + x - Visible.Left, Shown.Top + y - Visible.Top);
                    var art = target.At(left + x, top + y);
                    if (drawn[3] == 0) continue;
                    if (!isBack) { Sprite.Blend(art, drawn); continue; }
                    byte[] pixel = [.. drawn];
                    if (art[3] != 0) Sprite.Blend(pixel, art);
                    pixel.CopyTo(art);
                }
        }
    }

    /// <summary>A frame with all of its drawings, the first at the back.</summary>
    public record DrawnFrame(Entry[] Entries)
    {
        public Frame Frame => Entries[0].Frame;
        public int Line => Entries[0].Line;
        public string Label => Entries.Select(e => e.Label).FirstOrDefault(l => l != Frame.Label, Frame.Label);

        /// <summary>Everything drawn, in the frame.</summary>
        public Box Visible { get; } = Box.Around(Entries.Select(e => e.Visible));

        /// <summary>The same for frames with the same drawings in the same places.</summary>
        public string Look { get; } = string.Join('\n', Entries.Select(e => $"{e.Drawing.Text} at {e.Visible}{(e.Drawing.IsInGame ? e.Frame.Turn : default)}"));

        /// <param name="left">Where the frame's left edge is in the target.</param>
        public void Paint(Image target, int left, int top)
        {
            foreach (var entry in Entries.Reverse()) entry.Paint(target, left, top, isBack: true);
            foreach (var entry in Entries) entry.Paint(target, left, top, isBack: false);
        }
    }

    public List<Entry> Entries { get; } = [];

    /// <summary>The points, each with the frame it is in. X,Y is the pixel on the sheet.</summary>
    public List<Entry> Points { get; } = [];

    public List<DrawnFrame> Frames { get; } = [];
    readonly List<Entry> pointsFrom = [];
    readonly List<(string Drawing, string Source, string Frame)> off = [];
    readonly string folder;

    /// <summary>A frame, then the drawing's place in it or a point and maybe how far from that, and maybe a name.</summary>
    [GeneratedRegex(@"^(?<frame>.+?)\s+at\s+(?:(?<at>-?\d+,-?\d+)|(?<point>[A-Za-z][\w-]*)(?:\s+(?<at>-?\d+,-?\d+))?)(?:\s+(?<label>.+))?$")]
    private static partial Regex FrameLine { get; }

    /// <summary>Whether a drawing already has a line for a frame that is left out.</summary>
    public bool IsOff(Drawing drawing, Frame frame) => off.Exists(o => Animation.IsFor(o.Frame, frame.Name) && o.Drawing == (drawing.IsPoint ? PointHeader + drawing.File : Path.GetFullPath(drawing.Text).ToUpperInvariant()) && IsPath(o.Source, frame.Source));

    /// <summary>The frames that have a drawing.</summary>
    /// <param name="drawing">With its path relative to the current folder.</param>
    public List<Entry> EntriesOf(Drawing drawing) => [.. drawing.IsPoint ? Points.Where(p => p.Drawing.File == drawing.File) : Entries.Where(e => IsPath(TextOf(e.Drawing), drawing.Text))];

    /// <summary>What a command can be given for a drawing in the file.</summary>
    public string TextOf(Drawing drawing) => Path.Combine(folder, drawing.Text);

    static bool IsPath(string a, string b) => Path.GetFullPath(a).Equals(Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    public static bool IsFrameList(string path) => path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);

    /// <param name="withPoints">Whether a file that has only points is fine too.</param>
    public static FrameList Load(string path, ReadFiles files, bool withPoints = false)
    {
        var list = Load(path, files, []);
        if (list.Entries.Count == 0 && !(withPoints && list.Points.Count > 0)) throw new CliError($"{path} has no frames{(list.Points.Count > 0 ? " with a drawing, only points; add a line such as \"drawing hat.sprite on <animation>\" and below it \"<frame> at <point>\", or look at the points with \"preview --frames\"" : "")}");
        return list;
    }

    /// <param name="open">The files that are being read, each because of the one before.</param>
    static FrameList Load(string path, ReadFiles files, string[] open) => !File.Exists(path) ? throw new CliError($"file not found: {path}")
        : open.Any(o => IsPath(o, path)) ? throw new CliError($"{path} takes points from itself") : new(File.ReadAllText(path), path, files, open);

    FrameList(string text, string path, ReadFiles files, string[] open)
    {
        folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        // A drawing can go to a point that is further down.
        Read(text, path, files, open, isForPoints: true);
        Read(text, path, files, open, isForPoints: false);
        foreach (var entry in Entries)
            if (!Frames.Exists(f => f.Frame.IsSame(entry.Frame))) Frames.Add(new([.. Entries.Where(e => e.Frame.IsSame(entry.Frame))]));
    }

    void Read(string text, string path, ReadFiles files, string[] open, bool isForPoints)
    {
        (Drawing Drawing, string Source)? drawing = null;
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var (line, content) = (i + 1, lines[i].Trim());
            if (content == "") continue;
            if (content.StartsWith(Off, StringComparison.Ordinal))
            {
                if (drawing is { } above && FrameLine.Match(content[Off.Length..].Trim()) is { Success: true } left && isForPoints == above.Drawing.IsPoint) off.Add((KeyOf(above.Drawing), above.Source, left.Groups["frame"].Value));
                continue;
            }
            try
            {
                if (content.StartsWith(FromHeader, StringComparison.Ordinal))
                {
                    if (isForPoints) pointsFrom.AddRange(Load(Path.Combine(folder, content[FromHeader.Length..].Trim()), files, [.. open, path]) is var other ? [.. other.Points, .. other.pointsFrom] : []);
                    drawing = null;
                    continue;
                }
                if (new[] { Header, PointHeader }.FirstOrDefault(h => content.StartsWith(h, StringComparison.Ordinal)) is { } header)
                {
                    var on = content.LastIndexOf(" on ", StringComparison.Ordinal);
                    if (on < header.Length) throw new CliError($"expected {HeaderForm}");
                    var name = content[header.Length..on].Trim();
                    drawing = (header == PointHeader ? Drawing.ParsePoint(name) : Drawing.Parse(name, folder, files), Path.Combine(folder, content[(on + 4)..].Trim()));
                    continue;
                }
                if (drawing is not { } current) throw new CliError($"expected {HeaderForm}");
                var match = FrameLine.Match(content);
                (int X, int Y) place = default;
                if (!match.Success || (match.Groups["at"] is { Success: true } at && (Box.TryParsePoint(at.Value) is { } parsed ? place = parsed : ((int, int)?)null) == null))
                    throw new CliError("expected \"<frame> at x,y\", such as \"WalkDown/0 at 0,-6\", or \"32,0,32,48 at 0,-6\" for a box of a picture, or \"<frame> at <point> x,y\" to count from a point");
                if (current.Drawing.IsPoint != isForPoints) continue;
                var point = match.Groups["point"] is { Success: true } named ? named.Value : null;
                if (point != null && isForPoints) throw new CliError($"a point has a place of its own, as x,y, and not {point}");
                var frame = match.Groups["frame"].Value;
                var all = isForPoints ? Points : Entries;
                // One line can be for several frames, such as Walk*/0.
                foreach (var one in Frame.Find($"{current.Source}{(Animation.IsAnimation(current.Source) ? "#" : ":")}{frame}", files))
                {
                    if (all.Find(e => e.Frame.IsSame(one) && (isForPoints ? e.Drawing.File == current.Drawing.File : e.Drawing.Text == current.Drawing.Text)) is { } other)
                        throw new CliError($"{one.Name} already is on line {other.Line} with this {(isForPoints ? "point" : "drawing")}");
                    var from = point == null ? (0, 0) : PlaceOf(point, one, current.Drawing.IsInGame);
                    all.Add(Entry.At(line, current.Drawing, one, (from.Item1 + place.X, from.Item2 + place.Y), match.Groups["label"] is { Success: true } label ? label.Value : one.Label));
                }
            }
            catch (CliError e) { throw Grid.Error(path, line, e.Message); }
        }
    }

    /// <summary>Where a point is in a frame.</summary>
    /// <param name="isInGame">Whether to count as the game shows the frame.</param>
    (int X, int Y) PlaceOf(string point, Frame frame, bool isInGame)
    {
        var named = Points.Concat(pointsFrom).Where(p => p.Drawing.File == point).ToArray();
        if (Array.Find(named, p => p.Frame.IsSame(frame)) is { } own) return Count(InGame(own));
        // The points of another animation are for the frames with the same name, such as those of a second character. A box that got bigger has another offset.
        if (pointsFrom.Find(p => p.Drawing.File == point && p.Frame.Name == frame.Name) is { } other && InGame(other) is var (x, y))
            return Count(((int)Math.Floor(x + other.Frame.Corner.X - frame.Corner.X), (int)Math.Floor(y + other.Frame.Corner.Y - frame.Corner.Y)));
        throw new CliError(named.Length == 0 ? $"there is no point \"{point}\"; add \"point {point} on <animation>\" with its place in each frame, or \"{FromHeader}<file>{Extension}\""
            : $"point \"{point}\" has no place in {frame.Name}, only in {string.Join(", ", named.Select(p => p.Frame.Name).Distinct())}");

        static (int X, int Y) InGame(Entry entry) => entry.Frame.Turn.ToGame(new(entry.X, entry.Y, 1, 1), entry.Frame.Picture.Box.Width, entry.Frame.Picture.Box.Height) is var box ? (box.Left, box.Top) : default;
        (int X, int Y) Count((int X, int Y) inGame) => isInGame ? inGame : frame.Turn.ToSheet(new(inGame.X, inGame.Y, 1, 1), frame.Size.Width, frame.Size.Height) is var box ? (box.Left, box.Top) : default;
    }

    /// <summary>What says that a line that is left out is for a drawing or a point.</summary>
    string KeyOf(Drawing drawing) => drawing.IsPoint ? PointHeader + drawing.File : Path.GetFullPath(TextOf(drawing)).ToUpperInvariant();

    /// <summary>Adds lines to the end of a file, or makes it. What is already there stays as it is.</summary>
    /// <param name="frames">With whether to leave the frame out until someone deletes the "#".</param>
    /// <param name="drawing">What Drawing.Text returns.</param>
    public static void Append(string path, string drawing, IEnumerable<(Frame Frame, int X, int Y, bool IsOff)> frames, bool isPoint = false)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var old = File.Exists(path) ? File.ReadAllText(path) : "";
        var newLine = old.Contains("\r\n") ? "\r\n" : "\n";
        if (old != "" && !old.EndsWith('\n')) old += newLine;
        var last = old.Split('\n').Select(l => l.Trim()).LastOrDefault(l => new[] { Header, PointHeader, FromHeader }.Any(h => l.StartsWith(h, StringComparison.Ordinal)));
        foreach (var (frame, x, y, isOff) in frames)
        {
            var header = $"{(isPoint ? PointHeader + drawing : Header + Relative(drawing))} on {Relative(frame.Source)}";
            if (header != last) old += $"{(old == "" ? "" : newLine)}{header}{newLine}{newLine}";
            last = header;
            old += $"{(isOff ? $"{Off} " : "")}{frame.Name} at {x},{y}{newLine}";
        }
        File.WriteAllText(path, old);

        // The "#" and ":" after the file name are no part of a path, but come through unchanged.
        string Relative(string text) => Path.GetRelativePath(folder, text).Replace('\\', '/');
    }
}
