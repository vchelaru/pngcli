using StbImageSharp;
using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

public class AnimateTests
{
    const uint Red = 0xFF0000FF, Blue = 0x0000FFFF, Gray = 0xA0A0A0FF, Black = 0x000000FF, Clear = 0;
    const uint Came = 0x0060FFFF, Gone = 0xFF8000FF, Recolored = 0xC000C0FF, Wrong = 0xFF0000FF, Covered = 0x404040FF;
    const int Gap = 16;

    /// <summary>A bird's head in front of a body, with a beak of one row.</summary>
    static string Bird(int y = 0, string beak = "OO", string more = "") =>
        WriteText($"size 9,6\ncolors:\nW F0F0F0\nO F0A020\nL C05020\nG 108010\nlayer leg at 1,5\nL\nlayer head at 0,{y + 1}\nWWW\nWWW\nlayer beak at 3,{y + 1}\n{beak}\n{more}", ".sprite");

    static string Animate(params string[] args) => Cli.Run(["animate", .. args]);

    static string Refused(params string[] args) => Assert.Throws<CliError>(() => Animate(args)).Message;

    /// <summary>The frames as another decoder reads them, with their times in milliseconds.</summary>
    static (int Time, Func<int, int, uint> At)[] Read(string gif)
    {
        using var stream = File.OpenRead(gif);
        return [.. ImageResult.AnimatedGifFramesFromStream(stream, ColorComponents.RedGreenBlueAlpha).Select(f =>
        {
            var (data, width) = (f.Data.ToArray(), f.Width);
            return (f.DelayInMs, (Func<int, int, uint>)((x, y) => Grid.Color(data.AsSpan((y * width + x) * 4, 4))));
        })];
    }

    static uint[] Still(string gif) => PixelsOf(gif[..^4] + "-still.png");

    [Fact]
    public void TheGifHasEveryFrameWithItsTimeAndPixels()
    {
        var (a, b, gif) = (WritePng(2, Red, Clear), WritePng(2, Clear, Blue), NewPath(".gif"));
        var printed = Animate(gif, a, b, a, "--times", "0.15,0.1,0.02", "--scale", "4");
        Assert.StartsWith("{\"width\":40,\"height\":37,\"scale\":4,\"frames\":3,\"seconds\":0.27}\n", printed);
        var frames = Read(gif);
        Assert.Equal([150, 100, 20], frames.Select(f => f.Time));
        Assert.Equal([(Red, Gray), (Gray, Blue), (Red, Gray)], frames.Select(f => (f.At(Gap + 3, Gap + 3), f.At(Gap + 4, Gap))));
        // The floor is a line over all of the picture.
        Assert.All(frames, f => Assert.Equal((Black, Black, Gray), (f.At(0, Gap + 4), f.At(39, Gap + 4), f.At(0, Gap + 5))));
    }

    [Fact]
    public void ALargeGifWithManyColorsKeepsEveryPixel()
    {
        // Enough different pixels to fill the table of the compression more than once.
        var random = new Random(1);
        uint[] colors = [.. Enumerable.Range(0, 200).Select(i => (uint)(i << 24 | (255 - i) << 16 | 0x30FF))];
        uint[][] pixels = [.. Enumerable.Range(0, 2).Select(_ => Enumerable.Range(0, 200 * 200).Select(_ => colors[random.Next(200)]).ToArray())];
        var gif = NewPath(".gif");
        Assert.DoesNotContain("rounded", Animate(gif, WritePng(200, pixels[0]), WritePng(200, pixels[1]), "--scale", "1"));
        Assert.Equal(pixels, Read(gif).Select(f => Enumerable.Range(0, 200 * 200).Select(i => f.At(Gap + i % 200, Gap + i / 200)).ToArray()));
    }

    [Fact]
    public void MoreColorsThanAGifCanHaveAreRounded()
    {
        var pixels = Enumerable.Range(0, 400).Select(i => (uint)(i / 20 * 12 << 24 | i % 20 * 12 << 16 | 0x10FF)).ToArray();
        var gif = NewPath(".gif");
        Assert.Contains("so its colors are rounded", Animate(gif, WritePng(20, pixels), WritePng(20, pixels), "--scale", "1"));
        var at = Read(gif)[1].At;
        for (var i = 0; i < 400; i++)
            for (var shift = 8; shift < 32; shift += 8) Assert.InRange((int)(at(Gap + i % 20, Gap + i / 20) >> shift & 0xFF) - (int)(pixels[i] >> shift & 0xFF), -16, 16);
    }

    [Theory]
    [InlineData("achx", "<AnimationChainArraySave><TimeMeasurementUnit>Second</TimeMeasurementUnit><CoordinateType>Pixel</CoordinateType><AnimationChain><Name>Walk</Name><Frame><TextureName>IMAGE</TextureName><FrameLength>0.125</FrameLength><RightCoordinate>1</RightCoordinate><BottomCoordinate>1</BottomCoordinate></Frame><Frame><TextureName>IMAGE</TextureName><FrameLength>0.125</FrameLength><LeftCoordinate>1</LeftCoordinate><RightCoordinate>2</RightCoordinate><BottomCoordinate>1</BottomCoordinate><RelativeX>2</RelativeX><RelativeY>1</RelativeY></Frame></AnimationChain></AnimationChainArraySave>")]
    [InlineData("achj", """{"timeMeasurementUnit":"Millisecond","coordinateType":"Pixel","animationChains":[{"name":"Walk","frames":[{"textureName":"IMAGE","frameLength":125,"rightCoordinate":1,"bottomCoordinate":1},{"textureName":"IMAGE","frameLength":125,"leftCoordinate":1,"rightCoordinate":2,"bottomCoordinate":1,"relativeX":2,"relativeY":1}]}]}""")]
    public void AChainPlaysWithItsOwnTimesAndOffsets(string extension, string text)
    {
        var (animation, gif) = (WriteText(text.Replace("IMAGE", Path.GetFileName(WritePng(2, Red, Blue))), "." + extension), NewPath(".gif"));
        Assert.Contains("0 Walk/0: 0.125 s, on the floor x 0\n1 Walk/1: 0.125 s, 1 above the floor x 2\n", Animate(gif, animation + "#Walk", "--scale", "1"));
        var frames = Read(gif);
        // What is rounded off comes back in the next frame.
        Assert.Equal([130, 120], frames.Select(f => f.Time));
        Assert.Equal([(Red, Gray), (Gray, Blue)], frames.Select(f => (f.At(Gap, Gap + 1), f.At(Gap + 2, Gap))));
    }

    [Fact]
    public void AChainWithoutTimesNeedsThem()
    {
        var image = Path.GetFileName(WritePng(1, Red));
        var frame = $$"""{"textureName":"{{image}}","rightCoordinate":1,"bottomCoordinate":1}""";
        var animation = WriteText($$"""{"coordinateType":"Pixel","animationChains":[{"name":"A","frames":[{{frame}},{{frame}}]}]}""", ".achj");
        Assert.Contains("A/0 is shown for 0 s", Refused(NewPath(".gif"), animation));
        Animate(NewPath(".gif"), animation, "--times", "0.1");
        Assert.Contains("not both", Refused(NewPath(".gif"), animation, WritePng(1, Red), "--times", "0.1"));
    }

    [Fact]
    public void ATitleIsAboveThePicture()
    {
        var (a, gif) = (WritePng(1, Red), NewPath(".gif"));
        // 20 for the line and 6 below it, and wide enough for the text.
        Assert.StartsWith("{\"width\":54,\"height\":60,", Animate(gif, a, a, "--title", "Hm", "--scale", "1", "--background", "#FFFFFF"));
        Assert.Contains(Black, Enumerable.Range(Gap, 22).Select(x => Read(gif)[0].At(x, Gap)));
        Assert.Equal(Red, Read(gif)[0].At(26, Gap + 26));
    }

    [Fact]
    public void TheStillMarksWhatChangedInEachStep()
    {
        var (a, b, gif) = (WritePng(3, Red, Red, Clear), WritePng(3, Clear, Blue, Red), NewPath(".gif"));
        var printed = Animate(gif, a, b, "--scale", "2");
        Assert.Contains("\nstep 0>1: 3 pixels changed in 0,0,3,1: 1 came, 1 gone, 1 other color\nstep 1>0 (the loop): 3 pixels changed in 0,0,3,1: 1 came, 1 gone, 1 other color", printed);
        // Two frames with four squares each, and one square of 14 in the legend.
        Assert.All(new[] { Came, Gone, Recolored }, mark => Assert.Equal(2 * 4 + 14 * 14, Still(gif).Count(p => p == mark)));
        Assert.Contains("step 0>1: nothing changed", Animate(NewPath(".gif"), a, a));
    }

    [Fact]
    public void ASolidPartMayMove()
    {
        Assert.Contains("\nsolid beak, moved by x,y: 0: 0,0 | 1: 0,1 | 2: 0,0", Animate(NewPath(".gif"), Bird(), Bird(1), Bird(), "--solid", "beak"));
        Assert.EndsWith("\nsolid bill, moved by x,y: 0: 0,0 | 1: 0,1", Animate(NewPath(".gif"), Bird(), Bird(1), "--solid", "bill=3,1,2,1"));
    }

    [Theory]
    [InlineData("beak"), InlineData("3,1,2,1")]
    public void ALongerBeakIsFound(string part)
    {
        var (longer, gif) = (Bird(1, "OOO"), NewPath(".gif"));
        var message = Refused(gif, Bird(), longer, Bird(), "--solid", part, "--scale", "2");
        Assert.Contains($"solid {part}, moved by x,y: 0: 0,0 | 1: 0,1 CHANGED | 2: 0,0\n  frame 1, {longer}: 1 pixel of {part} changed: 1 too many, 0 missing, 0 other color\n    row 2: x 5 is F0A020, was empty", message);
        Assert.Equal(4 + 14 * 14, Still(gif).Count(p => p == Wrong));
        Assert.Equal(3, Read(gif).Length);
    }

    [Theory]
    [InlineData("beak"), InlineData("3,1,2,1")]
    public void AShorterBeakAndOneOfAnotherColorAreFound(string part)
    {
        Assert.Contains("1 pixel of " + part + " changed: 0 too many, 1 missing, 0 other color\n    row 1: x 4 is empty, was F0A020", Refused(NewPath(".gif"), Bird(), Bird(0, "O"), "--solid", part));
        Assert.Contains("0 too many, 0 missing, 1 other color\n    row 1: x 4 is 108010, was F0A020", Refused(NewPath(".gif"), Bird(), Bird(0, "OG"), "--solid", part));
    }

    [Fact]
    public void ACoveredPartIsOnlyFineWhenTheArtistSaysSo()
    {
        var (wing, gif) = (Bird(1, more: "layer wing at 4,2\nG"), NewPath(".gif"));
        Assert.Contains($"frame 1, {wing}: 1 pixel of beak is behind a layer in front of it, at x,y 4,2", Refused(gif, Bird(), wing, "--solid", "beak", "--scale", "2"));
        Assert.Equal(4 + 14 * 14, Still(gif).Count(p => p == Covered));
        Assert.EndsWith("solid beak, moved by x,y: 0: 0,0 | 1: 0,1 (1 covered)", Animate(NewPath(".gif"), Bird(), wing, "--covered", "beak"));
        // In a picture it can only be another color.
        Assert.Contains("use --covered in place of --solid", Refused(NewPath(".gif"), Bird(), wing, "--solid", "b=3,1,2,1"));
        Assert.EndsWith("solid b, moved by x,y: 0: 0,0 | 1: 0,1 (1 covered)", Animate(NewPath(".gif"), Bird(), wing, "--covered", "b=3,1,2,1"));
        // Mostly hidden, and moved up from a place where nothing is now.
        Assert.Contains("1: 0,-1 UNSURE (2 covered)", Animate(NewPath(".gif"), Rows("...", "RRR"), Rows("RBB", "..."), "--covered", "p=0,1,3,1"));
        Assert.Contains("less than half of p can be seen", Animate(NewPath(".gif"), Rows("...", "RRR"), Rows("RBB", "..."), "--covered", "p=0,1,3,1"));
        Assert.Contains("NOT FOUND", Refused(NewPath(".gif"), Rows("...", "RRR"), Rows("R..", "..."), "--covered", "p=0,1,3,1"));
        // Growing is no covering.
        Assert.Contains("1 too many", Refused(NewPath(".gif"), Bird(), Bird(1, "OOO", "layer wing at 4,2\nG"), "--covered", "beak"));
    }

    [Fact]
    public void WhatIsInFrontInTheFirstFrameTooIsNoCovering()
    {
        const string eye = "layer eye at 1,1\nG", lower = "layer eye at 1,2\nG", aside = "layer eye at 2,1\nG";
        Animate(NewPath(".gif"), Bird(more: eye), Bird(1, more: lower), "--solid", "head");
        Assert.Contains("1 pixel of head is behind", Refused(NewPath(".gif"), Bird(more: eye), Bird(more: aside), "--solid", "head"));
        // Also when the other frame is a picture without layers.
        var png = NewPath();
        Cli.Run("draw", Bird(1, more: lower), png);
        Assert.Contains("| 1: 0,1", Animate(NewPath(".gif"), Bird(more: eye), png, "--solid", "head"));
    }

    [Fact]
    public void SomethingThatLooksTheSameIsNotTakenForThePart()
    {
        // The second row has the same two pixels, and the beak above loses one.
        var (whole, shorter) = (WritePng(4, Red, Red, Clear, Clear, Clear, Clear, Clear, Clear, Clear, Red, Red, Clear), WritePng(4, Red, Clear, Clear, Clear, Clear, Clear, Clear, Clear, Clear, Red, Red, Clear));
        Assert.Contains("1: 0,0 CHANGED", Refused(NewPath(".gif"), whole, shorter, "--solid", "0,0,2,1"));
    }

    /// <summary>A picture of rows with "R" for red, "B" for blue and "." for empty.</summary>
    static string Rows(params string[] rows) => WritePng(rows[0].Length, [.. string.Concat(rows).Select(c => c == 'R' ? Red : c == 'B' ? Blue : Clear)]);

    [Fact]
    public void BeingCoveredOnlyInTheFirstFrameIsNoLessWrong()
    {
        var (wing, free) = (Bird(more: "layer wing at 4,1\nG"), Bird());
        Assert.Contains($"frame 1, {free}: 1 pixel of beak is behind a layer in the first frame and not here, at x,y 4,1", Refused(NewPath(".gif"), wing, free, "--solid", "beak"));
        Assert.Contains("1 pixel of beak is behind a layer in front of it, at x,y 4,1", Refused(NewPath(".gif"), free, wing, "--solid", "beak"));
        Assert.EndsWith("0: 0,0 (1 covered) | 1: 0,0", Animate(NewPath(".gif"), wing, free, "--covered", "beak"));
    }

    [Theory]
    [InlineData("RR.", ".RR", "0,0,1,1", "1,0"), InlineData("RR.", ".RR", "1,0,1,1", "1,0")]
    [InlineData("R..R...", "...R..R", "0,0,1,1", "3,0"), InlineData("R..R...", "...R..R", "3,0,1,1", "3,0")]
    public void PartsThatLookTheSameMoveTogether(string before, string after, string part, string moved)
    {
        var printed = Animate(NewPath(".gif"), Rows(before), Rows(after), "--solid", part);
        Assert.Contains($"0: 0,0 | 1: {moved}", printed);
        Assert.DoesNotContain("UNSURE", printed);
    }

    [Fact]
    public void APartThatChangesWhileOneLikeItComesNearerIsFound()
    {
        // The left one loses a pixel, and the right one goes to where it could have moved.
        var (before, after) = (Rows("RR......RR"), Rows("R..RR....."));
        Assert.Contains("2 places looked like 0,0,2,1 in the first frame, and here 1", Refused(NewPath(".gif"), before, after, "--solid", "0,0,2,1"));
        // Here it lands exactly on its place.
        Assert.Contains("2 places looked like 3,0,1,1 in the first frame, and here 1", Refused(NewPath(".gif"), Rows("R..R..."), Rows("...R..B"), "--solid", "3,0,1,1"));
        // With --covered it can be hidden, and is only said to be unsure.
        Assert.Contains("isn't clear which", Animate(NewPath(".gif"), Rows("R..R..."), Rows("...R..B"), "--covered", "3,0,1,1"));
    }

    [Fact]
    public void WhereItIsNotClearWhichOneIsThePartItSaysSo()
    {
        // One more than before, and as near.
        Assert.Contains("frame 1, ", Animate(NewPath(".gif"), Rows("..R.."), Rows(".R.R."), "--solid", "2,0,1,1"));
        Assert.Contains("isn't clear which", Animate(NewPath(".gif"), Rows("..R.."), Rows(".R.R."), "--solid", "2,0,1,1"));
        Assert.Contains("isn't clear which", Animate(NewPath(".gif"), Rows("..R.."), Rows(".R..R"), "--solid", "2,0,1,1"));
        // As many, and either could have gone either way.
        Assert.Contains("isn't clear which", Animate(NewPath(".gif"), Rows("R..", "...", "..R"), Rows("..R", "...", "R.."), "--solid", "0,0,1,1"));
        // One more far away changes nothing.
        Assert.DoesNotContain("clear", Animate(NewPath(".gif"), Rows("R......"), Rows(".R....R"), "--solid", "0,0,1,1"));
        // More than can be told apart.
        var dots = string.Concat(Enumerable.Repeat("R.", 100));
        Assert.Contains("isn't clear which", Animate(NewPath(".gif"), Rows(dots), Rows("." + dots[..^1]), "--solid", "0,0,1,1"));
    }

    [Fact]
    public void ALongWayOrARestAtTheOldPlaceIsSaid()
    {
        Assert.Contains("note: 0,0,1,1 is 5 pixels from where it was", Animate(NewPath(".gif"), Rows("R....."), Rows(".....R"), "--solid", "0,0,1,1"));
        Assert.DoesNotContain("note", Animate(NewPath(".gif"), Rows("R....."), Rows("....R."), "--solid", "0,0,1,1"));
        // Only one looks like it in each frame, but the old one is still there without a pixel.
        Assert.Contains("note: 0,0,2,1 is 3 pixels from where it was", Animate(NewPath(".gif"), Rows("RR..."), Rows("R..RR"), "--solid", "0,0,2,1"));
    }

    [Fact]
    public void AHiddenLayerOutsideTheSpriteMovesNothing()
    {
        var hidden = Bird(1, more: "layer old at -2,-1 hidden\nGG\nGG");
        Assert.EndsWith("0: 0,0 | 1: 0,1", Animate(NewPath(".gif"), Bird(), hidden, "--solid", "beak"));
        Assert.EndsWith("0: 0,0 | 1: 0,-1", Animate(NewPath(".gif"), hidden, Bird(), "--solid", "beak"));
    }

    [Fact]
    public void MirroredFramesAreCheckedAsTheGameShowsThem()
    {
        // Two frames of 3x2 on one sheet. The second is a pixel lower on it and has one too many at the end of the red part.
        var sheet = Path.GetFileName(Rows("RB....", "...RB.", "......", "RRB..."));
        string Frame(int left, int top) => $$"""{"textureName":"{{sheet}}","frameLength":0.1,"leftCoordinate":{{left}},"rightCoordinate":{{left + 3}},"topCoordinate":{{top}},"bottomCoordinate":{{top + 2}},"flipHorizontal":true}""";
        var animation = WriteText($$"""{"coordinateType":"Pixel","animationChains":[{"name":"Left","frames":[{{Frame(0, 0)}},{{Frame(3, 0)}}]},{"name":"Bad","frames":[{{Frame(0, 0)}},{{Frame(0, 2)}}]}]}""", ".achj");
        var gif = NewPath(".gif");
        Assert.EndsWith("solid nose, moved by x,y: 0: 0,0 | 1: 0,1", Animate(gif, animation + "#Left", "--solid", "nose=2,0,1,1", "--scale", "1"));
        Assert.Equal([(Blue, Red), (Gray, Gray)], Read(gif).Select(f => (f.At(Gap, Gap), f.At(Gap + 1, Gap))));
        Assert.Contains("row 1: x 2 is FF0000, was empty", Refused(NewPath(".gif"), animation + "#Bad", "--solid", "face=1,0,2,1"));
    }

    [Fact]
    public void APartThatIsGoneIsNotFound()
    {
        Assert.Contains("1: NOT FOUND", Refused(NewPath(".gif"), Bird(), WritePng(1, Red), "--solid", "beak"));
        Assert.Contains("1: NOT FOUND", Refused(NewPath(".gif"), Bird(), WriteText(File.ReadAllText(Bird()).Replace("beak at 3,1", "beak at 3,1 hidden"), ".sprite"), "--solid", "beak"));
    }

    [Fact]
    public void AColorNextToThePartHidesGrowth() =>
        Assert.Contains("FF0000 is also next to 0,0,1,1, so growing", Animate(NewPath(".gif"), WritePng(2, Red, Red), WritePng(2, Red, Red), "--solid", "0,0,1,1"));

    [Fact]
    public void WhatItRefuses()
    {
        var (a, gif) = (Bird(), NewPath(".gif"));
        Assert.Contains("at least two frames", Refused(gif, a));
        Assert.Contains("the output must be a .gif", Refused(NewPath(), a, a));
        Assert.Contains("3 times for 2 frames", Refused(gif, a, a, "--times", "1,1,1"));
        Assert.Contains("shown for 0.01 s", Refused(gif, a, a, "--times", "0.01"));
        Assert.Contains("what fits: --scale 375", Refused(gif, a, a, "--scale", "900"));
        Assert.Contains("given twice", Refused(gif, a, a, "--solid", "beak", "--covered", "beak"));
        Assert.Contains("nothing is visible in --solid 7,0,1,1", Refused(gif, a, a, "--solid", "7,0,1,1"));
        Assert.Contains("has no layers; give a box", Refused(gif, WritePng(1, Red), a, "--solid", "beak"));
        Assert.False(File.Exists(gif));
    }
}
