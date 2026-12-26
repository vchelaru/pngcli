namespace PngCli;

/// <summary>Something drawn once to put on frames, in front of their art, behind it, or partly both.</summary>
/// <param name="File">The image as it was given.</param>
/// <param name="Options">What "follow" was given to say what is behind, with a space in front, or nothing.</param>
/// <param name="Picture">All of it.</param>
/// <param name="Back">What goes behind the art, as big as the picture's image.</param>
record Drawing(string File, string Options, Picture Picture, Image? Back, Image? Front)
{
    const string Behind = " --behind", Around = " --around ";

    /// <summary>How a .frames file writes it, such as "pack.sprite around base".</summary>
    public string Text => File + Options.Replace(" --", " ");

    public static string OptionsOf(bool isBehind, string? around) => !isBehind ? around == null ? "" : Around + around
        : around == null ? Behind : throw new CliError("give --behind when all of the drawing goes behind the art, or --around <layer> when some layers do, not both");

    /// <param name="text">What Text returns.</param>
    /// <param name="folder">What its path is relative to.</param>
    public static Drawing Parse(string text, string folder, ReadFiles files)
    {
        var words = Grid.Words(text);
        var options = words is [.., _, "behind"] ? Behind : words is [.., _, "around", var layer] ? Around + layer : "";
        return Read(options == "" ? text : text[..text.LastIndexOf(options.TrimStart(' ', '-').Split(' ')[0], StringComparison.Ordinal)].TrimEnd(), options, folder, files);
    }

    public static Drawing Read(string file, string options, string folder, ReadFiles files)
    {
        var path = Path.Combine(folder, file);
        if (options.StartsWith(Around, StringComparison.Ordinal))
        {
            var (spriteFile, one, box) = Picture.Split(path);
            if (!Sprite.IsSprite(spriteFile) || one != null) throw new CliError($"\"around\" needs a {Sprite.Extension} with the character as one of its layers, and not only one layer: {file}");
            var sprite = Sprite.Load(spriteFile);
            var character = sprite.Layers.IndexOf(sprite.Layer(options[Around.Length..]));
            SpriteLayer[] back = [.. sprite.Layers.Take(character).Where(l => !l.Hidden)], front = [.. sprite.Layers.Skip(character + 1).Where(l => !l.Hidden)];
            var all = sprite.Draw([.. back, .. front]);
            var area = box == null ? all.Whole : Box.Parse(box);
            area.CheckInside(all, spriteFile);
            return new(file, options, new(spriteFile, all, area, []), sprite.Draw(back), sprite.Draw(front));
        }
        var picture = Picture.Read(path, files: files);
        return options == Behind ? new(file, options, picture, picture.Image, null) : new(file, options, picture, null, picture.Image);
    }
}
