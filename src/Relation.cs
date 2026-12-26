using System.Runtime.InteropServices;

namespace PngCli;

/// <summary>How a picture is made from another one: mirrored, moved, or both.</summary>
/// <param name="X">How far it is moved to the right. When mirrored left-right: the sum of the two columns that change places.</param>
/// <param name="Y">The same for rows.</param>
readonly record struct Relation(bool LeftRight, bool UpDown, int X, int Y)
{
    static readonly (bool LeftRight, bool UpDown)[] Mirrorings = [(false, false), (true, false), (false, true), (true, true)];

    /// <summary>A stretch of rows, or of columns, that one relation fits.</summary>
    record struct Run(int Start, int End, Relation Relation);

    /// <summary>The same, or mirrored around the middle.</summary>
    static IEnumerable<Relation> InPlace(int width, int height) => Mirrorings.Select(m => new Relation(m.LeftRight, m.UpDown, m.LeftRight ? width - 1 : 0, m.UpDown ? height - 1 : 0));

    /// <summary>How a picture relates to the first one, as text to print after its name.</summary>
    public static string Describe(Image first, Image other)
    {
        var (width, height) = (Math.Max(first.Width, other.Width), Math.Max(first.Height, other.Height));
        var isOneSize = (first.Width, first.Height) == (other.Width, other.Height);
        var (from, to) = (Colors(first), Colors(other));
        var size = isOneSize ? "" : $"{other.Width}x{other.Height}, ";
        var (seen, seenOther) = (first.Visible(first.Whole), other.Visible(other.Whole));
        if (seen == null && seenOther == null) return $"{size}both are empty, so every relation fits";

        var tried = isOneSize ? InPlace(width, height).ToList() : [new()];
        // The mirrored picture's box goes where the other one's is.
        if (seen is { } a && seenOther is { } b)
            tried.AddRange(Mirrorings.Select(m => new Relation(m.LeftRight, m.UpDown, b.Left + (m.LeftRight ? a.Right - 1 : -a.Left), b.Top + (m.UpDown ? a.Bottom - 1 : -a.Top))));
        else tried = [new()];
        var counts = tried.Distinct().Select(r => (Relation: r, Different: r.Different(from, to, width, height))).ToArray();
        var fits = counts.Where(c => c.Different == 0).Select(c => Text(c.Relation)).ToArray();
        if (fits.Length > 0) return size + (fits.Length == 1 ? fits[0] : $"fits {fits.Length} relations: {string.Join("; ", fits)}");

        var rows = Parts(from, to, width, height);
        var columns = Parts(TurnedColors(from), TurnedColors(to), height, width);
        // What is there fits one relation, and the rest went out of the picture.
        if (new[] { (Parts: rows, IsRows: true), (Parts: columns, IsRows: false) }.FirstOrDefault(s => s.Parts is [{ Fits.Length: > 0, IsEmpty: false }]) is { Parts: not null } one)
            return size + string.Join(" or ", one.Parts[0].Fits.Select(f => one.IsRows ? f : f.Turned).Select(f => (Relation: f, Lost: f.Different(from, to, width, height)))
                .Select(f => $"{Text(f.Relation)}, and {f.Lost} pixel{(f.Lost == 1 ? "" : "s")} of the first one {(f.Lost == 1 ? "is" : "are")} outside"));
        var texts = new[] { (Parts: rows, Name: "row", IsRows: true), (Parts: columns, Name: "column", IsRows: false) }
            .Where(s => s.Parts.Any(p => p.Fits.Any() && !p.IsEmpty) && (IsWhole(s.Parts) || !(IsWhole(rows) || IsWhole(columns)))).Select(s => "\n  " + List(s.Parts, s.Name, s.IsRows)).ToArray();
        return $"{size}no relation fits all of it{string.Concat(texts)}"
            + (IsWhole(rows) || IsWhole(columns) ? "" : $"\n  pixels that differ: {string.Join("; ", counts.Select(c => $"{c.Relation.ToText(isOneSize ? (width, height) : null, isShort: true)} {c.Different}"))}");

        static bool IsWhole(List<(int, int, Relation[] Fits, bool)> parts) => parts.All(p => p.Fits.Length > 0);
        string Text(Relation relation) => relation.ToText(isOneSize ? (width, height) : null);

        uint[] Colors(Image image)
        {
            var canvas = new Image(width, height);
            image.CopyTo(canvas, 0, 0);
            return canvas.Colors();
        }

        uint[] TurnedColors(uint[] colors)
        {
            var turned = new uint[colors.Length];
            for (var i = 0; i < colors.Length; i++) turned[i % width * height + i / width] = colors[i];
            return turned;
        }

        string List(List<(int Start, int End, Relation[] Fits, bool IsEmpty)> parts, string name, bool isRows)
        {
            const int most = 8, mostFits = 4;
            var listed = parts.OrderByDescending(p => p.End - p.Start).Take(most).OrderBy(p => p.Start);
            return string.Join("; ", listed.Select(p => $"{name}{(p.Start == p.End ? $" {p.Start}" : $"s {p.Start}..{p.End}")} {(p.IsEmpty ? "empty in both" : p.Fits.Length == 0 ? p.Start == p.End ? "fits nothing" : "fit nothing" : Fits(p.Fits))}"))
                + (parts.Count > most ? $"; and {parts.Count - most} more parts, none longer than these" : "");

            string Fits(Relation[] fits) => string.Join(" or ", fits.Take(mostFits).Select(f => Text(isRows ? f : f.Turned))) + (fits.Length > mostFits ? $" or {fits.Length - mostFits} more" : "");
        }
    }

    /// <summary>The same with columns as rows.</summary>
    Relation Turned => new(UpDown, LeftRight, Y, X);

    /// <param name="size">Of both pictures, or null when they have no common middle.</param>
    /// <param name="isShort">Whether to leave out where the middle is.</param>
    string ToText((int Width, int Height)? size, bool isShort = false)
    {
        var mirrored = (LeftRight, UpDown) switch
        {
            (true, true) => $"mirrored left-right around {Line(X, size?.Width, "column")} and up-down around {Line(Y, size?.Height, "row")}",
            (true, false) => $"mirrored left-right around {Line(X, size?.Width, "column")}",
            (false, true) => $"mirrored up-down around {Line(Y, size?.Height, "row")}",
            _ => "",
        };
        var (moveX, moveY) = (LeftRight ? 0 : X, UpDown ? 0 : Y);
        var moved = (moveX, moveY) == (0, 0) ? "" : $"moved {moveX},{moveY}";
        return mirrored == "" && moved == "" ? "the same" : string.Join(" and ", new[] { mirrored, moved }.Where(t => t != ""));

        string Line(int sum, int? size, string name)
        {
            var line = sum % 2 == 0 ? $"{name} {sum / 2}" : $"between {name}s {sum >> 1} and {(sum >> 1) + 1}";
            return sum + 1 != size ? sum % 2 == 0 ? line : $"the line {line}" : isShort ? "the middle" : $"the middle ({line})";
        }
    }

    /// <summary>How many pixels differ from the first picture changed this way, with those that it takes out of the picture.</summary>
    int Different(uint[] from, uint[] to, int width, int height)
    {
        var count = 0;
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var (sourceX, sourceY) = (LeftRight ? X - x : x - X, UpDown ? Y - y : y - Y);
                var old = IsInside(sourceX, sourceY) ? from[sourceY * width + sourceX] : 0;
                if (old != to[y * width + x]) count++;
                if (from[y * width + x] != 0 && !IsInside(LeftRight ? X - x : x + X, UpDown ? Y - y : y + Y)) count++;
            }
        return count;

        bool IsInside(int x, int y) => x >= 0 && x < width && y >= 0 && y < height;
    }

    /// <summary>The fewest stretches of rows that one relation fits each, and those that none does. Each has all relations that fit it.</summary>
    static List<(int Start, int End, Relation[] Fits, bool IsEmpty)> Parts(uint[] from, uint[] to, int width, int height)
    {
        // One number for each different row, without the transparent pixels around it, so that equal rows are found wherever they are.
        var numbers = new Dictionary<string, int>();
        var (rows, mirrored, others) = (Rows(from, false), Rows(from, true), Rows(to, false));
        var inPlace = InPlace(width, height).ToArray();
        var runs = new List<Run>();
        foreach (var (leftRight, upDown) in Mirrorings)
            for (var shift = upDown ? 0 : 1 - height; shift <= (upDown ? 2 * height - 2 : height - 1); shift++) Find(leftRight, upDown, shift);

        var starts = runs.ToLookup(r => r.Start);
        var parts = new List<(int, int, Relation[], bool)>();
        List<Run> open = [];
        for (var (y, next, gap) = (0, 0, 0); y <= height; y++)
        {
            open.AddRange(starts[y]);
            if (y < next) continue;
            open.RemoveAll(r => r.End < y);
            if (open.Count == 0 && y < height) continue;
            if (gap < y) parts.Add((gap, y - 1, [], false));
            if (y == height) break;
            var end = open.Max(r => r.End);
            var isEmpty = Enumerable.Range(y, end - y + 1).All(i => rows[i].Number < 0 && others[i].Number < 0);
            parts.Add((y, end, [.. open.Where(r => r.End == end).Select(r => r.Relation).Distinct().OrderBy(r => Array.IndexOf(inPlace, r) is >= 0 and var i ? i : inPlace.Length).ThenBy(r => r.LeftRight || r.UpDown).ThenBy(r => Math.Abs(r.X) + Math.Abs(r.Y))], isEmpty));
            next = gap = end + 1;
        }
        return parts;

        void Find(bool leftRight, bool upDown, int shift)
        {
            int? move = null;
            var (start, filled, lastFilled) = (0, 0, -1);
            for (var y = 0; y <= height; y++)
            {
                var source = upDown ? shift - y : y - shift;
                var (number, left) = source < 0 || source >= height ? (-1, 0) : leftRight ? mirrored[source] : rows[source];
                // Where a mirrored row starts is counted from the right.
                if (y == height || number != others[y].Number) { End(y - 1); (start, filled, move) = (y + 1, 0, null); continue; }
                if (number < 0) continue;
                var own = leftRight ? others[y].Left + width - 1 - left : others[y].Left - left;
                if (move is { } before && before != own) { End(y - 1); (start, filled) = (lastFilled + 1, 0); }
                (move, lastFilled) = (own, y);
                filled++;
            }

            void End(int end)
            {
                var relation = new Relation(leftRight, upDown, move ?? 0, shift);
                if (end >= start && (relation == default || filled >= LeastRows || (filled > 0 && inPlace.Contains(relation)))) runs.Add(new(start, end, relation));
            }
        }

        (int Number, int Left)[] Rows(uint[] colors, bool isMirrored)
        {
            var result = new (int, int)[height];
            for (var y = 0; y < height; y++)
            {
                var row = colors[(y * width)..((y + 1) * width)];
                if (isMirrored) Array.Reverse(row);
                var left = Array.FindIndex(row, c => c != 0);
                if (left < 0) { result[y] = (-1, 0); continue; }
                var text = new string(MemoryMarshal.Cast<uint, char>(row.AsSpan(left..(Array.FindLastIndex(row, c => c != 0) + 1))));
                if (!numbers.TryGetValue(text, out var number)) numbers[text] = number = numbers.Count;
                result[y] = (number, left);
            }
            return result;
        }
    }

    /// <summary>Single rows look alike in many places, so a part that is moved, or mirrored around another line than the middle, needs this many.</summary>
    const int LeastRows = 3;
}
