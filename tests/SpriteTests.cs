using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

public class SpriteTests
{
    const uint Red = 0xFF0000FF, Blue = 0x0000FFFF, Glass = 0x0000FF80, Clear = 0;

    /// <summary>A red bar with a half transparent blue one over its right end.</summary>
    const string Bars = "size 4,2\n\ncolors:\nR FF0000 bar\nB 0000FF80\n\nlayer bar at 0,1\nRRR\n\nlayer glass at 2,0\nB.\nBB\n";

    static string Write(string text) => WriteText(text, ".sprite");

    static uint[] Draw(string text)
    {
        var output = NewPath();
        Cli.Run("draw", Write(text), output);
        return PixelsOf(output);
    }

    static string Create(string png, params string[] options)
    {
        var path = NewPath(".sprite");
        Cli.Run(["sprite", png, path, .. options]);
        return File.ReadAllText(path);
    }

    /// <summary>Changes one line, which has to be there exactly once.</summary>
    static string ChangeLine(string text, string from, string to)
    {
        var lines = text.Split('\n');
        lines[Array.IndexOf(lines, Assert.Single(lines, l => l == from))] = to;
        return string.Join('\n', lines);
    }

    [Fact]
    public void APngBecomesOneCroppedLayer()
    {
        var output = NewPath(".sprite");
        var png = WritePng(3, 0xFF000000, Clear, Clear, Clear, Red, Red, Clear, Glass, Red);
        Assert.Equal("{\"width\":3,\"height\":3,\"colors\":2,\"hiddenColorPixels\":1}", Cli.Run("sprite", png, output));
        Assert.Equal("size 3,3\n\ncolors:\nA FF0000\nB 0000FF80\n\nlayer base at 1,1\nAA\nBA\n", File.ReadAllText(output));
    }

    [Fact]
    public void ARoundTripKeepsEveryPixel()
    {
        uint[] pixels = [Clear, 0x102030FF, 0x10203080, 0x10203001, 0x102030FE, 0x112030FF, 0x102130FF, 0x102031FF, 0x000000FF, 0x00000001, 0xFFFFFFFF, Clear];
        Assert.Equal(pixels, Draw(Create(WritePng(4, pixels))));
        // Every character, each as a row of its own.
        pixels = [.. Enumerable.Range(0, 93).Select(i => (uint)i << 8 | 0xFF)];
        Assert.Equal(pixels, Draw(Create(WritePng(1, pixels))));
    }

    [Fact]
    public void ABoxBecomesTheWholeSprite() => Assert.Equal([Clear, Glass], Draw(Create(WritePng(3, Red, Red, Red, Red, Clear, Glass), "--box", "1,1,2,1")));

    [Fact]
    public void AnEmptyPictureIsASpriteWithoutLayers()
    {
        var text = Create(WritePng(2, Clear, Clear));
        Assert.Equal("size 2,1\n\ncolors:\n", text);
        Assert.Equal([Clear, Clear], Draw(text));
    }

    [Fact]
    public void LaterLayersAreBlendedInFront()
    {
        // Half blue over red keeps half of the red; over nothing it stays as it is.
        Assert.Equal([Clear, Clear, Glass, Clear, Red, Red, 0x7F0080FF, Glass], Draw(Bars));
        var reordered = "size 4,2\ncolors:\nR FF0000\nB 0000FF80\nlayer glass at 2,0\nB.\nBB\n\nlayer bar at 0,1\nRRR\n";
        Assert.Equal([Clear, Clear, Glass, Clear, Red, Red, Red, Glass], Draw(reordered));
    }

    [Fact]
    public void TwoPartlyTransparentPixelsBlend() =>
        Assert.Equal([0x5500AAC0], Draw("size 1,1\ncolors:\nR FF000080\nB 0000FF80\nlayer a at 0,0\nR\n\nlayer b at 0,0\nB"));

    [Fact]
    public void AHiddenLayerIsLeftOut() =>
        Assert.Equal([Clear, Clear, Clear, Clear, Red, Red, Red, Clear], Draw(ChangeLine(Bars, "layer glass at 2,0", "layer glass at 2,0 hidden")));

    [Fact]
    public void RecoloringMovingOrRedrawingIsOneLine()
    {
        Assert.Equal([Clear, Clear, Glass, Clear, 0x00FF00FF, 0x00FF00FF, 0x007F80FF, Glass], Draw(ChangeLine(Bars, "R FF0000 bar", "R 00FF00 bar")));
        Assert.Equal([Red, Red, 0x7F0080FF, Clear, Clear, Clear, Glass, Glass], Draw(ChangeLine(Bars, "layer bar at 0,1", "layer bar at 0,0")));
        Assert.Equal([Clear, Clear, Glass, Clear, Red, Clear, 0x7F0080FF, Glass], Draw(ChangeLine(Bars, "RRR", "R.R")));
    }

    [Fact]
    public void ALayerCanStickOutWithTransparentPixels() =>
        Assert.Equal([Red, Clear], Draw("size 2,1\ncolors:\nR FF0000\nlayer a at -1,-1\n...\n.R."));

    [Fact]
    public void RowsCanSpellAnything() =>
        Assert.Equal(7 * 3, Draw("size 7,3\ncolors:\nc 000001\no 000002\nl 000003\nr 000004\ns 000005\n: 000006\nlayer a at 0,0\n0 colors:\ncolors:\ncolors:\n").Count(p => p != Clear));

    [Fact]
    public void ColorsCanComeLastAndLinesCanEndWithCrLf() =>
        Assert.Equal([Red], Draw("size 1,1\r\n\r\nlayer a at 0,0\r\nR\r\n\r\ncolors:\r\nR FF0000\r\n"));

    [Fact]
    public void OtherCommandsReadASprite()
    {
        var sprite = Write(Bars);
        Assert.Contains("0,0,4,2\nx 0123\n0 ..", Cli.Run("pixels", sprite));
        Assert.Equal("{\"different\":0,\"bounds\":null}", Cli.Run("diff", sprite, WritePng(4, Draw(Bars))));
        Assert.EndsWith("\"area\":\"0,0,2,1\"}", Cli.Run("preview", NewPath(), "--view", $"A={sprite}:0,1,2,1 + {sprite}:0,0,1,1@1,0"));
        Assert.Equal("{\"rect\":\"0,0,4,2\",\"covered\":0}", Cli.Run("place", WritePng(4, new uint[8]), sprite, NewPath()));
    }

    [Theory]
    [InlineData("size 1,1\ncolors:\nA FF0000\nlayer a at 0,0\nB", "line 5: \"B\", pixel 1 of the row, has no color")]
    [InlineData("size 2,2\ncolors:\nA FF0000\nlayer a at 0,0\nAA\nA", "line 6: this row has 1 pixels, and the first one, on line 5, has 2")]
    [InlineData("size 1,3\ncolors:\nA FF0000\nlayer a at 0,0\nA\n\nA", "line 6: blank line inside the grid")]
    [InlineData("size 1,1\ncolors:\nA FF0000\nlayer a at 0,0\nA\nlayer a at 0,0\nA", "line 6: there already is a layer \"a\", on line 4")]
    [InlineData("size 1,1\ncolors:\nA FF0000\nlayer at 0,0\nA", "line 4: expected \"layer <name> at x,y\"")]
    [InlineData("size 1,1\ncolors:\nA FF0000\nlayer left arm at 0,0\nA", "line 4: expected \"layer <name> at x,y\", with the name in one word")]
    [InlineData("size 1,1\ncolors:\nA FF0000\nlayer a at 0\nA", "line 4: expected \"layer <name> at x,y\"")]
    [InlineData("size 1,1\ncolors:\nA FF0000\nlayer a at 0,0 hiden\nA", "line 4: expected \"layer <name> at x,y\"")]
    [InlineData("size 1,1\ncolors:\nA FF0000\nlayer a at 0,0\n\nlayer b at 0,0\nA", "line 4: layer \"a\" has no rows")]
    [InlineData("size 1,1\ncolors:\nA FF0000\nlayer a at 0,0", "line 4: layer \"a\" has no rows")]
    [InlineData("size 2,1\ncolors:\nA FF0000\nlayer a at 1,0\nAA", "line 5: pixel 2 of the row is at 2,0, outside the 2x1 sprite; move layer \"a\"")]
    [InlineData("size 1,1\ncolors:\nA FF0000\nlayer a at 0,1 hidden\nA", "line 5: pixel 1 of the row is at 0,1, outside")]
    [InlineData("size 1,1\ncolors:\nA FF0000\nlayer a at -1,0\nAA", "layer \"a\" starts at -1,0")]
    [InlineData("size 1,1\ncolors:\nA FF0000\nlayer a at 2147483647,0\n.A", "pixel 2 of the row is at 2147483648,0")]
    [InlineData("size 1,1\ncolors:\nA FF0000\nA 00FF00", "line 4: \"A\" already has a color")]
    [InlineData("size 1,1\ncolors:\nA FF0000\n\ncolors:", "line 5: there already is a \"colors:\" list")]
    [InlineData("size 1,1\nAA", "line 2: expected \"colors:\" or \"layer <name> at x,y\"")]
    [InlineData("size 1,1\nlayer a at 0,0\n.", "no \"colors:\" line")]
    [InlineData("colors:\nA FF0000", "line 1: a sprite starts with its size")]
    [InlineData("size 0,1", "line 1: expected a width and height from 1 to 16384")]
    [InlineData("size 16385,1", "line 1: expected a width and height from 1 to 16384")]
    [InlineData("\n", "is empty; a sprite starts with its size")]
    public void DrawRefusesABadSpriteAndWritesNothing(string text, string message)
    {
        var output = NewPath();
        Refusal.Contains(message, "draw", Write(text), output);
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void ASpriteWithAnotherExtensionIsRefused() => Refusal.Contains("its name has to end in .sprite", "draw", WriteText(Bars), NewPath());

    [Fact]
    public void MoreColorsThanCharactersIsRefused() => Refusal.Contains("has 94 colors, and a sprite can hold 93; keep this art as a PNG",
        "sprite", WritePng(94, [.. Enumerable.Range(0, 94).Select(i => (uint)i << 8 | 0xFF)]), NewPath(".sprite"));

    [Fact]
    public void ASpriteIsNeverReplaced()
    {
        var sprite = Write(Bars);
        Refusal.Contains("already exists", "sprite", WritePng(1, Red), sprite);
        Refusal.Contains("the output must be a .sprite", "sprite", WritePng(1, Red), NewPath());
        Assert.Equal(Bars, File.ReadAllText(sprite));
    }

    [Fact]
    public void TheSpriteInTheHelpWorks()
    {
        var lines = Cli.Run("sprite", "--help").Split('\n').SkipWhile(l => l != "  size 8,6").TakeWhile(l => l == "" || l.StartsWith("  "));
        Assert.Equal(8 * 6, Draw(string.Join('\n', lines)).Length);
    }
}

public class LayerTests
{
    const uint Red = 0xFF0000FF, Blue = 0x0000FFFF, Green = 0x00FF00FF, Clear = 0;

    // The letters are not in the order the tool gives them out, B is free, and nothing is laid out the way it writes files.
    const string Before = "size 3,2\ncolors:\nC FF0000   main\n A 00FF00FF unused\n\n\nlayer base  at 0,1\n0 CCC";

    static string Add(string before, string png, params string[] options)
    {
        var path = WriteText(before, ".sprite");
        Cli.Run(["layer", path, png, "hat", .. options]);
        return File.ReadAllText(path);
    }

    [Fact]
    public void OnlyAddsLinesAndReusesColors() => Assert.Equal(
        "size 3,2\ncolors:\nC FF0000   main\n A 00FF00FF unused\nB 0000FF\n\n\nlayer base  at 0,1\n0 CCC\n\nlayer hat at 1,0\nBC\n.A\n",
        Add(Before, WritePng(2, Blue, Red, Clear, Green), "--at", "1,0"));

    // Two characters share a color, and a pose is drawn again with more rows and a color that is new.
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void AReplacedLayerOnlyChangesItsOwnLines(string end)
    {
        var before = "size 4,4\ncolors:\nA 000000\nb 000000 edge\n\nlayer back at 0,0\nA\n\nlayer pose at 1,1 hidden\n1 AA\n\nlayer front at 0,0\nA".Replace("\n", end);
        var path = WriteText(before, ".sprite");
        // No box line and not as big as the sprite, so it goes where the layer was. b needs no color of its own here.
        Assert.Equal("{\"layer\":\"1,1,2,2\",\"line\":10}", Cli.Run("layer", path, WriteText("b.\nAZ\ncolors:\nZ FF0000\n"), "pose", "--replace"));
        Assert.Equal(before.Replace("b 000000 edge", $"b 000000 edge{end}B FF0000").Replace("1 AA", $"b.{end}AB"), File.ReadAllText(path));
        // An image, and another place.
        Cli.Run("layer", path, WritePng(1, Red), "pose", "--replace", "--at", "3,0");
        Assert.Equal(before.Replace("b 000000 edge", $"b 000000 edge{end}B FF0000").Replace("pose at 1,1", "pose at 3,0").Replace("1 AA", "B"), File.ReadAllText(path));
        // The last layer has no line end.
        Cli.Run("layer", path, WriteText("box 1,2,1,2\nb\nb"), "front", "--replace");
        Assert.EndsWith($"layer front at 1,2{end}b{end}b", File.ReadAllText(path));
        Refusal.Contains("there is no layer \"other\"", "layer", path, WritePng(1, Red), "other", "--replace");
        Refusal.Contains("leave out --behind", "layer", path, WritePng(1, Red), "pose", "--replace", "--behind", "front");
        Refusal.Contains("line 1: \"Q\", pixel 1 of the row, has no color", "layer", path, WriteText("Q"), "pose", "--replace");
    }

    [Fact]
    public void ALayerIsDrawnOverAFrameAndReadAgainWithoutIt()
    {
        // A 2x2 frame at 4,2 of a picture.
        var sheet = WritePng(6, [.. Enumerable.Range(0, 24).Select(i => i switch { 16 => Green, 17 => Blue, 23 => Blue, _ => Clear })]);
        var path = WriteText("size 2,2\ncolors:\nA 0000FF\nC FF0000\n\nlayer base at 0,0\nA\n", ".sprite");
        var grid = Cli.Run("pixels", path + "#new", "--over", sheet + ":4,2,2,2");
        Assert.Equal($"box 0,0,2,2\nx 01\n0 DB\n1 .B\ncolors:\nA 0000FF 0\nC FF0000 0\nB under 0000FF 2\nD under 00FF00 1\nnote: {path} has no layer \"new\" yet, only base", grid);
        // What is drawn covers the frame, and what is left of the frame isn't part of the layer.
        Cli.Run("layer", path, WriteText(grid.Replace("1 .B", "1 CB")), "new");
        Assert.EndsWith("\nlayer new at 0,1\nC\n", File.ReadAllText(path));
        Assert.Contains("\n0 DB\n1 CB\n", Cli.Run("pixels", path + "#new", "--over", sheet + ":4,2,2,2"));
        // The sprite's corner 1 to the right in the frame.
        Assert.Contains("\n0 B.\n1 CB\n".Replace("CB", "C."), Cli.Run("pixels", path + "#new", "--over", sheet + ":4,2,2,2", "--at", "1,0").Replace("1 CB", "1 C."));
        Refusal.Contains("give --at x,y", "pixels", path, "--over", sheet);
        Refusal.Contains("--at is only for --over", "pixels", path, "--at", "0,0");
    }

    [Theory]
    [InlineData("size 1,1\r\n\r\ncolors:\r\nA 000000\r\n\r\nlayer a at 0,0\r\nA\r\n\r\nlayer b at 0,0\r\nA\r\n",
        "size 1,1\r\n\r\ncolors:\r\nA 000000\r\nB FF0000\r\n\r\nlayer a at 0,0\r\nA\r\n\r\nlayer new at 0,0\r\nB\r\n\r\nlayer b at 0,0\r\nA\r\n", 10)]
    // The colors can also be below the layers.
    [InlineData("size 1,1\nlayer b at 0,0\nA\n\ncolors:\nA 000000\n", "size 1,1\nlayer new at 0,0\nB\n\nlayer b at 0,0\nA\n\ncolors:\nA 000000\nB FF0000\n", 2)]
    public void ALayerGoesRightBehindAnother(string before, string after, int line)
    {
        var path = WriteText(before, ".sprite");
        Assert.Equal($"{{\"layer\":\"0,0,1,1\",\"line\":{line}}}", Cli.Run("layer", path, WritePng(1, Red), "new", "--behind", "b"));
        Assert.Equal(after, File.ReadAllText(path));
        Refusal.Contains("there is no layer \"x\"", "layer", path, WritePng(1, Red), "other", "--behind", "x");
    }

    [Fact]
    public void KeepsCrLfAndTheByteOrderMark()
    {
        var path = WriteText("");
        path = Path.ChangeExtension(path, ".sprite");
        File.WriteAllText(path, "size 1,1\r\ncolors:\r\n", new System.Text.UTF8Encoding(true));
        Assert.Equal("{\"layer\":\"0,0,1,1\",\"line\":5}", Cli.Run("layer", path, WritePng(1, Red), "a"));
        Assert.Equal("\uFEFFsize 1,1\r\ncolors:\r\nA FF0000\r\n\r\nlayer a at 0,0\r\nA\r\n", System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(path)));
    }

    [Fact]
    public void IsCroppedToWhatIsVisible()
    {
        var png = WritePng(3, Clear, Clear, Clear, Red, Clear, Blue);
        Assert.EndsWith("\nlayer hat at 1,1\nB\n", Add(Before, png, "--box", "1,0,2,2", "--at", "0,0"));
        // Transparent edges may stick out.
        Assert.EndsWith("\nlayer hat at 0,0\nC.B\n", Add(Before, png, "--at", "0,-1"));
    }

    [Theory]
    [InlineData("the layer's visible pixels would take up 2,0,2,1, outside the 3x2 sprite", "hat", "--at", "2,0")]
    [InlineData("the layer's visible pixels would take up 2147483647,0,2,1, outside", "hat", "--at", "2147483647,0")]
    [InlineData("there already is a layer \"base\", on line 7", "base")]
    [InlineData("a layer's name is one word", "left arm")]
    [InlineData("a layer's name is one word", "")]
    [InlineData("box 0,0,3,1 is outside the 2x1 image", "hat", "--box", "0,0,3,1")]
    public void RefusesAndLeavesTheFileAlone(string message, string name, params string[] options)
    {
        var path = WriteText(Before, ".sprite");
        Refusal.Contains(message, ["layer", path, WritePng(2, Red, Red), name, .. options]);
        Assert.Equal(Before, File.ReadAllText(path));
    }

    [Fact]
    public void AnInvisibleImageIsRefused() => Refusal.Contains("nothing is visible in 0,0,1,1", "layer", WriteText(Before, ".sprite"), WritePng(1, Clear), "a");

    [Fact]
    public void ColorsPastTheLimitAreRefused() => Refusal.Contains("with this layer the sprite has 94 colors, and a sprite can hold 93",
        "layer", WriteText(Before.Replace("size 3", "size 92"), ".sprite"), WritePng(92, [.. Enumerable.Range(1, 92).Select(i => (uint)i << 8 | 0xFF)]), "a");

    [Fact]
    public void AddingToAPngIsRefused() => Refusal.Contains("expected a .sprite file", "layer", WritePng(1, Red), WritePng(1, Red), "a");
}
