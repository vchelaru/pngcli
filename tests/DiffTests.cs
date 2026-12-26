using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

public class DiffTests
{
    const uint Red = 0xFF0000FF, Clear = 0;

    [Fact]
    public void CountsAndBoundsWhatDiffers()
    {
        var a = WritePng(4, Red, Red, Red, Red, Red, Red, Red, Red, Red, Red, Red, Red);
        // One differs in color and one only in opacity.
        var b = WritePng(4, Red, Red, 0xFF0100FF, Red, Red, 0xFF0000FE, Red, Red, Red, Red, Red, Red);
        Assert.Equal("{\"different\":2,\"bounds\":\"1,0,2,2\"}", Cli.Run("diff", a, b));
    }

    [Fact]
    public void AColorHiddenInATransparentPixelIsNoDifference() =>
        Assert.Equal("{\"different\":0,\"bounds\":null}", Cli.Run("diff", WritePng(2, Red, Clear), WritePng(2, Red, 0xFF000000)));

    [Fact]
    public void ThePictureFadesWhatIsTheSameAndMarksWhatDiffers()
    {
        var output = NewPath();
        Cli.Run("diff", WritePng(3, Red, Red, Clear), WritePng(3, Red, Clear, Clear), "--out", output);
        Assert.Equal([0xFF00003F, 0xFF00FFFF, Clear], PixelsOf(output));
    }

    [Fact]
    public void AnotherSizeIsRefused() => Refusal.Contains("sizes differ: 2x1 and 1x2", "diff", WritePng(2, Red, Red), WritePng(1, Red, Red));
}
