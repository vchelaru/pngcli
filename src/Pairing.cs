namespace PngCli;

/// <summary>Matches places before with places after, one to one.</summary>
static class Pairing
{
    /// <summary>The pairs with the smallest sum of squared distances, as many as there are of the fewer places. Squares, so that all moving a little is less than one moving far past the others.</summary>
    /// <param name="excluded">A pair that must not be made.</param>
    /// <returns>For each place before, the index of the one after, or -1; and the sum.</returns>
    public static (int[] After, long Sum) Find((int X, int Y)[] before, (int X, int Y)[] after, (int Before, int After)? excluded = null)
    {
        var result = new int[before.Length];
        Array.Fill(result, -1);
        // The Hungarian method, which needs the fewer places as rows. Row and column 0 are helpers.
        var isTurned = before.Length > after.Length;
        var (rows, columns) = isTurned ? (after.Length, before.Length) : (before.Length, after.Length);
        var (rowPrice, columnPrice, rowOf, from) = (new long[rows + 1], new long[columns + 1], new int[columns + 1], new int[columns + 1]);
        for (var row = 1; row <= rows; row++)
        {
            rowOf[0] = row;
            var (column, least, used) = (0, new long[columns + 1], new bool[columns + 1]);
            Array.Fill(least, long.MaxValue);
            do
            {
                used[column] = true;
                var (current, step, next) = (rowOf[column], long.MaxValue, 0);
                for (var c = 1; c <= columns; c++)
                {
                    if (used[c]) continue;
                    var cost = Cost(current - 1, c - 1) - rowPrice[current] - columnPrice[c];
                    if (cost < least[c]) (least[c], from[c]) = (cost, column);
                    if (least[c] < step) (step, next) = (least[c], c);
                }
                for (var c = 0; c <= columns; c++)
                    if (used[c]) { rowPrice[rowOf[c]] += step; columnPrice[c] -= step; }
                    else least[c] -= step;
                column = next;
            }
            while (rowOf[column] != 0);
            for (; column != 0; column = from[column]) rowOf[column] = rowOf[from[column]];
        }
        long sum = 0;
        for (var c = 1; c <= columns; c++)
        {
            if (rowOf[c] == 0) continue;
            sum += Cost(rowOf[c] - 1, c - 1);
            if (isTurned) result[c - 1] = rowOf[c] - 1;
            else result[rowOf[c] - 1] = c - 1;
        }
        return (result, sum);

        long Cost(int row, int column)
        {
            var (b, a) = isTurned ? (column, row) : (row, column);
            if (excluded == (b, a)) return Excluded;
            var (x, y) = ((long)before[b].X - after[a].X, (long)before[b].Y - after[a].Y);
            return x * x + y * y;
        }
    }

    /// <summary>More than any real sum.</summary>
    public const long Excluded = 1L << 50;
}
