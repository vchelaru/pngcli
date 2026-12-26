namespace PngCli;

/// <summary>The text file that "boxes" suggests and "cut" takes: the background colors, a line for each sprite, and notes.</summary>
class BoxList
{
    /// <summary>Starts a line that is not a sprite.</summary>
    public const string Note = "note:";

    /// <summary>The colors of the "empty" line, or null when it has none.</summary>
    public uint[]? Empty { get; }
    public List<(string Where, string Name, Box Box)> Sprites { get; } = [];
    /// <summary>The boxes of notes such as "note: text 0,0,30,8".</summary>
    public List<Box> LeftOut { get; } = [];

    public BoxList(string file)
    {
        if (!File.Exists(file)) throw new CliError($"file not found: {file}");
        var lines = File.ReadAllLines(file);
        for (var i = 0; i < lines.Length; i++)
        {
            var (line, text) = (i + 1, lines[i].Trim());
            if (text == "") continue;
            if (text.StartsWith(Note, StringComparison.Ordinal))
            {
                if (Grid.Words(text) is [_, _, var place] && Box.TryParse(place) is { } left) LeftOut.Add(left);
                continue;
            }
            // A sprite can have that name too.
            if (Grid.Words(text) is [PngCli.Empty.Word, _, ..] and var words && words[1..].All(w => Grid.ParseColor(w) != null))
            {
                Empty ??= PngCli.Empty.Parse(string.Join(' ', words[1..]));
                continue;
            }
            var space = text.LastIndexOf(' ');
            if (space < 0) throw Grid.Error(file, line, $"expected \"<name> x,y,w,h\", such as \"head 0,0,32,48\": {text}");
            Box box;
            try { box = Box.Parse(text[(space + 1)..]); }
            catch (CliError e) { throw Grid.Error(file, line, e.Message); }
            Sprites.Add(($"line {line}", text[..space].Trim().Replace('\\', '/'), box));
        }
    }
}
