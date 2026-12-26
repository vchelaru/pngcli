using System.Globalization;
using System.Text;

namespace PngCli;

/// <summary>A picture as text, one character per pixel, with the color of each character listed below it. Parse reads what Print writes.</summary>
static class Grid
{
    const char Transparent = '.';
    const string ColorsLine = "colors:", Note = "note:";

    /// <summary>Every printable ASCII character but "." and the space, the easiest to read first.</summary>
    const string Characters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789#@$%&*+=?!<>/\\|^~-_:;,(){}[]'\"`";

    public static string Print(Image image, Box box)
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
        if (counts.Count > Characters.Length)
            throw new CliError($"{box} has {counts.Count} colors, and a grid can show {Characters.Length}; print a smaller --box");

        // The color breaks ties, so that the same pixels always print the same.
        var colors = counts.OrderByDescending(c => c.Value).ThenBy(c => c.Key).ToArray();
        var characters = colors.Select((c, i) => (c.Key, Characters[i])).ToDictionary();
        var numberWidth = $"{box.Bottom - 1}".Length;
        var text = new StringBuilder($"box {box}\n");
        for (var y = box.Top; y < box.Bottom; y++)
        {
            text.Append($"{y}".PadLeft(numberWidth)).Append(' ');
            for (var x = box.Left; x < box.Right; x++) text.Append(characters.GetValueOrDefault(Color(image.At(x, y)), Transparent));
            text.Append('\n');
        }
        text.Append(ColorsLine);
        foreach (var (color, count) in colors)
            text.Append($"\n{characters[color]} {((color & 0xFF) == 0xFF ? $"{color >> 8:X6}" : $"{color:X8}")} {count}");
        if (hidden > 0) text.Append($"\n{Note} {hidden} fully transparent pixels hold a color that can't be seen; the grid leaves it out");
        return text.ToString();
    }

    /// <param name="file">The name to give in messages.</param>
    public static Image Parse(string text, string file)
    {
        var rows = new List<(int Line, string Pixels)>();
        var colors = new Dictionary<char, uint> { [Transparent] = 0 };
        var (inColors, blankLine) = (false, 0);
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = i + 1;
            var words = lines[i].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) { if (rows.Count > 0 && blankLine == 0) blankLine = line; continue; }
            if (inColors) { if (words[0] != Note) AddColor(line, words); continue; }
            if (words is [ColorsLine]) { inColors = true; continue; }
            if (words is ["box", _] && rows.Count == 0) continue;

            if (blankLine > 0) throw Error(blankLine, $"blank line inside the grid; write a transparent row as \"{Transparent}\" characters");
            var pixels = words switch
            {
                [var only] => only,
                [var number, var row] when int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out _) => row,
                _ => throw Error(line, $"expected a row of pixels, with or without its number in front; a transparent pixel is \"{Transparent}\", not a space"),
            };
            if (rows.Count > 0 && pixels.Length != rows[0].Pixels.Length)
                throw Error(line, $"this row has {pixels.Length} pixels, and the first one, on line {rows[0].Line}, has {rows[0].Pixels.Length}");
            rows.Add((line, pixels));
        }
        if (rows.Count == 0) throw new CliError($"{file}: no rows of pixels");
        if (!inColors) throw new CliError($"{file}: no \"{ColorsLine}\" line; the color of each character goes below it");

        var image = new Image(rows[0].Pixels.Length, rows.Count);
        for (var y = 0; y < rows.Count; y++)
            for (var x = 0; x < image.Width; x++)
            {
                var c = rows[y].Pixels[x];
                if (!colors.TryGetValue(c, out var color)) throw Error(rows[y].Line, $"\"{c}\", pixel {x + 1} of the row, has no color below \"{ColorsLine}\"");
                var pixel = image.At(x, y);
                (pixel[0], pixel[1], pixel[2], pixel[3]) = ((byte)(color >> 24), (byte)(color >> 16), (byte)(color >> 8), (byte)color);
            }
        return image;

        void AddColor(int line, string[] words)
        {
            // Whatever follows the color, such as the count Print adds, is ignored.
            if (words.Length < 2 || words[0].Length != 1 || words[1].Length is not (6 or 8)
                || !uint.TryParse(words[1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var color))
                throw Error(line, "expected a character and its color as RRGGBB or RRGGBBAA, such as \"A FF8800\"");
            if (words[0][0] == Transparent) throw Error(line, $"\"{Transparent}\" is always transparent; use another character");
            if (words[1].Length == 8 && (color & 0xFF) == 0) throw Error(line, $"{words[1]} is fully transparent, so \"{words[0]}\" would draw nothing; use \"{Transparent}\" for transparent pixels");
            if (!colors.TryAdd(words[0][0], words[1].Length == 6 ? color << 8 | 0xFF : color)) throw Error(line, $"\"{words[0]}\" already has a color");
        }

        CliError Error(int line, string message) => new($"{file} line {line}: {message}");
    }

    static uint Color(ReadOnlySpan<byte> pixel) => (uint)(pixel[0] << 24 | pixel[1] << 16 | pixel[2] << 8 | pixel[3]);
}
