namespace PngCli;

/// <summary>Files already read by a command, so that forty frames of a sheet decode it once. Nothing may draw on the images in it.</summary>
class ReadFiles
{
    readonly Dictionary<string, Image> images = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Animation> animations = new(StringComparer.OrdinalIgnoreCase);

    public Image Image(string path) => images.TryGetValue(path, out var image) ? image : images[path] = PngCli.Image.Read(path);

    public Animation Animation(string path) => animations.TryGetValue(path, out var animation) ? animation : animations[path] = new(path);
}

/// <summary>One frame of an animation, or any other picture that is used as a frame.</summary>
/// <param name="Source">The animation, or the picture without its box.</param>
/// <param name="Name">What it is in there, such as WalkDown/0, or its box.</param>
/// <param name="Turn">How the game turns it. The picture is as on the sheet.</param>
/// <param name="X">The offset of its middle in the game, with y up.</param>
/// <param name="Seconds">How long the game shows it, or 0 when that isn't known.</param>
record Frame(string Source, string Name, Picture Picture, Turn Turn = default, decimal X = 0, decimal Y = 0, decimal Seconds = 0)
{
    /// <summary>The size in the game.</summary>
    public (int Width, int Height) Size => Turn.Diagonal ? (Picture.Box.Height, Picture.Box.Width) : (Picture.Box.Width, Picture.Box.Height);

    /// <summary>The top-left corner in the game, with y down.</summary>
    public (decimal X, decimal Y) Corner => (X - Size.Width / 2m, -Y - Size.Height / 2m);

    /// <summary>Its picture as the game shows it.</summary>
    public Picture AsShown => Turn.IsNone ? Picture : Turn.ToGame(Picture.Image.Part(Picture.Box)) is var image ? Picture with { Image = image, Box = image.Whole } : Picture;

    /// <summary>What a command can be given to read it again.</summary>
    public string Text => Name.Contains('/') ? $"{Source}#{Name}" : $"{Source}:{Name}";

    /// <summary>What to call it for people: a file that is one frame by its name, and any other as it is in its source.</summary>
    public string Label => !Name.Contains('/') && Picture.Box == Picture.Image.Whole ? Path.GetFileNameWithoutExtension(Source) : Name;

    public bool IsSame(Frame other) => Name == other.Name && Path.GetFullPath(Source).Equals(Path.GetFullPath(other.Source), StringComparison.OrdinalIgnoreCase);

    /// <param name="text">Frames of an animation, such as hero.achj#Walk*, or one picture with an optional box.</param>
    public static Frame[] Find(string text, ReadFiles files)
    {
        if (Animation.FileEnd(text) is >= 0 and var end)
            return [.. files.Animation(text[..end]).Find(text[end..].TrimStart('#')).Select(f => new Frame(text[..end], f.Name, Picture.Of(f, text[..end], files), f.Turn, f.X, f.Y, f.Seconds))];
        var picture = Picture.Read(text, files: files);
        var colon = text.LastIndexOf(':');
        return [new(colon >= 0 && text.AsSpan(colon).Count(',') == 3 ? text[..colon] : text, $"{picture.Box}", picture)];
    }
}
