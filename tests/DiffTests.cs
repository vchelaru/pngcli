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

    // A drawing without symmetry, so that only one move fits.
    const uint Blue = 0x0000FFFF, White = 0xFFFFFFFF;
    static readonly string Drawing = WritePng(5, Red, Red, Blue, Clear, Clear, Red, White, Blue, Clear, Clear, Blue, Blue, Blue, Clear, Clear, Clear, Clear, Clear, Clear, Clear);

    [Fact]
    public void SaysWhenOneIsTheOtherMovedAndHowMuchChangedAfterThat()
    {
        // One to the right and one down, with one other pixel.
        var moved = WritePng(5, Clear, Clear, Clear, Clear, Clear, Clear, Red, Red, Blue, Clear, Clear, Red, White, White, Clear, Clear, Blue, Blue, Blue, Clear);
        Assert.EndsWith(",\"moved\":\"1,1\",\"differentAfterMove\":1}", Cli.Run("diff", Drawing, moved));
        Assert.EndsWith(",\"moved\":\"-1,-1\",\"differentAfterMove\":1}", Cli.Run("diff", moved, Drawing));
    }

    [Fact]
    public void WhatTheMoveCutsOffDiffersToo()
    {
        var cut = WritePng(5, Red, Blue, Clear, Clear, Clear, White, Blue, Clear, Clear, Clear, Blue, Blue, Clear, Clear, Clear, Clear, Clear, Clear, Clear, Clear);
        Assert.EndsWith(",\"moved\":\"-1,0\",\"differentAfterMove\":3}", Cli.Run("diff", Drawing, cut));
        // An erased drawing did not move out of the picture.
        Assert.DoesNotContain("moved", Cli.Run("diff", Drawing, WritePng(5, new uint[20])));
    }

    [Fact]
    public void AMoveThatExplainsLessThanHalfIsNotSaid()
    {
        // 6 pixels differ, and 4 of them still would after a move to the left.
        var other = WritePng(5, Red, Blue, Clear, Clear, Clear, Blue, Blue, Clear, Clear, Clear, Blue, Blue, Clear, Clear, Clear, Clear, Clear, Clear, Clear, Clear);
        Assert.Equal("{\"different\":6,\"bounds\":\"0,0,3,3\"}", Cli.Run("diff", Drawing, other));
    }

    [Fact]
    public void ABackgroundThatHidesAMoveIsPointedOut()
    {
        var (a, b) = (WritePng(3, Blue, Blue, Blue, Blue, Red, Blue, Blue, Blue, Blue), WritePng(3, Blue, Blue, Blue, Blue, Blue, Red, Blue, Blue, Blue));
        Assert.EndsWith(",\"hint\":\"if 0000FF is a background, add --empty 0000FF\"}", Cli.Run("diff", a, b));
        Assert.EndsWith(",\"moved\":\"1,0\",\"differentAfterMove\":0}", Cli.Run("diff", a, b, "--empty", "0000FF"));
        Assert.DoesNotContain("hint", Cli.Run("diff", a, a));
    }
}
