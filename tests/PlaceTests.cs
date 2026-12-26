using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

public class PlaceTests
{
    const uint Red = 0xFF0000FF, Blue = 0x0000FFFF, Glass = 0x00FF0080, Clear = 0;

    /// <summary>A 48x32 sheet with these pixels red.</summary>
    static string Sheet(params (int X, int Y)[] red)
    {
        var pixels = new uint[48 * 32];
        foreach (var (x, y) in red) pixels[y * 48 + x] = Red;
        return WritePng(48, pixels);
    }

    [Fact]
    public void AtReplacesOnlyThatAreaWithoutBlending()
    {
        var output = NewPath();
        var sheet = WritePng(3, Red, Red, Red, Red, Glass, Clear);
        Assert.Equal("{\"rect\":\"1,0,2,2\",\"covered\":3}", Cli.Run("place", sheet, WritePng(2, Glass, Clear, Blue, Blue), output, "--at", "1,0"));
        Assert.Equal([Red, Glass, Clear, Red, Blue, Blue], PixelsOf(output));
        Assert.Equal([Red, Red, Red, Red, Glass, Clear], PixelsOf(sheet));
    }

    [Theory]
    [InlineData(1, "0,0,1,1")]
    [InlineData(16, "16,0,16,16")]
    [InlineData(17, "16,0,17,17")]
    public void WithoutAtTheFirstFreeSpotIsTaken(int size, string rect)
    {
        var image = WritePng(size, [.. Enumerable.Repeat(Blue, size * size)]);
        // One red pixel away from the corner, and one just past the second spot.
        Assert.Equal($$"""{"rect":"{{rect}}","covered":0}""", Cli.Run("place", Sheet((15, 15), (33, 0)), image, NewPath()));
    }

    [Fact]
    public void TheNextRowIsTriedWhenTheFirstIsFull() => Assert.Equal("{\"rect\":\"0,16,16,16\",\"covered\":0}",
        Cli.Run("place", Sheet((0, 0), (16, 0), (32, 0)), WritePng(16, [.. Enumerable.Repeat(Blue, 256)]), NewPath()));

    [Fact]
    public void ASheetWithoutAFreeSpotIsRefused() =>
        Refusal.Contains("no transparent 1x1 spot", "place", WritePng(1, Red), WritePng(1, Blue), NewPath());

    [Theory]
    [InlineData("1,0"), InlineData("0,1"), InlineData("-1,0"), InlineData("2147483647,0")]
    public void APositionPastTheEdgeIsRefused(string at)
    {
        var output = NewPath();
        Refusal.Contains("does not fit the 2x2 sheet", "place", WritePng(2, Red, Red, Red, Red), WritePng(2, Blue, Blue, Blue, Blue), output, "--at", at);
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void ABadPositionIsRefused() => Refusal.Contains("expected x,y", "place", WritePng(1, Red), WritePng(1, Blue), NewPath(), "--at", "0");

    [Fact]
    public void WritingOverTheSheetIsRefused()
    {
        var sheet = WritePng(1, Red);
        Refusal.Contains("must be a new path", "place", sheet, WritePng(1, Blue), Path.Combine(Path.GetDirectoryName(sheet)!, ".", Path.GetFileName(sheet)), "--at", "0,0");
        Assert.Equal([Red], PixelsOf(sheet));
    }
}
