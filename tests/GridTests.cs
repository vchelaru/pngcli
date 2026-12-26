using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

public class GridTests
{
    const uint Red = 0xFF0000FF, Glass = 0x0000FF80, Clear = 0;

    static uint[] RoundTrip(string png, params string[] options)
    {
        var output = NewPath();
        Cli.Run("draw", WriteText(Cli.Run(["pixels", png, .. options])), output);
        return PixelsOf(output);
    }

    [Fact]
    public void PixelsPrintsTheGridAndItsColors() => Assert.Equal(
        "box 0,0,3,2\nx 012\n0 AA.\n1 .BA\ncolors:\nA FF0000 3\nB 0000FF80 1", Cli.Run("pixels", WritePng(3, Red, Red, Clear, Clear, Glass, Red)));

    [Fact]
    public void ABoxKeepsTheImagesRowNumbers()
    {
        var pixels = new uint[22];
        pixels[19] = Red;
        Assert.Equal("box 1,8,1,3\n x 1\n 8 .\n 9 A\n10 .\ncolors:\nA FF0000 1", Cli.Run("pixels", WritePng(2, pixels), "--box", "1,8,1,3"));
    }

    [Fact]
    public void ColumnNumbersReadFromTopToBottom()
    {
        var png = WritePng(12, [.. Enumerable.Repeat(Red, 12)]);
        Assert.StartsWith("box 8,0,4,1\nx 0011\nx 8901\n0 AAAA\n", Cli.Run("pixels", png, "--box", "8,0,4,1"));
        Assert.Equal(12, RoundTrip(png).Length);
    }

    [Fact]
    public void ARoundTripKeepsEveryPixel()
    {
        // The same color at every kind of opacity, and colors that differ in one channel by one.
        uint[] pixels = [Clear, 0x102030FF, 0x10203080, 0x10203001, 0x102030FE, 0x112030FF, 0x102130FF, 0x102031FF, 0x000000FF, 0x00000001, 0xFFFFFFFF, Clear];
        Assert.Equal(pixels, RoundTrip(WritePng(4, pixels)));
    }

    [Fact]
    public void ARoundTripOfABoxIsThatBox() =>
        Assert.Equal([Glass, Clear], RoundTrip(WritePng(3, Red, Red, Red, Red, Glass, Clear), "--box", "1,1,2,1"));

    [Fact]
    public void ARoundTripWorksWithEveryCharacter()
    {
        var pixels = Enumerable.Range(0, 93).Select(i => (uint)i << 8 | 0xFF).ToArray();
        // One wide, so each character, digits included, is a row on its own.
        Assert.Equal(pixels, RoundTrip(WritePng(1, pixels)));
        Assert.Equal(pixels, RoundTrip(WritePng(93, pixels)));
    }

    [Fact]
    public void AFullyTransparentImageRoundTrips() => Assert.Equal([Clear, Clear], RoundTrip(WritePng(2, Clear, Clear)));

    [Fact]
    public void AHiddenColorIsLeftOutAndReported()
    {
        var png = WritePng(2, 0xFF000000, Red);
        Assert.EndsWith("\nnote: 1 fully transparent pixels hold a color that can't be seen; the grid leaves it out", Cli.Run("pixels", png));
        Assert.Equal([Clear, Red], RoundTrip(png));
    }

    [Fact]
    public void AnIndexedPngIsRead() =>
        Assert.Equal([Red, 0x00FF00FF], RoundTrip(WritePng(2, 1, 8, 3, [1, 0], palette: [0, 255, 0, 255, 0, 0])));

    [Theory]
    [InlineData("A.\nBA\ncolors:\nA FF0000\nB 0000ff80 glass")]
    [InlineData("\r\nbox 5,5,2,2\r\n5 A.\r\n5 BA\r\n\r\ncolors:\r\nA FF0000 2\r\n\r\nB 0000FF80\r\nC 123456\r\n")]
    public void DrawReadsAHandWrittenGrid(string grid)
    {
        var output = NewPath();
        Assert.Equal("{\"width\":2,\"height\":2}", Cli.Run("draw", WriteText(grid), output));
        Assert.Equal([Red, Clear, Glass, Red], PixelsOf(output));
    }

    [Theory]
    [InlineData("AA\nAB\ncolors:\nA FF0000", "line 2: \"B\", pixel 2 of the row, has no color")]
    [InlineData("AA\nAa\ncolors:\nA FF0000", "line 2: \"a\", pixel 2 of the row, has no color")]
    [InlineData("box 0,0,2,2\n0 AA\n1 AAA\ncolors:\nA FF0000", "line 3: this row has 3 pixels, and the first one, on line 2, has 2")]
    [InlineData("AA\nA\ncolors:\nA FF0000", "line 2: this row has 1 pixels")]
    [InlineData("AA\n\nAA\ncolors:\nA FF0000", "line 2: blank line inside the grid")]
    [InlineData("0 A A\ncolors:\nA FF0000", "line 1: expected a row of pixels")]
    [InlineData("A A\ncolors:\nA FF0000", "line 1: expected a row of pixels")]
    [InlineData("A\ncolors:\nA FF00", "line 3: expected a character and its color")]
    [InlineData("A\ncolors:\nA GG0000", "line 3: expected a character and its color")]
    [InlineData("A\ncolors:\nAB FF0000", "line 3: expected a character and its color")]
    [InlineData("A\ncolors:\nA", "line 3: expected a character and its color")]
    [InlineData("A\ncolors:\nA FF0000\nA 00FF00", "line 4: \"A\" already has a color")]
    [InlineData("A\ncolors:\n. FF0000", "line 3: \".\" is always transparent")]
    [InlineData("A\ncolors:\nA FF000000", "line 3: FF000000 is fully transparent")]
    [InlineData("AA", "no \"colors:\" line")]
    [InlineData("colors:\nA FF0000", "no rows of pixels")]
    [InlineData("", "no rows of pixels")]
    public void DrawRefusesABadGridAndWritesNothing(string grid, string message)
    {
        var output = NewPath();
        Refusal.Contains(message, "draw", WriteText(grid), output);
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void PixelsRefusesMoreColorsThanCharacters() => Refusal.Contains("0,0,94,1 has 94 colors, and a grid can show 93",
        "pixels", WritePng(94, [.. Enumerable.Range(0, 94).Select(i => (uint)i << 8 | 0xFF)]));

    [Theory]
    [InlineData("1,0,2,1"), InlineData("0,1,1,1"), InlineData("-1,0,1,1"), InlineData("1,0,2147483647,1")]
    public void PixelsRefusesABoxOutsideTheImage(string box) => Refusal.Contains("is outside the 2x1 image", "pixels", WritePng(2, Red, Red), "--box", box);

    [Theory]
    [InlineData("0,0,0,1"), InlineData("0,0,1"), InlineData("a,0,1,1")]
    public void PixelsRefusesABadBox(string box) => Refusal.Contains("expected x,y,w,h", "pixels", WritePng(1, Red), "--box", box);
}
