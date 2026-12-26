namespace PngCli;

/// <summary>What a command was asked to read: a file, or one layer of a sprite, and the box of it to use.</summary>
/// <param name="Image">The whole image. A layer's is as big as its sprite.</param>
/// <param name="Characters">The characters a sprite gives its colors; empty for other files.</param>
record Picture(string File, Image Image, Box Box, Dictionary<uint, char> Characters)
{
    /// <summary>Where the file name ends and "#layer" or ":x,y,w,h" can start, or -1 when there is no known extension.</summary>
    public static int FileEnd(string text)
    {
        var layer = text.LastIndexOf(Sprite.Extension + "#", StringComparison.OrdinalIgnoreCase);
        return layer >= 0 ? layer + Sprite.Extension.Length
            : new[] { ".png", Sprite.Extension, SpriteSheet.Extension }.Max(e => text.LastIndexOf(e, StringComparison.OrdinalIgnoreCase) is >= 0 and var i ? i + e.Length : -1);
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

    /// <param name="text">What Split reads.</param>
    /// <param name="box">The value of the command's --box, another way to write the box.</param>
    public static Picture Read(string text, string? box = null)
    {
        var (file, layer, given) = Split(text);
        if (given != null && box != null) throw new CliError($"give the box once, as --box or after the file: {text}");
        box ??= given;

        var sprite = Sprite.IsSprite(file) ? Sprite.Load(file) : null;
        var image = sprite == null ? Image.Read(file) : layer == null ? sprite.Draw() : sprite.Draw(sprite.Layer(layer));
        var area = box == null ? image.Whole : Box.Parse(box);
        area.CheckInside(image, file);
        return new(file, image, area, sprite?.Characters() ?? []);
    }
}
