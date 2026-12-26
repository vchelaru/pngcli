namespace PngCli;

/// <summary>What a command was asked to read: a file, one layer of a sprite or one frame of an animation, and the box of it to use.</summary>
/// <param name="File">The file the pixels are in; for a frame, that is the image and not the animation.</param>
/// <param name="Image">The whole image. A layer's is as big as its sprite.</param>
/// <param name="Characters">The characters a sprite gives its colors; empty for other files.</param>
record Picture(string File, Image Image, Box Box, Dictionary<uint, char> Characters)
{
    /// <summary>Where 0,0 of the file is in the image. Layers of a sprite can start left of that and above.</summary>
    public (int X, int Y) Origin { get; init; }

    readonly (int X, int Y)? anchor;

    /// <summary>What goes at the x,y that a command is given for this: the corner of the box, or 0,0 of a file without one.</summary>
    public (int X, int Y) Anchor { get => anchor ?? (Box.Left, Box.Top); init => anchor = value; }

    /// <summary>The size from there on.</summary>
    public (int Width, int Height) Size => (Box.Right - Anchor.X, Box.Bottom - Anchor.Y);

    /// <summary>A sprite's layers with everything that starts left of it or above.</summary>
    /// <param name="box">Counted in the sprite. Null for all of it.</param>
    public static Picture Of(string file, Sprite sprite, Image image, string? box)
    {
        var origin = (X: -sprite.Area.Left, Y: -sprite.Area.Top);
        var area = image.Whole;
        if (box != null)
        {
            var given = Box.Parse(box);
            if (!sprite.Area.Holds(given)) given.CheckInside(new(sprite.Width, sprite.Height), file);
            area = given with { Left = given.Left + origin.X, Top = given.Top + origin.Y };
        }
        return new(file, image, area, sprite.Characters()) { Origin = origin, Anchor = box == null ? origin : (area.Left, area.Top) };
    }

    /// <summary>Where the file name ends and "#layer" or ":x,y,w,h" can start, or -1 when there is no known extension.</summary>
    public static int FileEnd(string text)
    {
        // Frames of an animation, such as hero.achj#WalkDown/0, can only be followed by "@x,y".
        if (new[] { ".achj", ".achx" }.Max(e => text.LastIndexOf(e, StringComparison.OrdinalIgnoreCase)) is >= 0 and var animation) return animation + 5;
        var layer = text.LastIndexOf(Sprite.Extension + "#", StringComparison.OrdinalIgnoreCase);
        return layer >= 0 ? layer + Sprite.Extension.Length
            : new[] { ".png", Sprite.Extension, SpriteSheet.Extension }.Max(e => text.LastIndexOf(e, StringComparison.OrdinalIgnoreCase) is >= 0 and var i ? i + e.Length : -1);
    }

    /// <summary>Whether a text names a file that Read takes, and not a grid.</summary>
    public static bool IsKnown(string text) => FileEnd(text) >= 0;

    public static Picture Of(AnimationFrame frame, string animation, ReadFiles files)
    {
        try
        {
            var image = files.Image(frame.Image);
            if (frame.Box.Width < 1 || frame.Box.Height < 1) throw new CliError($"its box {frame.Box} is empty");
            frame.Box.CheckInside(image, frame.Image);
            return new(frame.Image, image, frame.Box, []);
        }
        catch (CliError e) { throw new CliError($"{animation} frame {frame.Name}: {e.Message}"); }
    }

    /// <param name="text">A file, then "#layer" and ":x,y,w,h", both optional.</param>
    public static (string File, string? Layer, string? Box) Split(string text)
    {
        var end = System.IO.File.Exists(text) ? text.Length : FileEnd(text) is >= 0 and var known ? known : text.Length;
        var (file, rest) = (text[..end], text[end..]);
        string? layer = null;
        if (rest.StartsWith('#'))
        {
            var colon = rest.IndexOf(':');
            (layer, rest) = colon < 0 ? (rest[1..], "") : (rest[1..colon], rest[colon..]);
            if (!Sprite.IsSprite(file)) throw new CliError($"{file} has no layers; only a {Sprite.Extension} does");
        }
        if (rest != "" && rest[0] != ':') throw new CliError($"expected {file}{(Sprite.IsSprite(file) ? "#layer" : "")}:x,y,w,h, with what follows the file optional: {text}");
        return (file, layer, rest == "" ? null : rest[1..]);
    }

    /// <param name="text">What Split reads, or an animation, then "#chain/number".</param>
    /// <param name="box">The value of the command's --box, another way to write the box.</param>
    /// <param name="files">Where to keep the file for reading it again. Its image must then not be drawn on.</param>
    /// <param name="all">Whether layers of a sprite can start left of it or above. The caller then has to use Anchor and Origin.</param>
    public static Picture Read(string text, string? box = null, ReadFiles? files = null, bool all = false)
    {
        files ??= new();
        if (Animation.FileEnd(text) is >= 0 and var animation)
        {
            if (box != null) throw new CliError($"a frame has its own box; leave out --box: {text}");
            var frames = files.Animation(text[..animation]).Find(text[animation..].TrimStart('#'));
            return frames is [var only] ? Of(only, text[..animation], files)
                : throw new CliError($"{text} is {frames.Length} frames; pick one, such as {text[..animation]}#{frames[0].Name}");
        }
        var (file, layer, given) = Split(text);
        if (given != null && box != null) throw new CliError($"give the box once, as --box or after the file: {text}");
        box ??= given;

        var sprite = Sprite.IsSprite(file) ? Sprite.Load(file) : null;
        if (all && sprite != null) return Of(file, sprite, sprite.DrawAll(layer != null ? [sprite.Layer(layer)] : [.. sprite.Layers.Where(l => !l.Hidden)]), box);
        var image = sprite == null ? files.Image(file) : layer == null ? sprite.Draw() : sprite.Draw(sprite.Layer(layer));
        var area = box == null ? image.Whole : Box.Parse(box);
        area.CheckInside(image, file);
        return new(file, image, area, sprite?.Characters() ?? []);
    }

    /// <summary>One picture, all sprites of a sheet file, or all pictures in a folder and its folders.</summary>
    public static IEnumerable<(string Name, Picture Picture)> ReadAll(string text, ReadFiles? files = null) =>
        SpriteSheet.IsSheet(text) ? SpriteSheet.Load(text).Images.Select(i => (i.File, new Picture(Path.Combine(Path.GetDirectoryName(text)!, i.File), i.Image, i.Image.Whole, [])))
            : Directory.Exists(text) ? InFolder(text).Select(f => (f, Read(f, files: files, all: true)))
            : [(text, Read(text, files: files, all: true))];

    /// <summary>What ReadAll reads, or frames of an animation.</summary>
    /// <param name="asShown">Whether frames are turned the way the game shows them.</param>
    public static IEnumerable<(string Name, Picture Picture)> ReadEach(string text, ReadFiles files, bool asShown = false) =>
        Animation.FileEnd(text) >= 0 ? Frame.Find(text, files).Select(f => (f.Text, asShown ? f.AsShown : f.Picture)) : ReadAll(text, files);

    static string[] InFolder(string folder)
    {
        var files = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Where(f => Sprite.IsSprite(f) || f.EndsWith(".png", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal).ToArray();
        return files.Length > 0 ? files : throw new CliError($"no {Sprite.Extension} or .png files in {folder}");
    }

    /// <summary>The names without their folders, or as they are when that would make two the same.</summary>
    public static string[] ShortNames(string[] names)
    {
        string[] shorter = [.. names.Select(n => n[(n[..Math.Max(0, FileEnd(n))].LastIndexOfAny(['/', '\\']) + 1)..])];
        return shorter.Distinct().Count() == names.Distinct().Count() ? shorter : names;
    }
}
