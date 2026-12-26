namespace PngCli;

/// <summary>A change to the pixels of one layer of a sprite file, or of a box of it, given as "art.sprite#layer:x,y,w,h".</summary>
class LayerEdit
{
    readonly string file;
    /// <summary>Null for a layer to add.</summary>
    readonly SpriteLayer? layer;
    readonly LayerPixels before;
    readonly List<string> colorLines = [];

    public string Name { get; }
    public Sprite Sprite { get; }
    /// <summary>The box that was asked for.</summary>
    public Box? Box { get; }
    public LayerPixels Pixels { get; }

    /// <param name="margin">Pixels of room around the sprite. Save refuses what is still visible there.</param>
    /// <param name="canAdd">Whether a layer that isn't there is added.</param>
    public LayerEdit(string target, int margin = 0, bool canAdd = false)
    {
        var (path, layerName, box) = Picture.Split(target);
        Sprite = Sprite.LoadToEdit(path);
        file = path;
        Name = layerName ?? throw new CliError($"say which layer to change, as {path}#layer; the sprite has {Sprite.LayerNames}");
        if (!canAdd || Sprite.Layers.Exists(l => l.Name == Name)) layer = Sprite.Layer(Name);
        else Sprite.CheckNewName(Name);
        Box = box == null ? null : PngCli.Box.Parse(box);
        if (Box is { } b && (b.Left < 0 || b.Top < 0 || b.Width > Sprite.Width - b.Left || b.Height > Sprite.Height - b.Top))
            throw new CliError($"box {b} is outside the {Sprite.Width}x{Sprite.Height} sprite {path}");
        (before, Pixels) = (Read(margin), Read(margin));
    }

    LayerPixels Read(int margin) => layer == null ? new(Sprite.Width, Sprite.Height, margin) : Sprite.PixelsOf(layer, margin);

    /// <summary>The box that was asked for, or the one around everything visible in the layer.</summary>
    public Box BoxOrVisible => Box ?? Pixels.Visible(Pixels.Area) ?? throw new CliError($"nothing is visible in layer \"{Name}\"");

    /// <summary>The character for a color given as a character of the sprite or as RRGGBB. A color the sprite lacks is added.</summary>
    public char Character(string color)
    {
        var (character, added) = Sprite.CharacterFor(color);
        colorLines.AddRange(added);
        return character;
    }

    /// <summary>A new character for a color, even if the sprite has the color, with the layer's name as its note.</summary>
    public char OwnCharacter(string color)
    {
        var (character, line) = Sprite.NewCharacterFor(color, Name);
        colorLines.Add(line);
        return character;
    }

    /// <summary>Writes the file, unless something sticks out of the sprite, and returns what to print.</summary>
    /// <param name="extra">More fields for it.</param>
    public string Save(string extra = "")
    {
        if (Pixels.Visible(Pixels.Area) is { } visible) Sprite.CheckRoom("the change", visible);
        var changed = 0;
        var bounds = LayerPixels.Bounds(Sprite.Area, (x, y) =>
        {
            if (before[x, y] == Pixels[x, y]) return false;
            changed++;
            return true;
        });
        var sprite = changed == 0 ? Sprite : Sprite.Replace(file, Sprite.WithPixels(layer, Name, Pixels, colorLines));
        var now = sprite.Layer(Name);
        return $$"""{"layer":"{{now.X}},{{now.Y}},{{now.Image.Width}},{{now.Image.Height}}","line":{{now.Line}},"changed":{{changed}},"bounds":{{Json(bounds)}}{{extra}}}""";
    }

    /// <summary>Gives characters that only this layer's box uses another color, and writes the file.</summary>
    public string SaveColor(char[] characters, string color, Box box)
    {
        var text = Sprite.WithColor(characters, color);
        var isChanged = text != Sprite.Text;
        var changed = 0;
        var bounds = LayerPixels.Bounds(box, (x, y) => isChanged && characters.Contains(Pixels[x, y]) && ++changed > 0);
        if (isChanged) Sprite.Replace(file, text);
        var now = Sprite.Layer(Name);
        return $$"""{"layer":"{{now.X}},{{now.Y}},{{now.Image.Width}},{{now.Image.Height}}","line":{{now.Line}},"changed":{{changed}},"bounds":{{Json(bounds)}}{{Json(characters[0])}}}""";
    }

    /// <summary>The field that names the character a part has now.</summary>
    public static string Json(char character) => $",\"character\":\"{(character is '"' or '\\' ? "\\" : "")}{character}\"";

    public static string Json(Box? box) => box is { } b ? $"\"{b}\"" : "null";
}
