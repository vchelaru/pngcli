using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

public class MeasureTests
{
    const string Colors = "colors:\nK 000000\nR C02020\nW F0F0F0\nB 2020C0\n";

    /// <summary>A sprite with these rows, with room around it.</summary>
    static string Draw(string rows, string colors = Colors) => WriteText($"size 40,40\n{colors}\nlayer a at 3,5\n{rows}\n", ".sprite");

    // An outlined body with an eye and a line in it, on a red foot that has no outline.
    const string Figure = ".KKKKK.\nKRRRRRK\nKRWRKRK\nKRRRKRK\nKRRRRRK\n.KKKKK.\n..RRR..";

    /// <summary>The values of a row, by the name of their column.</summary>
    static Dictionary<string, string> Row(string printed, int row = 0)
    {
        var lines = printed.Split('\n').SkipWhile(l => !l.StartsWith("sprite ", StringComparison.Ordinal)).Select(l => l.Split("  ", StringSplitOptions.RemoveEmptyEntries).Select(c => c.Trim()).ToArray()).ToArray();
        // "colors" is there twice, as their number and as the list.
        return lines[0].Select((name, i) => (i == lines[0].Length - 1 ? "shares" : name, i)).ToDictionary(c => c.Item1, c => c.i < lines[row + 1].Length ? lines[row + 1][c.i] : "");
    }

    static void Has(Dictionary<string, string> row, params string[] expected)
    {
        foreach (var pair in expected.Chunk(2)) Assert.Equal((pair[0], pair[1]), (pair[0], row[pair[0]]));
    }

    [Fact]
    public void CountsBoxColorsOutlineAndWhatIsInside()
    {
        var row = Row(Cli.Run("measure", Draw(Figure)));
        // 3 of the 18 pixels on the outer edge are the foot. Inside are a line of 2 pixels and the one between body and foot.
        Has(row, "at", "3,5", "width", "7", "height", "7", "pixels", "41", "colors", "3", "no-outline", "17%", "dark-inside", "3", "single", "1", "outline", "000000 83%", "shares", "000000 49%, C02020 49%, F0F0F0 2%");
        // 0, 2, 6, 4, 2, 0 and 0 in 7 rows.
        Has(row, "changes", "2");
    }

    [Fact]
    public void ABodyThatBordersOnAHighlightIsNoOutline() =>
        // Behind 4 of the 10 red edge pixels that have something behind them is white.
        Has(Row(Cli.Run("measure", Draw("RRRRRR\nRRWWRR\nRRRRRR"))), "no-outline", "100%", "outline", "none");

    [Fact]
    public void AHoleIsNoOuterEdge()
    {
        // The hole's sides are not on the edge, so all of the edge is the black outline.
        Has(Row(Cli.Run("measure", Draw("KKKKK\nKRRRK\nKR.RK\nKRRRK\nKKKKK"))), "no-outline", "0%", "outline", "000000 100%", "dark-inside", "0");
    }

    [Fact]
    public void StraightRunsAreCountedFromEachSide() =>
        Has(Row(Cli.Run("measure", Draw("..RRR.\n.RRRRR\nRRRRRR\nRRRRRR\nRRRR..\n.R.R.."))), "straight-left", "3", "straight-top", "3", "straight-right", "3", "straight-bottom", "2");

    [Fact]
    public void ASinglePixelTouchesNoneOfItsColorNotEvenAtACorner() =>
        Has(Row(Cli.Run("measure", Draw("RRRRRRR\nRWRRKRR\nRRWRRRR\nRRRRRRR"))), "single", "1");

    [Fact]
    public void DarkIsAsDarkAsTheOutlineOrAsGiven()
    {
        // The outline is a brown that is brighter than any fixed limit for black.
        var path = Draw(".KKKK.\nKRRRRK\nKRKRRK\nKRRBRK\n.KKKK.", "colors:\nK 603820\nR F0A060\nB 7070FF\n");
        var printed = Cli.Run("measure", path);
        Assert.StartsWith("dark is a brightness up to 28, like the most common outline 603820;", printed);
        Has(Row(printed), "dark-inside", "1");
        Has(Row(Cli.Run("measure", path, "--dark", "60")), "dark-inside", "2");
        Has(Row(Cli.Run("measure", path, "--dark", "10")), "dark-inside", "0");
        Assert.StartsWith("dark is a brightness up to 33, like the darkest color C02020;", Cli.Run("measure", Draw("RRRR\nRRRR")));
    }

    [Fact]
    public void AgainstMarksWhatIsOutsideTheRangeAndSaysIt()
    {
        var (small, big) = (Draw("KKKK\nKRRK\nKKKK"), Draw("KKKKK\nKRRRK\nKRRRK\nKKKKK"));
        var printed = Cli.Run("measure", Draw("RRRRRR\nRWWWWR\nRRRRRR"), Draw("KKKKK\nKRRRK\nKKKKK"), "--against", small, "--against", big);
        Has(Row(printed), "sprite", "2 references", "width", "4-5", "height", "3-4", "no-outline", "0%", "outline", "000000 100%", "shares", "000000 70-83%, C02020 17-30%");
        Has(Row(printed, 1), "width", "*6", "height", "3", "no-outline", "0%", "outline", "*C02020 100% (0%), *000000 0% (100%)", "shares", "*C02020 78% (17-30%), *F0F0F0 22% (0%), *000000 0% (70-83%)");
        Assert.DoesNotContain("*", string.Concat(Row(printed, 2).Values));
        Assert.Contains("\n* is outside the range of the references\n", printed);
    }

    /// <summary>An empty ring of each character around the next one, and the last one filled.</summary>
    static string Rings(int size, string rings) => string.Join('\n', Enumerable.Range(0, size).Select(y => string.Concat(Enumerable.Range(0, size).Select(x => rings[Math.Min(rings.Length - 1, new[] { x, y, size - 1 - x, size - 1 - y }.Min())]))));

    [Theory]
    [InlineData(8, "KKR", "000000 100%", "0%")]
    [InlineData(20, "KKKR", "000000 100%", "0%")]
    // A half-transparent fringe belongs to what is behind it, and is an outline only when it is darker than that.
    [InlineData(8, "FKR", "000000 100%", "0%")]
    [InlineData(16, "FFKKR", "000000 100%", "0%")]
    [InlineData(8, "ER", "none", "100%")]
    [InlineData(8, "FR", "00000080 100%", "0%")]
    // Something brighter deep inside a body is no reason to take the body for an outline.
    [InlineData(16, "RRRRRW", "none", "100%")]
    [InlineData(8, "EEEEEE", "none", "100%")]
    [InlineData(20, "RRRRW", "C02020 100%", "0%")]
    public void AnOutlineCanBeThickOrHaveAFringe(int size, string rings, string outline, string none) =>
        Has(Row(Cli.Run("measure", Draw(Rings(size, rings), Colors + "F 00000080\nE C0202080\n"), "--dark", "5")), "outline", outline, "no-outline", none, "dark-inside", "0");

    [Fact]
    public void ABodyWithAHighlightNextToAThinOutlineIsNone() =>
        // The black is 1 thick, and white is 2 behind the red edge of the lower part.
        Has(Row(Cli.Run("measure", Draw("KKKKKKKK\nKRRRRRRK\nKRRRRRRK\nKRRRRRRK\nKRRRRRRK\nRRWWWWRR\nRRWWWWRR\nRRWWWWRR\nKKKKKKKK"))), "outline", "000000 80%", "no-outline", "20%");

    [Fact]
    public void AllOfAThickOutlineIsNotInsideButALineIs() =>
        Has(Row(Cli.Run("measure", Draw("KKKKKKKK\nKKKKKKKK\nKKRRRRKK\nKKRKKRKK\nKKRRRRKK\nKKRRRRKK\nKKKKKKKK\nKKKKKKKK"))), "dark-inside", "2");

    [Fact]
    public void ArtSavedTwiceAsBigHasTheSameOutline()
    {
        var big = string.Join('\n', Figure.Split('\n').Select(r => string.Concat(r.Select(c => $"{c}{c}"))).SelectMany(r => new[] { r, r }));
        Has(Row(Cli.Run("measure", Draw(big))), "no-outline", "17%", "outline", "000000 83%");
    }

    [Fact]
    public void ASpriteWithoutAnOutlineIsOutsideAStyleWithThickOnes()
    {
        var printed = Cli.Run("measure", Draw("RRRRRRRR\nRRRRWRRR\nRRRRRRRR\nRRRRRRRR\nRRRRRRRR\nRRRRRRRR"), "--against", Draw(Rings(8, "KKR")), "--against", Draw(Rings(10, "KKW")));
        Has(Row(printed), "no-outline", "0%", "outline", "000000 100%");
        Has(Row(printed, 1), "no-outline", "*100%", "outline", "*000000 0% (100%)");
    }

    [Fact]
    public void ASpriteIsNotItsOwnReference()
    {
        var folder = Directory.CreateDirectory(NewPath("")).FullName;
        var (a, b) = (Path.Combine(folder, "a.sprite"), Path.Combine(folder, "b.sprite"));
        File.Copy(Draw("KK\nKK"), a);
        File.Copy(Draw("KKK\nKKK"), b);
        File.WriteAllText(Path.Combine(folder, "all.sheet"), "size 80,40\na.sprite at 0,0\nb.sprite at 40,0\n");
        foreach (var references in new[] { Path.Combine(folder, "all.sheet"), folder })
        {
            if (references == folder) File.Delete(Path.Combine(folder, "all.sheet"));
            var printed = Cli.Run("measure", a, "--against", references);
            Has(Row(printed), "sprite", "1 reference", "width", "3");
            Has(Row(printed, 1), "width", "*2");
            Assert.Contains("\nleft out of the references: a.sprite\n", printed);
        }
        Refusal.Contains("there is no other sprite to compare with", "measure", a, "--against", a);
        // Another part of the same sheet is another sprite.
        Has(Row(Cli.Run("measure", a + ":3,5,1,1", "--against", a + ":4,5,1,1")), "sprite", "1 reference");
    }

    [Fact]
    public void ASolidBackgroundIsPointedOut()
    {
        const uint red = 0xC02020FF, green = 0x008000FF;
        var path = WritePng(3, green, green, green, green, red, green, green, green, green);
        Assert.EndsWith($"\nnote: {Path.GetFileName(path)} has 008000 all around it; if that is a background, add --empty 008000", Cli.Run("measure", path));
        Assert.DoesNotContain("note:", Cli.Run("measure", path, "--empty", "008000"));
        Assert.DoesNotContain("note:", Cli.Run("measure", Draw(Figure)));
    }

    [Fact]
    public void ABigPictureWithABackgroundIsMeasuredSoon()
    {
        // A second or so. Work that grows with the thickness of an outline too takes more than a minute.
        var pixels = new uint[1024 * 1024];
        Array.Fill(pixels, 0x008000FFu);
        pixels[512 * 1024 + 512] = 0xC02020FF;
        var path = WritePng(1024, pixels);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.EndsWith("add --empty 008000", Cli.Run("measure", path));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"took {watch.Elapsed}");
    }

    [Fact]
    public void TakesBoxesOfASheetWithABackgroundAndFolders()
    {
        const uint red = 0xC02020FF, green = 0x008000FF;
        var sheet = WritePng(6, green, green, green, green, green, green, green, red, green, green, red, red, green, green, green, green, green, green);
        var printed = Cli.Run("measure", $"{sheet}:0,0,3,3", $"{sheet}:3,0,3,3", "--empty", "008000");
        Has(Row(printed), "sprite", $"{Path.GetFileName(sheet)}:0,0,3,3", "at", "1,1", "pixels", "1");
        Has(Row(printed, 1), "at", "4,1", "width", "2");

        var folder = Directory.CreateDirectory(NewPath("")).FullName;
        File.Copy(sheet, Path.Combine(folder, "a.png"));
        File.Copy(sheet, Path.Combine(folder, "b.png"));
        printed = Cli.Run("measure", folder);
        Assert.Equal(("a.png", "b.png"), (Row(printed)["sprite"], Row(printed, 1)["sprite"]));
        Refusal.Contains("nothing is visible in ", "measure", sheet, "--empty", "008000,C02020");
    }
}

public class LineupTests
{
    const uint Red = 0xFF0000FF, Blue = 0x0000FFFF, Clear = 0, Gray = 0xA0A0A0FF;

    static (Func<int, int, uint> At, string Printed) Show(params string[] args)
    {
        var output = NewPath();
        var printed = Cli.Run(["lineup", output, .. args]);
        var pixels = PixelsOf(output);
        var width = int.Parse(printed.Split(':', ',')[1]);
        return ((x, y) => pixels[y * width + x], printed);
    }

    // Both have empty pixels below them, but not equally many.
    static readonly string Low = WritePng(1, Clear, Red, Clear), High = WritePng(1, Blue, Blue, Blue, Clear, Clear);

    [Fact]
    public void AllStandOnOneFloorInARowForEachZoom()
    {
        var (at, printed) = Show(Low, High, "--zoom", "1,20", "--numbered");
        // Each number is 10 wide and 26 high with its gap.
        Assert.StartsWith("{\"width\":88,\"height\":163,\"zoom\":\"1,20\"}", printed);
        // At 1x: the row is in the middle, 26 from the left, and each pixel in the middle of its number. The highest is 3, so the floor is at 19.
        Assert.Equal([Gray, Red, Gray], new[] { 17, 18, 19 }.Select(y => at(26 + 4, y)));
        Assert.Equal([Gray, Blue, Blue, Gray], new[] { 15, 16, 18, 19 }.Select(y => at(52 + 4, y)));
        // At 20x: 60 high, below the first row's numbers and a gap.
        const int floor = 19 + 26 + 16 + 60;
        Assert.Equal([Gray, Red, Red, Gray], new[] { floor - 21, floor - 20, floor - 1, floor }.Select(y => at(16, y)));
        Assert.Equal([Gray, Blue, Blue, Gray], new[] { floor - 61, floor - 60, floor - 1, floor }.Select(y => at(52, y)));
    }

    [Fact]
    public void NumbersTakeThePlaceOfNamesAndTheKeyIsOnlyPrinted()
    {
        var numbered = Show(Low, High, "--numbered", "--zoom", "20");
        Assert.EndsWith($"\n1 {Path.GetFileName(Low)}\n2 {Path.GetFileName(High)}", numbered.Printed);
        var named = Show(Low, High, "--zoom", "20");
        Assert.DoesNotContain('\n', named.Printed);
        // Under a sprite is its name without the extension, and what doesn't fit beside that goes in the next line.
        var folder = Directory.CreateDirectory(NewPath("")).FullName;
        File.Copy(High, Path.Combine(folder, "ItemsIs.png"));
        var at = Show(Path.Combine(folder, "ItemsIs.png") + ":0,0,1,2", "--zoom", "60").At;
        // An I, and the 0 of the box below it.
        Assert.Equal(["..#..", "#...#"], new[] { 2, 20 + 2 }.Select(y => string.Concat(Enumerable.Range(0, 5).Select(x => at(16 + x * 2, 16 + 120 + 6 + y) == 0x000000FF ? '#' : '.'))));
    }

    [Fact]
    public void TheBackgroundCanBeChosenAndTheTextStaysReadable()
    {
        const uint night = 0x101040FF;
        var (at, _) = Show(Low, "--background", "101040", "--zoom", "20", "--numbered");
        Assert.Equal(night, at(0, 0));
        var title = Enumerable.Range(0, 20 * 18).Select(i => at(16 + i % 20, 16 + 20 + 6 + i / 20)).Distinct();
        Assert.Equal([night, 0xFFFFFFFF], title.Order());
        Refusal.Contains("--background must be a color as RRGGBB", "lineup", NewPath(), Low, "--background", "night");
    }

    [Fact]
    public void ABackgroundOfTheSheetIsLeftOut()
    {
        var sheet = WritePng(3, Blue, Blue, Blue, Blue, Red, Blue, Blue, Blue, Blue);
        Assert.StartsWith("{\"width\":52,\"height\":78,", Show(sheet, "--empty", "0000FF", "--zoom", "20", "--numbered").Printed);
    }

    [Fact]
    public void NothingVanishesInTheBackground()
    {
        var gray = WritePng(1, Gray);
        var (at, printed) = Show(gray, "--zoom", "20", "--numbered");
        Assert.NotEqual(at(0, 0), at(16, 16));
        Assert.Equal(Gray, at(16, 16));
        Assert.DoesNotContain("note:", printed);
        Assert.EndsWith("\nnote: 1 pixel has the color of the background, so it can't be seen; use another --background", Show(gray, "--background", "A0A0A0").Printed);
        Assert.Contains("\nnote: 2 pixels have the color of the background, so they can't be seen;", Show(WritePng(1, Gray, Gray), "--background", "A0A0A0").Printed);
    }

    [Fact]
    public void WithoutZoomItIsTheMostThatFits()
    {
        var wide = WritePng(300, new uint[300].Select(_ => Red).ToArray());
        Assert.Contains("\"zoom\":\"6\"", Show(wide, "--numbered").Printed);
        Refusal.Contains("what fits: --zoom 1,6", "lineup", NewPath(), wide, "--zoom", "1,7", "--numbered");
        // Alone, 9 would fit below 2000 high. Both rows together don't.
        var high = WritePng(1, new uint[200].Select(_ => Red).ToArray());
        Refusal.Contains("what fits: --zoom 4,5", "lineup", NewPath(), high, "--zoom", "4,9", "--numbered");
        Refusal.Contains("is one of the inputs", "lineup", wide, wide);
    }
}
