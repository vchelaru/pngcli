using System.Runtime.InteropServices;

namespace PngCli.Commands;

static class TilesCommand
{
    const int Gap = 16, TitleGap = 6;
    /// <summary>How many tiles a field has in a row and in a column.</summary>
    const int Repeats = 4;
    /// <summary>How many tiles are listed, and how many blocks of cells for each.</summary>
    const int MaxTiles = 100, MaxBlocks = 60;

    static readonly string[] Mirrorings = ["", "left-right", "up-down", "left-right and up-down"];

    /// <summary>A picture that is one tile next to the other.</summary>
    record TileSet(Image Image, Box Area, int Width, int Height)
    {
        public int Columns => Area.Width / Width;
        public int Rows => Area.Height / Height;

        public Image Tile((int X, int Y) cell) => cell.X >= 0 && cell.X < Columns && cell.Y >= 0 && cell.Y < Rows ? Image.Part(new(Area.Left + cell.X * Width, Area.Top + cell.Y * Height, Width, Height))
            : throw new CliError($"there is no cell {cell.X},{cell.Y}; the cells go from 0,0 to {Columns - 1},{Rows - 1}");
    }

    public static string Run(string[] argv)
    {
        var args = new Arguments("tiles", argv, 1, "grid empty field out", repeatable: "beside above");
        if (args.Get("grid") is not { } grid || Box.TryParsePoint(grid) is not ( > 0 and var width, > 0 and var height)) throw new CliError("tiles needs the width and height of a tile, such as --grid 16,16");
        var picture = Picture.Read(args.Positional[0]);
        var set = new TileSet(Empty.Clear(picture.Image, args.Get("empty") is { } given ? Empty.Parse(given) : []), picture.Box, width, height);
        if (set.Columns == 0 || set.Rows == 0) throw new CliError($"a tile of {width}x{height} is bigger than the picture, {picture.Box.Width}x{picture.Box.Height}");
        var output = args.Get("out");
        if (output != null) Image.CheckOutput(output, picture.File);

        var lines = new List<string>();
        if (args.Get("field") is { } field)
        {
            var cell = Box.ParsePoint(field);
            var tile = set.Tile(cell);
            if (output != null) lines.Add(Draw(tile, field, output));
            lines.Add(Seam(set, cell, cell, isBeside: true));
            lines.Add(Seam(set, cell, cell, isBeside: false));
        }
        else if (output != null) throw new CliError("--out is the picture of a --field; name its tile, such as --field 0,0");
        lines.AddRange(args.All("beside").Select(t => Pair("beside", t)).Select(p => Seam(set, p.First, p.Second, isBeside: true)));
        lines.AddRange(args.All("above").Select(t => Pair("above", t)).Select(p => Seam(set, p.First, p.Second, isBeside: false)));
        return lines.Count > 0 ? string.Join('\n', lines) : List(set);

        static ((int X, int Y) First, (int X, int Y) Second) Pair(string option, string text) => Grid.Words(text) is [var first, var second] ? (Box.ParsePoint(first), Box.ParsePoint(second))
            : throw new CliError($"--{option} needs two cells, such as \"0,0 1,0\": {text}");
    }

    /// <summary>The different tiles, and the cells that have each.</summary>
    static string List(TileSet set)
    {
        // The pixels of a tile that was seen, with its number, and for each number that of the first tile it is a mirrored one of.
        var numbers = new Dictionary<string, int>();
        var firsts = new List<(int First, string Mirrored)>();
        var empty = new List<(int X, int Y)>();
        var cells = new List<((int X, int Y) Cell, int Number)>();
        for (var y = 0; y < set.Rows; y++)
            for (var x = 0; x < set.Columns; x++)
            {
                var colors = set.Tile((x, y)).Colors();
                if (Array.TrueForAll(colors, c => c == 0)) { empty.Add((x, y)); continue; }
                var key = Key(colors);
                if (!numbers.TryGetValue(key, out var number))
                {
                    number = numbers.Count;
                    var ways = Enumerable.Range(0, Mirrorings.Length).Select(i => (Name: Mirrorings[i], Number: numbers.TryGetValue(Key(Mirror(colors, set.Width, i)), out var other) ? other : number)).ToArray();
                    var first = ways.Min(w => w.Number);
                    numbers[key] = number;
                    firsts.Add((first, string.Join(" or ", ways.Where(w => w.Number == first && first != number).Select(w => w.Name))));
                }
                cells.Add(((x, y), number));
            }

        var tiles = cells.GroupBy(c => firsts[c.Number].First).ToArray();
        var lines = new List<string>
        {
            $"{set.Columns}x{set.Rows} cells of {set.Width}x{set.Height}, {empty.Count} empty",
            $"{numbers.Count} different tiles, {tiles.Length} when mirrored ones count as one",
        };
        if (set.Area.Width % set.Width != 0 || set.Area.Height % set.Height != 0) lines.Add($"note: {set.Area.Width % set.Width} columns of pixels at the right and {set.Area.Height % set.Height} rows at the bottom are in no cell");
        if (empty.Count > 0) lines.Add($"empty: {Blocks(empty)}");
        var single = tiles.Where(t => t.Count() == 1).Select(t => t.First().Cell).ToList();
        if (single.Count > 0) lines.Add($"in one cell only, and mirrored in none: {Blocks(single)}");
        var several = tiles.Where(t => t.Count() > 1).ToArray();
        lines.AddRange(several.Take(MaxTiles).Select(t => $"tile {t.First().Cell.X},{t.First().Cell.Y}: " + string.Join(" | ", t.GroupBy(c => c.Number)
            .Select(g => $"{(firsts[g.Key].Mirrored is { Length: > 0 } way ? $"mirrored {way}: " : "")}{Blocks([.. g.Select(c => c.Cell)])}"))));
        if (several.Length > MaxTiles) lines.Add($"and {several.Length - MaxTiles} more tiles that are in several cells or mirrored; a box after the file, as in Tiles.png:x,y,w,h, lists only that part");
        return string.Join('\n', lines);

        static string Key(uint[] colors) => new(MemoryMarshal.Cast<uint, char>(colors));
    }

    /// <param name="way">An index in Mirrorings.</param>
    static uint[] Mirror(uint[] colors, int width, int way)
    {
        var height = colors.Length / width;
        var mirrored = new uint[colors.Length];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++) mirrored[y * width + x] = colors[((way & 2) != 0 ? height - 1 - y : y) * width + ((way & 1) != 0 ? width - 1 - x : x)];
        return mirrored;
    }

    /// <summary>Cells as columns,rows, with those that make a rectangle as one, such as 2..5,0..1.</summary>
    static string Blocks(List<(int X, int Y)> cells)
    {
        var left = cells.ToHashSet();
        var blocks = new List<string>();
        foreach (var (x, y) in cells)
        {
            if (!left.Contains((x, y))) continue;
            if (blocks.Count == MaxBlocks) return $"{string.Join(' ', blocks)} and {left.Count} more cells";
            var (right, bottom) = (x, y);
            while (left.Contains((right + 1, y))) right++;
            while (Enumerable.Range(x, right - x + 1).All(i => left.Contains((i, bottom + 1)))) bottom++;
            for (var row = y; row <= bottom; row++)
                for (var column = x; column <= right; column++) left.Remove((column, row));
            blocks.Add($"{Range(x, right)},{Range(y, bottom)}");
        }
        return string.Join(' ', blocks);
    }

    static string Range(int from, int to) => from == to ? $"{from}" : $"{from}..{to}";

    /// <summary>The difference between each pair of pixels that touch across the seam.</summary>
    /// <param name="isBeside">Whether the second tile is to the right of the first, or below it.</param>
    static string Seam(TileSet set, (int X, int Y) first, (int X, int Y) second, bool isBeside)
    {
        var (a, b) = (set.Tile(first), set.Tile(second));
        int[] steps = [.. Enumerable.Range(0, isBeside ? set.Height : set.Width).Select(i => isBeside ? Difference(a.At(set.Width - 1, i), b.At(0, i)) : Difference(a.At(i, set.Height - 1), b.At(i, 0)))];
        var runs = new List<string>();
        for (var (start, i) = (0, 1); i <= steps.Length; i++)
            if (i == steps.Length || steps[i] != steps[start])
            {
                if (steps[start] > 0) runs.Add($"{Range(start, i - 1)} by {steps[start]}");
                start = i;
            }
        var different = steps.Count(s => s > 0);
        return $"{first.X},{first.Y} {(isBeside ? "beside" : "above")} {second.X},{second.Y}: {different} of {steps.Length} pixel pairs differ"
            + (different == 0 ? "" : FormattableString.Invariant($", average {steps.Average():0.#}, largest {steps.Max()}; {(isBeside ? "rows" : "columns")} {string.Join(", ", runs)}"));
    }

    /// <summary>The largest difference in red, green, blue or opacity. A fully transparent pixel has no color, only opacity.</summary>
    static int Difference(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        var most = Math.Abs(a[3] - b[3]);
        if (a[3] == 0 || b[3] == 0) return most;
        for (var i = 0; i < 3; i++) most = Math.Max(most, Math.Abs(a[i] - b[i]));
        return most;
    }

    /// <summary>The tile next to itself, and one tile moved by half, so that its edges meet in the middle.</summary>
    static string Draw(Image tile, string name, string output)
    {
        var (width, height) = (tile.Width, tile.Height);
        string[] titles = [$"{name} as a field", "moved by half"];
        var titleWidth = titles.Max(PixelFont.Width) * PreviewCommand.TextScale;
        var top = Gap + PreviewCommand.LineHeight + TitleGap;
        var zoom = Enumerable.Range(1, PreviewCommand.DefaultZoom).Reverse().FirstOrDefault(z => Size(z) is var s && Math.Max(s.Width, s.Height) <= PreviewCommand.MaxSide);
        if (zoom == 0) throw new CliError($"the field of a {width}x{height} tile would be {Size(1).Width}x{Size(1).Height}, over the limit of {PreviewCommand.MaxSide}x{PreviewCommand.MaxSide}");
        var (sheetWidth, sheetHeight) = Size(zoom);
        var sheet = new Sheet(sheetWidth, sheetHeight);
        var second = Gap + Cell(zoom) + Gap;
        sheet.Write(titles[0], Gap, Gap, PreviewCommand.TextScale);
        sheet.Write(titles[1], second, Gap, PreviewCommand.TextScale);
        Paint(tile.Mapped(width * Repeats, height * Repeats, (x, y) => (x % width, y % height)), Gap, zoom);
        Paint(tile.Mapped(width, height, (x, y) => ((x + width - width / 2) % width, (y + height - height / 2) % height)), second, zoom * Repeats);
        sheet.Image.Write(output);
        return $$"""{"width":{{sheetWidth}},"height":{{sheetHeight}},"zoom":"{{zoom}},{{zoom * Repeats}}"}""";

        int Cell(int z) => Math.Max(width * Repeats * z, titleWidth);
        (int Width, int Height) Size(int z) => (3 * Gap + 2 * Cell(z), top + height * Repeats * z + Gap);

        void Paint(Image image, int left, int scale)
        {
            sheet.Checkerboard(left, top, image.Width * scale, image.Height * scale);
            for (var y = 0; y < image.Height; y++)
                for (var x = 0; x < image.Width; x++) sheet.Blend(left + x * scale, top + y * scale, scale, image.At(x, y));
        }
    }
}
