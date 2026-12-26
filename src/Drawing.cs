namespace PngCli;

/// <summary>Something drawn once to put on frames, in front of their art, behind it, or partly both.</summary>
/// <param name="File">The image as it was given, or the name of a point.</param>
/// <param name="Options">What "follow" was given to say what is behind and which way round it is, with a space in front, or nothing.</param>
/// <param name="Picture">All of it.</param>
/// <param name="Back">What goes behind the art, as big as the picture's image.</param>
record Drawing(string File, string Options, Picture Picture, Image? Back, Image? Front)
{
    const string Behind = " --behind", Around = " --around ", InGame = " --in-game";

    /// <summary>How a .frames file starts a drawing, and a point.</summary>
    public const string Header = "drawing ", PointHeader = "point ";

    /// <summary>Whether it only marks a place in each frame, such as a hand, for drawings to go to.</summary>
    public bool IsPoint { get; init; }

    /// <summary>Whether it is drawn and placed the way the game shows a frame, and not as the frame is on the sheet.</summary>
    public bool IsInGame => Options.EndsWith(InGame, StringComparison.Ordinal);

    /// <summary>How a .frames file writes it, such as "pack.sprite around base".</summary>
    public string Text => File + Options.Replace(" --", " ");

    public static string OptionsOf(bool isBehind, string? around, bool isInGame) => (!isBehind ? around == null ? "" : Around + around
        : around == null ? Behind : throw new CliError("give --behind when all of the drawing goes behind the art, or --around <layer> when some layers do, not both")) + (isInGame ? InGame : "");

    /// <param name="text">What Text returns.</param>
    /// <param name="folder">What its path is relative to.</param>
    public static Drawing Parse(string text, string folder, ReadFiles files)
    {
        var (rest, inGame) = Ending(text, "in-game") is { } before ? (before, InGame) : (text, "");
        var options = Grid.Words(rest) is [.., _, "around", var layer] ? Around + layer : Ending(rest, "behind") != null ? Behind : "";
        return Read(options == "" ? rest : rest[..rest.LastIndexOf(options.TrimStart(' ', '-').Split(' ')[0], StringComparison.Ordinal)].TrimEnd(), options + inGame, folder, files);
    }

    /// <summary>A point, from the text after its header.</summary>
    public static Drawing ParsePoint(string text) => Ending(text, "in-game") is { } name ? Point(name, isInGame: true) : Point(text, isInGame: false);

    public static Drawing Point(string name, bool isInGame)
    {
        if (!char.IsAsciiLetter(name.FirstOrDefault()) || name.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_'))) throw new CliError($"the name of a point is one word of letters, digits, - and _ that starts with a letter, such as \"hand\": \"{name}\"");
        // Only seen in a preview of the points.
        var dot = new Image(1, 1, [255, 0, 255, 255]);
        return new(name, isInGame ? InGame : "", new(name, dot, dot.Whole, []), null, dot) { IsPoint = true };
    }

    /// <summary>What is in front of a last word, or null when it ends in another.</summary>
    static string? Ending(string text, string word) => Grid.Words(text) is [.., _, var last] && last == word ? text.TrimEnd()[..^word.Length].TrimEnd() : null;

    /// <summary>The drawing as it is on the sheet when its corner goes at a place in a frame, and that place there.</summary>
    public (Drawing Drawing, int X, int Y) On(Frame frame, int x, int y)
    {
        if (!IsInGame || frame.Turn.IsNone) return (this, x, y);
        var box = Picture.Box;
        var place = frame.Turn.ToSheet(box with { Left = x + box.Left - Picture.Anchor.X, Top = y + box.Top - Picture.Anchor.Y }, frame.Size.Width, frame.Size.Height);
        var image = frame.Turn.ToSheet(Picture.Image.Part(box));
        return (this with { Picture = Picture with { Image = image, Box = image.Whole, Origin = (0, 0), Anchor = (0, 0) }, Back = Turned(Back), Front = Turned(Front) }, place.Left, place.Top);

        Image? Turned(Image? part) => part == null ? null : frame.Turn.ToSheet(part.Part(box));
    }

    public static Drawing Read(string file, string options, string folder, ReadFiles files)
    {
        var path = Path.Combine(folder, file);
        var side = options.EndsWith(InGame, StringComparison.Ordinal) ? options[..^InGame.Length] : options;
        if (side.StartsWith(Around, StringComparison.Ordinal))
        {
            var (spriteFile, one, box) = Picture.Split(path);
            if (!Sprite.IsSprite(spriteFile) || one != null) throw new CliError($"\"around\" needs a {Sprite.Extension} with the character as one of its layers, and not only one layer: {file}");
            var sprite = Sprite.Load(spriteFile);
            var character = sprite.Layers.IndexOf(sprite.Layer(side[Around.Length..]));
            SpriteLayer[] back = [.. sprite.Layers.Take(character).Where(l => !l.Hidden)], front = [.. sprite.Layers.Skip(character + 1).Where(l => !l.Hidden)];
            return new(file, options, Picture.Of(spriteFile, sprite, sprite.DrawAll([.. back, .. front]), box), sprite.DrawAll(back), sprite.DrawAll(front));
        }
        var picture = Picture.Read(path, files: files, all: true);
        return side == Behind ? new(file, options, picture, picture.Image, null) : new(file, options, picture, null, picture.Image);
    }
}
