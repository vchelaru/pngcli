using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

public class TilesTests
{
    const uint A = 0x102030FF, B = 0x405060FF, C = 0x708090FF, D = 0xA0B0C0FF;

    /// <summary>A tile set with tiles of 2x2, from rows of characters.</summary>
    static string Draw(params string[] rows) => WritePng(rows[0].Length, [.. rows.SelectMany(r => r).Select(c => c switch { 'a' => A, 'b' => B, 'c' => C, 'd' => D, _ => 0u })]);

    [Fact]
    public void CountsTilesAndListsTheirCells()
    {
        // ab/cd is there twice, and once in each mirrored way. aa/aa fills a block of 2x2, and cc/cd is alone.
        var set = Draw("ababbacd", "cdcddcab", "aaaadc..", "aaaaba..", "aaaacc..", "aaaacd..");
        Assert.Equal("""
            4x3 cells of 2x2, 2 empty
            6 different tiles, 3 when mirrored ones count as one
            empty: 3,1..2
            in one cell only, and mirrored in none: 2,2
            tile 0,0: 0..1,0 | mirrored left-right: 2,0 | mirrored up-down: 3,0 | mirrored left-right and up-down: 2,1
            tile 0,1: 0..1,1..2
            """.ReplaceLineEndings("\n"), Cli.Run("tiles", set, "--grid", "2,2"));
    }

    [Fact]
    public void ATileThatIsMirroredInTwoWaysAtOnce() =>
        Assert.EndsWith("\n2 different tiles, 1 when mirrored ones count as one\ntile 0,0: 0,0 | mirrored left-right or up-down: 1,0", Cli.Run("tiles", Draw("abba", "baab"), "--grid", "2,2"));

    [Fact]
    public void PixelsThatFillNoCellAreSaid() =>
        Assert.Contains("\nnote: 1 columns of pixels at the right and 0 rows at the bottom are in no cell\n", Cli.Run("tiles", Draw("aab", "aab"), "--grid", "2,2"));

    [Fact]
    public void ABoxAndABackground() =>
        Assert.StartsWith("2x1 cells of 2x2, 1 empty\n1 different tiles", Cli.Run("tiles", Draw("bbbbb", "bccbb", "bccbb") + ":1,1,4,2", "--grid", "2,2", "--empty", "405060"));

    [Fact]
    public void OnlyTheFirstTilesAreListed()
    {
        // 101 tiles that are each in two cells.
        uint[] row = [.. Enumerable.Range(0, 101).Select(i => (uint)i << 8 | 0xFF)];
        var lines = Cli.Run("tiles", WritePng(101, [.. row, .. row]), "--grid", "1,1").Split('\n');
        Assert.Equal(2 + 100 + 1, lines.Length);
        Assert.StartsWith("and 1 more tiles that are in several cells", lines[^1]);
    }

    [Fact]
    public void TheDifferenceAcrossASeam()
    {
        // Right edge b,d against left edge a,c. The largest difference of a channel is 48 for both.
        var set = Draw("abab", "cdc.");
        Assert.Equal("0,0 beside 1,0: 2 of 2 pixel pairs differ, average 48, largest 48; rows 0..1 by 48", Cli.Run("tiles", set, "--grid", "2,2", "--beside", "0,0 1,0"));
        // Bottom edge c,transparent against top edge a,b: only opacity counts for the second.
        Assert.Equal("1,0 above 0,0: 2 of 2 pixel pairs differ, average 175.5, largest 255; columns 0 by 96, 1 by 255", Cli.Run("tiles", set, "--grid", "2,2", "--above", "1,0 0,0"));
        // A color hidden in a transparent pixel doesn't count against a half-transparent one.
        Assert.EndsWith("average 64, largest 64; rows 0 by 64", Cli.Run("tiles", WritePng(2, 0x00000000, 0xFF000040), "--grid", "1,1", "--beside", "0,0 1,0"));
    }

    [Fact]
    public void AFieldIsDrawnWithItsOwnSeams()
    {
        var output = NewPath();
        var lines = Cli.Run("tiles", Draw("ab", "ab"), "--grid", "2,2", "--field", "0,0", "--out", output).Split('\n');
        Assert.Equal(["{\"width\":380,\"height\":138,\"zoom\":\"10,40\"}", "0,0 beside 0,0: 2 of 2 pixel pairs differ, average 48, largest 48; rows 0..1 by 48", "0,0 above 0,0: 0 of 2 pixel pairs differ"], lines);
        var pixels = PixelsOf(output);
        uint At(int x, int y) => pixels[y * 380 + x];
        const int top = 42, second = 16 + 166 + 16;
        Assert.Equal([A, B, A, B, A, B, A, B], Enumerable.Range(0, 8).Select(i => At(16 + i * 10, top)));
        // Moved by half, the right column comes first.
        Assert.Equal([B, B, A, A], new[] { 0, 39, 40, 79 }.Select(x => At(second + x, top)));
    }

    [Fact]
    public void WhatIsRefused()
    {
        var set = Draw("ab", "cd");
        Refusal.Contains("such as --grid 16,16", "tiles", set);
        Refusal.Contains("bigger than the picture", "tiles", set, "--grid", "3,3");
        Refusal.Contains("there is no cell 1,0; the cells go from 0,0 to 0,0", "tiles", set, "--grid", "2,2", "--field", "1,0");
        Refusal.Contains("needs two cells", "tiles", set, "--grid", "2,2", "--beside", "0,0");
        Refusal.Contains("name its tile", "tiles", set, "--grid", "2,2", "--out", "a.png");
    }
}
