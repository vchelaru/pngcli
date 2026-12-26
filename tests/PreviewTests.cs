using StbImageSharp;
using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

public class PreviewTests
{
    const uint Red = 0xFF0000FF, Blue = 0x0000FFFF, Glass = 0x0000FF80, Clear = 0;
    const uint Background = 0x282830FF, Light = 0xCCCCCCFF, Dark = 0x999999FF;
    // The gap around views, and the title above each.
    const int Left = 16, Top = 16 + 20;

    static Func<int, int, uint> Show(params string[] args) => Show(out _, args);

    static Func<int, int, uint> Show(out string printed, params string[] args)
    {
        var output = NewPath();
        printed = Cli.Run(["preview", output, .. args]);
        var pixels = PixelsOf(output);
        var width = ImageInfo.FromStream(new MemoryStream(File.ReadAllBytes(output)))!.Value.Width;
        return (x, y) => pixels[y * width + x];
    }

    [Fact]
    public void EachPixelBecomesASquareAndTransparencyACheckerboard()
    {
        var at = Show(out var printed, "--view", $"A={WritePng(2, Red, Clear)}", "--zoom", "16");
        Assert.Equal("{\"width\":64,\"height\":68,\"zoom\":16,\"area\":\"0,0,2,1\"}", printed);
        Assert.Equal([Background, Red, Red, Light, Light, Dark, Background], new[] { 15, 16, 31, 32, 39, 40, 48 }.Select(x => at(x, Top)));
        Assert.Equal([Background, Red, Red, Background], new[] { Top - 1, Top, Top + 15, Top + 16 }.Select(y => at(Left, y)));
    }

    [Fact]
    public void ABoxShowsOnlyThatPart()
    {
        var at = Show(out var printed, "--view", $"A={WritePng(3, Red, Red, Red, Red, Blue, Red)}:1,1,1,1", "--zoom", "1");
        Assert.EndsWith("\"area\":\"0,0,1,1\"}", printed);
        Assert.Equal((Blue, Background), (at(Left, Top), at(Left + 1, Top)));
    }

    [Fact]
    public void LaterImagesAreBlendedOnTopAtTheirPosition()
    {
        var (head, hat) = (WritePng(2, Red, Red, Red, Red), WritePng(2, Glass, Clear));
        Assert.Equal([Red, 0x7F0080FF], Pixels($"A={head} + {hat}@1,1", 0, 1));
        Assert.Equal([Red, Red], Pixels($"A={hat}@1,1 + {head}", 0, 1));

        static uint[] Pixels(string view, int x, int y)
        {
            var at = Show("--view", view, "--zoom", "1");
            return [at(Left + x, Top + y), at(Left + x + 1, Top + y)];
        }
    }

    [Fact]
    public void EveryViewShowsTheAreaThatHoldsAllImages()
    {
        var head = WritePng(1, Red);
        var at = Show(out var printed, "--view", $"A={head}", "--view", $"B={head} + {WritePng(1, Blue)}@-1,-2", "--zoom", "20");
        Assert.EndsWith("\"area\":\"-1,-2,2,3\"}", printed);
        // The head is in the same place in both, although only the second has something above and beside it.
        var second = Left + 40 + Left;
        Assert.Equal([Light, Red, Blue, Red], [at(Left, Top), at(Left + 20, Top + 40), at(second, Top), at(second + 20, Top + 40)]);
    }

    [Fact]
    public void ViewsAreLinedUpAtTheBottomOfTheirFirstImage()
    {
        var (low, high) = (WritePng(1, Red), WritePng(1, Blue, Blue, Blue));
        var at = Show(out var printed, "--view", $"A={low}", "--view", $"B={high}", "--zoom", "20");
        Assert.EndsWith("\"area\":\"0,0,1,3\"}", printed);
        Assert.Equal([Light, Red, Blue], [at(Left, Top), at(Left, Top + 40), at(Left + 20 + 16, Top + 40)]);
        // A position given to a first image counts from the top.
        at = Show("--view", $"A={low}@0,0", "--view", $"B={high}", "--zoom", "20");
        Assert.Equal([Red, Dark], [at(Left, Top), at(Left, Top + 40)]);
    }

    [Fact]
    public void TheNumberOfColumnsCanBeChosen()
    {
        string[] views = [.. "ABC".SelectMany(t => new[] { "--view", $"{t}={WritePng(1, Red)}" })];
        Show(out var printed, [.. views, "--zoom", "20", "--columns", "1"]);
        Assert.StartsWith("{\"width\":52,\"height\":184,", printed);
        Show(out printed, [.. views, "--zoom", "20", "--columns", "3"]);
        Assert.StartsWith("{\"width\":124,\"height\":72,", printed);
        Refusal.Contains("--columns must be a whole number", ["preview", NewPath(), .. views, "--columns", "0"]);
    }

    [Fact]
    public void OnionShowsTheViewBeforeFaintlyBehind()
    {
        var (low, high) = (WritePng(1, Red), WritePng(1, Blue, Blue));
        string[] views = ["--view", $"A={high}", "--view", $"B={low}", "--view", $"C={low}", "--zoom", "20", "--columns", "3"];
        var at = Show([.. views, "--onion"]);
        var next = Left + 20 + 16;
        // 40% of blue over the light square; only what the view itself leaves open, and only of the view right before.
        Assert.Equal([Blue, 0x7A7AE0FFu, Red, Light], [at(Left, Top), at(next, Top), at(next, Top + 20), at(next + 36, Top)]);
        Assert.Equal(Light, Show(views)(next, Top));
        Refusal.Contains("needs two views", "preview", NewPath(), "--view", $"A={low}", "--onion");
    }

    [Fact]
    public void EachViewHasItsTitleAbove()
    {
        var image = WritePng(1, Red);
        var at = Show("--view", $"I={image}", "--view", $" After it ={image}", "--zoom", "1");
        // The titles are wider than the views, so the second one goes below: a title, a pixel of image and a gap further.
        var second = 16 + 20 + 1 + 16;
        // The second row of pixels of an I and of an A.
        Assert.Equal(("..#..", "#...#"), (Row(16), Row(second)));

        string Row(int top) => string.Concat(Enumerable.Range(0, 5).Select(i => at(Left + i * 2, top + 2) == 0xFFFFFFFF ? '#' : '.'));
    }

    [Fact]
    public void LettersGoBelowTheLineAndTheirBowlsAreAsHighAsOtherLetters()
    {
        var at = Show("--view", $"apgqy={WritePng(1, Red)}", "--zoom", "1");
        Assert.Equal(["..............................", "..............................", ".###..####...####..####.#...#.", "....#.#...#.#...#.#...#.#...#.",
            ".####.#...#.#...#.#...#.#...#.", "#...#.#...#.#...#.#...#.#...#.", ".####.####...####..####..####.", "......#.........#.....#.....#.", "......#......###......#..###.."],
            Enumerable.Range(0, 9).Select(y => string.Concat(Enumerable.Range(0, 30).Select(x => at(Left + x * 2, 16 + y * 2) == 0xFFFFFFFF ? '#' : '.'))));
    }

    [Theory]
    [InlineData(10, 10), InlineData(300, 6), InlineData(1900, 1)]
    public void WithoutZoomItIsTheMostThatFitsUpTo10(int width, int zoom)
    {
        Show(out var printed, "--view", $"A={WritePng(width, new uint[width])}");
        Assert.Contains($"\"zoom\":{zoom},", printed);
    }

    [Fact]
    public void TheInputsStayAsTheyAre()
    {
        var (head, hat) = (WritePng(1, Red), WritePng(1, Glass));
        var before = File.ReadAllBytes(head).Concat(File.ReadAllBytes(hat)).ToArray();
        Show("--view", $"A={head} + {hat}");
        Assert.Equal(before, File.ReadAllBytes(head).Concat(File.ReadAllBytes(hat)));
    }

    [Theory]
    [InlineData("IMAGE", "expected --view \"<title>=<image>\"")]
    [InlineData("=IMAGE", "expected --view \"<title>=<image>\"")]
    [InlineData("A=", "expected a .png, .sprite, .sheet, .achj or .achx file: \"\"")]
    [InlineData("A=IMAGE + ", "expected a .png, .sprite, .sheet, .achj or .achx file: \"\"")]
    [InlineData("A=IMAGE + hat", "expected a .png, .sprite, .sheet, .achj or .achx file: \"hat\"")]
    [InlineData("A=no.png", "file not found: no.png")]
    [InlineData("A=IMAGE:0,0,1", "expected x,y,w,h in whole pixels, with w and h above 0: 0,0,1")]
    [InlineData("A=IMAGE@4", "expected x,y in whole pixels: 4")]
    [InlineData("A=IMAGE@0,0:0,0,1,1", "expected x,y in whole pixels: 0,0:0,0,1,1")]
    [InlineData("A=IMAGE 4,4", ":x,y,w,h, with what follows the file optional")]
    [InlineData("A=IMAGE:0,0,3,1", "box 0,0,3,1 is outside the 2x1 image")]
    [InlineData("A=IMAGE + IMAGE@2147483647,0", "each view is 2147483649x1 pixels, so show a smaller box or fewer views")]
    public void RefusesABadViewAndWritesNothing(string view, string message)
    {
        var output = NewPath();
        Refusal.Contains(message, "preview", output, "--view", view.Replace("IMAGE", WritePng(2, Red, Red)));
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void NoViewIsRefused() => Refusal.Contains("give at least one --view", "preview", NewPath());

    [Theory]
    [InlineData("0"), InlineData("-2"), InlineData("1.5"), InlineData("x")]
    public void ABadZoomIsRefused(string zoom) => Refusal.Contains("--zoom must be a whole number above 0", "preview", NewPath(), "--view", $"A={WritePng(1, Red)}", "--zoom", zoom);

    [Fact]
    public void ATooBigPictureIsRefused() => Refusal.Contains("the picture would be 2032x1052 at zoom 1000, over the limit of 2000x2000; what fits: --columns 1 --zoom 984",
        "preview", NewPath(), "--view", $"A={WritePng(2, Red, Red)}", "--zoom", "1000");

    [Fact]
    public void ACellCanBeLeftEmptyAndARowEndEarly()
    {
        string a = $"A={WritePng(1, Red)}", b = $"B={WritePng(1, Blue)}";
        // At zoom 1 a cell is as wide as its title: 1 letter of 5 pixels, twice as large.
        const int cell = 10 + 16, row = 20 + 1 + 16;
        var at = Show(out var printed, "--view", a, "--view", "empty", "--view", b, "--view", "new-row", "--view", b, "--zoom", "1");
        Assert.Equal($"{{\"width\":{16 + 3 * cell},\"height\":{16 + 2 * row},\"zoom\":1,\"area\":\"0,0,1,1\"}}", printed);
        Assert.Equal([Red, Background, Blue], new[] { 0, 1, 2 }.Select(i => at(Left + i * cell, Top)));
        Assert.Equal([Blue, Background, Background], new[] { 0, 1, 2 }.Select(i => at(Left + i * cell, Top + row)));
        at = Show(out printed, "--view", a, "--view", "new-row", "--view", b, "--zoom", "1", "--columns", "2");
        Assert.StartsWith($"{{\"width\":{16 + 2 * cell},", printed);
        Assert.Equal((Background, Blue), (at(Left + cell, Top), at(Left, Top + row)));
        Refusal.Contains("nothing to show", "preview", NewPath(), "--view", "empty");
        // Other columns would break the rows.
        Assert.DoesNotContain("or --columns", Assert.Throws<CliError>(() => Cli.Run("preview", NewPath(), "--view", a, "--view", "new-row", "--view", b, "--zoom", "1000")).Message);
    }

    [Fact]
    public void TheViewBeforeAnEmptyCellIsTheOneBehind()
    {
        var (a, b) = (WritePng(2, Red, Clear), WritePng(2, Clear, Blue));
        var at = Show("--view", $"A={a}", "--view", "empty", "--view", $"B={b}", "--onion", "--columns", "3", "--zoom", "10");
        Assert.NotEqual(Light, at(Left + 2 * (20 + 16), Top));
    }
}

public class OutputTests
{
    const uint Red = 0xFF0000FF, Blue = 0x0000FFFF;

    [Fact]
    public void AnOutputThatIsAnInputIsRefused()
    {
        var (a, b) = (WritePng(1, Red), WritePng(1, Blue));
        foreach (var args in new string[][]
        {
            ["place", a, b, a, "--at", "0,0"], ["place", a, b, b, "--at", "0,0"],
            ["diff", a, b, "--out", a], ["diff", a, b, "--out", b.ToUpperInvariant()],
            ["preview", b, "--view", $"A={a} + {b}"],
        }) Refusal.Contains("is one of the inputs", args);
        Assert.Equal([Red, Blue], [.. PixelsOf(a), .. PixelsOf(b)]);
    }

    [Fact]
    public void AnOutputThatIsNotAPngIsRefused()
    {
        var grid = WriteText("A\ncolors:\nA FF0000");
        var png = WritePng(1, Red);
        foreach (var args in new string[][] { ["draw", grid, grid], ["place", png, png, grid], ["diff", png, png, "--out", grid], ["preview", grid, "--view", $"A={png}"] })
            Refusal.Contains("the output must be a .png", args);
        Assert.Equal("A\ncolors:\nA FF0000", File.ReadAllText(grid));
    }

    [Fact]
    public void AnOutputInAMissingFolderIsRefused() =>
        Refusal.Contains("folder not found: ", "draw", WriteText("A\ncolors:\nA FF0000"), Path.Combine(NewPath(""), "out.png"));

    [Fact]
    public void DrawingAPngIsRefused() => Refusal.Contains("is a PNG; draw takes a sprite, a sheet or a grid", "draw", WritePng(1, Red), NewPath());

    [Fact]
    public void AnImageBiggerThanTheSheetIsRefused() =>
        Refusal.Contains("the 2x1 image is bigger than the 1x1 sheet", "place", WritePng(1, Red), WritePng(2, Red, Red), NewPath());
}
