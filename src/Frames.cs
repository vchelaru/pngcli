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
/// <param name="IsFlipped">Whether the game shows it mirrored or turned. The picture is not.</param>
record Frame(string Source, string Name, Picture Picture, bool IsFlipped = false)
{
    /// <summary>What a command can be given to read it again.</summary>
    public string Text => Name.Contains('/') ? $"{Source}#{Name}" : $"{Source}:{Name}";

    /// <summary>What to call it for people: a file that is one frame by its name, and any other as it is in its source.</summary>
    public string Label => !Name.Contains('/') && Picture.Box == Picture.Image.Whole ? Path.GetFileNameWithoutExtension(Source) : Name;

    public bool IsSame(Frame other) => Name == other.Name && Path.GetFullPath(Source).Equals(Path.GetFullPath(other.Source), StringComparison.OrdinalIgnoreCase);

    /// <param name="text">Frames of an animation, such as hero.achj#Walk*, or one picture with an optional box.</param>
    public static Frame[] Find(string text, ReadFiles files)
    {
        if (Animation.FileEnd(text) is >= 0 and var end)
            return [.. files.Animation(text[..end]).Find(text[end..].TrimStart('#')).Select(f => new Frame(text[..end], f.Name, Picture.Of(f, text[..end], files), f.FlipHorizontal || f.FlipVertical || f.FlipDiagonal))];
        var picture = Picture.Read(text, files: files);
        var colon = text.LastIndexOf(':');
        return [new(colon >= 0 && text.AsSpan(colon).Count(',') == 3 ? text[..colon] : text, $"{picture.Box}", picture)];
    }
}
