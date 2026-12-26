namespace PngCli;

/// <summary>A sheet as text: its size, then a line for each sprite with its file and where it goes.</summary>
class SpriteSheet
{
    public const string Extension = ".sheet";

    readonly int width, height;
    readonly List<(int Line, string File, Image Image, Box Box)> entries = [];

    /// <summary>Each file that is on it, once.</summary>
    public IEnumerable<(string File, Image Image)> Images => entries.Select(e => (e.File, e.Image)).DistinctBy(e => e.File);

    public static bool IsSheet(string path) => path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);

    public static SpriteSheet Load(string path) => File.Exists(path) ? new(path) : throw new CliError($"file not found: {path}");

    SpriteSheet(string path)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var images = new Dictionary<string, Image>();
        var lines = File.ReadAllLines(path);
        for (var i = 0; i < lines.Length; i++)
        {
            var (line, text) = (i + 1, lines[i].Trim());
            if (text == "") continue;
            if (width == 0)
            {
                if (Grid.Words(text) is not ["size", var size]) throw Grid.Error(path, line, "a sheet starts with its size, such as \"size 1024,1024\"");
                (width, height) = Image.ParseSize(size, path, line);
                continue;
            }

            var at = text.LastIndexOf(" at ", StringComparison.Ordinal);
            if (at < 0 || Box.TryParsePoint(text[(at + 4)..].Trim()) is not var (x, y)) throw Grid.Error(path, line, "expected \"<file> at x,y\", such as \"head.sprite at 0,0\"");
            var file = text[..at].Trim();
            if (!Sprite.IsSprite(file) && !file.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) throw Grid.Error(path, line, $"expected a {Sprite.Extension} or .png file: {file}");
            if (!images.TryGetValue(file, out var image))
            {
                try { images[file] = image = Image.Read(Path.Combine(folder, file)); }
                catch (CliError e) { throw Grid.Error(path, line, e.Message); }
            }
            var box = new Box(x, y, image.Width, image.Height);
            if (x < 0 || y < 0 || image.Width > width - x || image.Height > height - y) throw Grid.Error(path, line, $"{file} would take up {box}, outside the {width}x{height} sheet");
            if (entries.Find(e => e.Box.Overlaps(box)) is { Line: > 0 } other)
                throw Grid.Error(path, line, $"{file} would take up {box}, which overlaps {other.File} at {other.Box}, on line {other.Line}");
            entries.Add((line, file, image, box));
        }
        if (width == 0) throw new CliError($"{path} is empty; a sheet starts with its size, such as \"size 1024,1024\"");
    }

    public Image Draw()
    {
        var sheet = new Image(width, height);
        foreach (var (_, _, image, box) in entries) image.CopyTo(sheet, box.Left, box.Top);
        return sheet;
    }
}
