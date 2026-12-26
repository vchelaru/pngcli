using System.Globalization;
using System.Text;

namespace PngCli;

/// <summary>A picture as text, one character per pixel, with the color of each character listed below it. Parse reads what Print writes.</summary>
static class Grid
{
    public const char Transparent = '.';
    public const string ColorsLine = "colors:";
    const string Note = "note:";
    /// <summary>After a character that only shows what is behind a grid, and is transparent in it.</summary>
    const string Below = "under";
    /// <summary>In front of the lines that number the columns, where a row has its number.</summary>
    const string ColumnMark = "x";

    /// <summary>Every printable ASCII character but "." and the space, the easiest to read first.</summary>
    public const string Characters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789#@$%&*+=?!<>/\\|^~-_:;,(){}[]'\"`";

    /// <param name="given">Characters that some colors already have in a sprite. The grid uses them, and leaves them alone for other colors while it can.</param>
    /// <param name="under">Art to show where the image is transparent, in characters of its own. A grid read again leaves it out.</param>
    /// <param name="origin">The pixel of the image to count from.</param>
    public static string Print(Image image, Box box, Dictionary<uint, char> given, Image? under = null, (int X, int Y) origin = default)
    {
        var (counts, hidden) = Count(image, box);
        if (counts.Length > Characters.Length)
            throw new CliError($"{box} has {counts.Length} colors, and a grid can show {Characters.Length}; print a smaller --box");
        var characters = counts.Where(c => given.ContainsKey(c.Color)).ToDictionary(c => c.Color, c => given[c.Color]);
        var free = Characters.Except(characters.Values).OrderBy(given.ContainsValue).ToArray();
        foreach (var (color, character) in counts.Select(c => c.Color).Where(c => !characters.ContainsKey(c)).ToArray().Zip(free)) characters[color] = character;

        var below = new Dictionary<uint, char>();
        (uint Color, int Count)[] belowCounts = under == null ? [] : Count(under, box).Colors;
        if (under != null)
        {
            // All characters of the sprite stay free for drawing.
            var left = Characters.Except(characters.Values).Except(given.Values).ToArray();
            if (belowCounts.Length > left.Length) throw new CliError($"the art below has {belowCounts.Length} colors, and only {left.Length} characters are free; print a smaller --box");
            below = belowCounts.Zip(left).ToDictionary(c => c.First.Color, c => c.Second);
        }

        var shown = box with { Left = box.Left - origin.X, Top = box.Top - origin.Y };
        var numberWidth = Digits(shown.Top, shown.Bottom);
        var text = new StringBuilder($"box {shown}\n");
        // Each column's number reads from top to bottom.
        var digits = Digits(shown.Left, shown.Right);
        for (var digit = 0; digit < digits; digit++)
            text.Append(ColumnMark.PadLeft(numberWidth)).Append(' ')
                .Append(string.Concat(Enumerable.Range(shown.Left, shown.Width).Select(x => (x < 0 ? $"-{$"{-x}".PadLeft(digits - 1, '0')}" : $"{x}".PadLeft(digits, '0'))[digit]))).Append('\n');
        for (var y = box.Top; y < box.Bottom; y++)
        {
            text.Append($"{y - origin.Y}".PadLeft(numberWidth)).Append(' ');
            var row = Row(image, box, y, characters);
            if (under != null) row = string.Concat(row.Zip(Row(under, box, y, below)).Select(p => p.First == Transparent ? p.Second : p.First));
            text.Append(row).Append('\n');
        }
        text.Append(ColorsLine);
        foreach (var (color, count) in counts) text.Append($"\n{characters[color]} {Hex(color)} {count}");
        if (under != null)
        {
            foreach (var (color, character) in given.Where(g => !characters.ContainsKey(g.Key))) text.Append($"\n{character} {Hex(color)} 0");
            foreach (var (color, count) in belowCounts) text.Append($"\n{below[color]} {Below} {Hex(color)} {count}");
        }
        if (hidden > 0) text.Append($"\n{Note} {hidden} fully transparent pixels hold a color that can't be seen; the grid leaves it out");
        return text.ToString();

        static int Digits(int first, int end) => Math.Max($"{first}".Length, $"{end - 1}".Length);
    }

    /// <summary>The visible colors and their pixel counts, most common first, and the number of transparent pixels that hold a color.</summary>
    public static ((uint Color, int Count)[] Colors, int Hidden) Count(Image image, Box box)
    {
        var counts = new Dictionary<uint, int>();
        var hidden = 0;
        for (var y = box.Top; y < box.Bottom; y++)
            for (var x = box.Left; x < box.Right; x++)
            {
                var color = Color(image.At(x, y));
                if ((color & 0xFF) != 0) counts[color] = counts.GetValueOrDefault(color) + 1;
                else if (color != 0) hidden++;
            }
        // The color breaks ties, so that the same pixels always print the same.
        return ([.. counts.OrderByDescending(c => c.Value).ThenBy(c => c.Key).Select(c => (c.Key, c.Value))], hidden);
    }

    /// <summary>One row of a box, a character per pixel.</summary>
    public static string Row(Image image, Box box, int y, Dictionary<uint, char> characters) =>
        string.Concat(Enumerable.Range(box.Left, box.Width).Select(x => characters.GetValueOrDefault(Color(image.At(x, y)), Transparent)));

    public static string Hex(uint color) => (color & 0xFF) == 0xFF ? $"{color >> 8:X6}" : $"{color:X8}";

    /// <summary>How bright a color looks, from 0 for black to 100 for white. Green looks brighter than red, and red than blue.</summary>
    public static int Brightness(uint color) => (int)Math.Round(((color >> 24) * 0.299 + (color >> 16 & 0xFF) * 0.587 + (color >> 8 & 0xFF) * 0.114) / 2.55);

    public static Dictionary<char, uint> NewColors() => new() { [Transparent] = 0 };

    public static string[] Words(string line) => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    public static CliError Error(string file, int line, string message) => new($"{file} line {line}: {message}");

    /// <param name="file">The name to give in messages.</param>
    public static Image Parse(string text, string file)
    {
        var (rows, colors, _) = Read(text, file);
        return Paint(rows, colors, file);
    }

    /// <summary>The rows of a grid, the colors of their characters, and the box that Print wrote above it.</summary>
    /// <param name="known">Colors for the characters that the grid's own list doesn't have. With it, the list is optional.</param>
    public static (List<(int Line, string Pixels)> Rows, Dictionary<char, uint> Colors, Box? Box) Read(string text, string file, IReadOnlyDictionary<char, uint>? known = null)
    {
        Box? box = null;
        var rows = new List<(int Line, string Pixels)>();
        var colors = NewColors();
        var (inColors, blankLine) = (false, 0);
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = i + 1;
            var words = Words(lines[i]);
            if (words.Length == 0) { if (rows.Count > 0 && blankLine == 0) blankLine = line; continue; }
            if (inColors) { if (words is [[var mark], Below, ..] && colors.TryAdd(mark, 0)) continue; if (words[0] != Note) AddColor(colors, words, file, line); continue; }
            if (words is [ColorsLine]) { inColors = true; continue; }
            if (words is ["box", var given, ..] && rows.Count == 0) { box = PngCli.Box.TryParse(given); continue; }
            if (words is [ColumnMark, _] && rows.Count == 0) continue;
            if (words is ["size", _] && rows.Count == 0) throw Error(file, line, $"this is a sprite or a sheet, not a plain grid; its name has to end in {Sprite.Extension} or {SpriteSheet.Extension}");

            AddRow(rows, words, blankLine, file, line);
        }
        if (rows.Count == 0) throw new CliError($"{file}: no rows of pixels");
        if (!inColors && known == null) throw new CliError($"{file}: no \"{ColorsLine}\" line; the color of each character goes below it");

        foreach (var (character, color) in known ?? new Dictionary<char, uint>()) colors.TryAdd(character, color);
        return (rows, colors, box);
    }

    /// <param name="blankLine">The number of the blank line above this one, if it is inside the grid.</param>
    public static void AddRow(List<(int Line, string Pixels)> rows, string[] words, int blankLine, string file, int line)
    {
        if (blankLine > 0) throw Error(file, blankLine, $"blank line inside the grid; write a transparent row as \"{Transparent}\" characters");
        var pixels = words switch
        {
            [var only] => only,
            [var number, var row] when int.TryParse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _) => row,
            _ => throw Error(file, line, $"expected a row of pixels, with or without its number in front; a transparent pixel is \"{Transparent}\", not a space"),
        };
        if (rows.Count > 0 && pixels.Length != rows[0].Pixels.Length)
            throw Error(file, line, $"this row has {pixels.Length} pixels, and the first one, on line {rows[0].Line}, has {rows[0].Pixels.Length}");
        rows.Add((line, pixels));
    }

    /// <summary>Adds the color of a line below "colors:". Whatever follows the color, such as the count Print adds or a name, is ignored.</summary>
    public static void AddColor(Dictionary<char, uint> colors, string[] words, string file, int line)
    {
        if (words.Length < 2 || words[0].Length != 1 || ParseColor(words[1]) is not { } color)
            throw Error(file, line, "expected a character and its color as RRGGBB or RRGGBBAA, such as \"A FF8800\"");
        if (words[0][0] == Transparent) throw Error(file, line, $"\"{Transparent}\" is always transparent; use another character");
        if ((color & 0xFF) == 0) throw Error(file, line, $"{words[1]} is fully transparent, so \"{words[0]}\" would draw nothing; use \"{Transparent}\" for transparent pixels");
        if (!colors.TryAdd(words[0][0], color)) throw Error(file, line, $"\"{words[0]}\" already has a color");
    }

    /// <summary>A color written as RRGGBB or RRGGBBAA, or null.</summary>
    public static uint? ParseColor(string text) => text.Length is 6 or 8 && uint.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var color)
        ? text.Length == 6 ? color << 8 | 0xFF : color
        : null;

    public static Image Paint(List<(int Line, string Pixels)> rows, Dictionary<char, uint> colors, string file)
    {
        var image = new Image(rows[0].Pixels.Length, rows.Count);
        for (var y = 0; y < rows.Count; y++)
            for (var x = 0; x < image.Width; x++)
            {
                var c = rows[y].Pixels[x];
                if (!colors.TryGetValue(c, out var color)) throw Error(file, rows[y].Line, $"\"{c}\", pixel {x + 1} of the row, has no color below \"{ColorsLine}\"");
                var pixel = image.At(x, y);
                (pixel[0], pixel[1], pixel[2], pixel[3]) = ((byte)(color >> 24), (byte)(color >> 16), (byte)(color >> 8), (byte)color);
            }
        return image;
    }

    public static uint Color(ReadOnlySpan<byte> pixel) => (uint)(pixel[0] << 24 | pixel[1] << 16 | pixel[2] << 8 | pixel[3]);
}
