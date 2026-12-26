using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

public class ShapeTests
{
    // Spaces, notes and characters the tool would not write itself.
    const string Before = "size 7,6\ncolors:\nK 000000   line\nB FF0000\nC FF0000 the same color\n\nlayer  dot at 2,2\n0 .B.\n1 BBB\n\n";

    static string Add(string text, params string[] options)
    {
        var path = WriteText(text, ".sprite");
        Cli.Run(["shape", path, "dot", "ring", .. options]);
        return File.ReadAllText(path);
    }

    [Fact]
    public void GrowsTheOtherLayerAndOnlyAddsLines()
    {
        // The dot is a T upside down; one pixel around it, corners left out.
        Assert.Equal(Before + "\nlayer ring at 1,1\n..K..\n.KCK.\nKCCCK\n.KKK.\n", Add(Before, "--outline", "K", "--fill", "C"));
        Assert.Equal(Before.Replace("same color\n", "same color\nA 00FF0080\n") + "\nlayer ring at 1,1\n..A..\n.ABA.\nABBBA\n.AAA.\n", Add(Before, "--outline", "00FF0080", "--fill", "FF0000", "--grow", "1"));
    }

    [Fact]
    public void GrowsByMoreThanOneRoundly() => Assert.EndsWith("layer ring at 2,2\n..K..\n.K.K.\nK...K\n.K.K.\n..K..\n",
        Add("size 9,9\ncolors:\nK 000000\nlayer dot at 4,4\nK\n", "--outline", "K", "--fill", ".", "--grow", "2"));

    [Fact]
    public void WithoutGrowingItIsTheSameShape() => Assert.EndsWith("\nlayer ring at 2,2\n.K.\nKKK\n", Add(Before, "--outline", "K", "--fill", "B", "--grow", "0"));

    /// <summary>The rows of a new layer around these.</summary>
    static string Around(string rows, params string[] options)
    {
        var text = Add($"size 20,20\ncolors:\nK 000000\nlayer dot at 4,4\n{rows}\n", ["--outline", "K", "--fill", "K", "--grow", "0", .. options]);
        return text[text.IndexOf("layer ring", StringComparison.Ordinal)..].TrimEnd();
    }

    [Fact]
    public void SymmetricalAddsWhatOnlyOneSideHas()
    {
        // The axis is where the most pixels already match, so a tuft on one side doesn't move it.
        const string tuft = "KK.......\n.KKKKK...\nKKKKKKK..\nKKKKKKK..\nKKKKKKKKK";
        Assert.Equal("layer ring at 2,4\n..KK...KK..\n...KKKKK...\n..KKKKKKK..\n..KKKKKKK..\nKKKKKKKKKKK", Around(tuft, "--symmetrical", "left-right"));
        Assert.Equal("layer ring at 4,4\nKKK\nK..\nKKK", Around("KKK\nK..\nKK.", "--symmetrical", "top-bottom"));
        // An even width has its axis between two pixels.
        Assert.Equal("layer ring at 4,4\nK..K\nKKKK", Around("K...\nKKKK", "--symmetrical", "left-right"));
    }

    [Fact]
    public void RoundGoesFromStraightLinesToACircle()
    {
        const string cross = "....K....\n.........\n.........\n.........\nK.......K\n.........\n.........\n.........\n....K....";
        Assert.Equal("layer ring at 4,4\n....K....\n...KKK...\n..KKKKK..\n.KKKKKKK.\nKKKKKKKKK\n.KKKKKKK.\n..KKKKK..\n...KKK...\n....K....", Around(cross, "--round", "1"));
        Assert.Equal("layer ring at 4,4\n...KKK...\n.KKKKKKK.\n.KKKKKKK.\nKKKKKKKKK\nKKKKKKKKK\nKKKKKKKKK\n.KKKKKKK.\n.KKKKKKK.\n...KKK...", Around(cross, "--round", "100"));
    }

    [Fact]
    public void RoundCoversTheLayerAndLeavesNoBumps()
    {
        var random = new Random(1);
        for (var i = 0; i < 40; i++)
        {
            var rows = Enumerable.Range(0, 9).Select(_ => string.Concat(Enumerable.Range(0, 11).Select(_ => random.Next(3) == 0 ? 'K' : '.'))).Append("KKKKKKKKKKK").Prepend("KKKKKKKKKKK").ToArray();
            var lines = Around(string.Join('\n', rows), "--round", $"{1 + random.Next(100)}").Split('\n');
            var at = lines[0].Split(' ')[^1].Split(',').Select(int.Parse).ToArray();
            for (var y = 0; y < rows.Length; y++)
                for (var x = 0; x < 11; x++)
                    if (rows[y][x] == 'K') Assert.Equal('K', lines[1 + y + 4 - at[1]][x + 4 - at[0]]);
            Assert.All(lines[1..], row => Assert.DoesNotContain('.', row.Trim('.')));
        }
    }

    [Fact]
    public void WhatIsOutsideTheBoxDoesNotChangeARoundShape() =>
        Assert.Equal("layer ring at 5,4\n.K.\nKKK", Around("..K.....\n.KKK....\nKKKKKKKK\nKKKKKKKK", "--round", "100", "--box", "0,0,20,6"));

    [Theory]
    [InlineData("--round must be a whole number from 1 to 100: 0", "--round", "0")]
    [InlineData("--symmetrical must be left-right or top-bottom, the sides to make alike: left", "--symmetrical", "left")]
    [InlineData("no part of layer \"dot\" is in box 0,0,7,1", "--round", "50", "--box", "0,0,7,1")]
    public void RoundRefusals(string message, params string[] options) =>
        Refusal.Contains(message, ["shape", WriteText(Before, ".sprite"), "dot", "ring", "--outline", "K", "--fill", "B", .. options]);

    [Fact]
    public void ABoxCutsItAndTheOutlineFollowsTheCut() =>
        Assert.EndsWith("\nlayer ring at 1,1\n..K..\n.KBK.\nKKKKK\n", Add(Before, "--outline", "K", "--fill", "B", "--box", "0,0,7,4"));

    [Theory]
    [InlineData("--left 1 --top 1 --right 1\"", "K", "B", "--grow", "3", "--box", "0,0,7,4")]
    [InlineData("--left 1 --top 1 --right 1 --bottom 1\"", "K", "B", "--grow", "3")]
    [InlineData("no part of the shape is in box 0,0,1,1", "K", "B", "--box", "0,0,1,1")]
    [InlineData("box 0,0,8,1 is outside the 7x6 sprite", "K", "B", "--box", "0,0,8,1")]
    [InlineData("\"Z\" has no color in the sprite", "Z", "B")]
    [InlineData("expected a character of the sprite, or a color as RRGGBB", "K", "red")]
    [InlineData("that isn't fully transparent: \"FF000000\"", "K", "FF000000")]
    [InlineData("the outline can't be transparent", ".", "B")]
    [InlineData("--grow must be a whole number from 0 to 64: 65", "K", "B", "--grow", "65")]
    public void RefusesAndLeavesTheFileAlone(string message, string outline, string fill, params string[] options)
    {
        var path = WriteText(Before, ".sprite");
        Refusal.Contains(message, ["shape", path, "dot", "ring", "--outline", outline, "--fill", fill, .. options]);
        Assert.Equal(Before, File.ReadAllText(path));
    }

    [Fact]
    public void TheResizeInTheRefusalMakesRoom()
    {
        var path = WriteText(Before, ".sprite");
        Cli.Run("resize", path, "--left", "1", "--top", "1", "--right", "1", "--bottom", "1");
        Assert.Equal("{\"layer\":\"0,0,9,8\",\"line\":12}", Cli.Run("shape", path, "dot", "ring", "--outline", "K", "--fill", "B", "--grow", "3"));
    }

    [Fact]
    public void BadLayersAndAMissingColorAreRefused()
    {
        var path = WriteText(Before, ".sprite");
        Refusal.Contains("there is no layer \"hat\"; the sprite has dot", "shape", path, "hat", "ring", "--outline", "K", "--fill", "B");
        Refusal.Contains("there already is a layer \"dot\", on line 7", "shape", path, "dot", "dot", "--outline", "K", "--fill", "B");
        Refusal.Contains("--fill is needed", "shape", path, "dot", "ring", "--outline", "K");
        Refusal.Contains("expected a .sprite file", "shape", WritePng(1, 0xFF), "dot", "ring", "--outline", "K", "--fill", "B");
    }
}

public class ResizeTests
{
    const string Before = "\r\n size  3,2 \r\ncolors:\r\nA FF0000 3,2\r\n\r\nlayer  a at 0,1   hidden\r\n.A\r\n\r\nlayer 1,0 at 1,0\r\nAA\r\n";

    static string Resize(params string[] options)
    {
        var path = WriteText(Before, ".sprite");
        Cli.Run(["resize", path, .. options]);
        return File.ReadAllText(path);
    }

    [Fact]
    public void OnlyTheSizeAndPositionsChange() => Assert.Equal(
        Before.Replace("size  3,2", "size  6,7").Replace("a at 0,1", "a at 1,3").Replace("1,0 at 1,0", "1,0 at 2,2"), Resize("--left", "1", "--top", "2", "--right", "2", "--bottom", "3"));

    [Fact]
    public void RightAndBottomChangeOnlyTheSizeLine() => Assert.Equal(Before.Replace("size  3,2", "size  4,3"), Resize("--right", "1", "--bottom", "1"));

    [Fact]
    public void EmptySpaceCanBeTakenAway()
    {
        var path = WriteText("size 3,1\ncolors:\nA FF0000\nlayer a at 0,0\n.A.", ".sprite");
        Assert.Equal("{\"width\":1,\"height\":1,\"before\":\"-1,0,3,1\"}", Cli.Run("resize", path, "--left", "-1", "--right", "-1"));
        Assert.Equal("size 1,1\ncolors:\nA FF0000\nlayer a at -1,0\n.A.", File.ReadAllText(path));
    }

    [Theory]
    [InlineData("layer \"1,0\" would be cut off: its visible pixels would take up 1,0,2,1 of 2x2", "--right", "-1")]
    [InlineData("layer \"1,0\" would be cut off", "--top", "-1")]
    [InlineData("layer \"a\" would be cut off", "--bottom", "-1")]
    [InlineData("the sprite would be 3x0", "--bottom", "-2")]
    [InlineData("the sprite would be 16387x2", "--left", "16384")]
    [InlineData("--left must be a whole number of pixels", "--left", "1.5")]
    [InlineData("nothing to change", "--left", "0")]
    [InlineData("nothing to change")]
    public void RefusesAndLeavesTheFileAlone(string message, params string[] options)
    {
        var path = WriteText(Before, ".sprite");
        Refusal.Contains(message, ["resize", path, .. options]);
        Assert.Equal(Before, File.ReadAllText(path));
    }
}

public class PictureTests
{
    const uint Red = 0xFF0000FF, Blue = 0x0000FFFF, Clear = 0;
    const string Text = "size 3,2\ncolors:\nR FF0000\nQ FF0000\nB 0000FF\nlayer back at 0,0\nRRQ\n\nlayer front at 1,0 hidden\nB\nB\n";

    [Fact]
    public void ALayerIsPrintedWhereItIsWithTheSpritesCharacters()
    {
        var sprite = WriteText(Text, ".sprite");
        Assert.Equal("box 0,0,3,2\nx 012\n0 .B.\n1 .B.\ncolors:\nB 0000FF 2", Cli.Run("pixels", sprite + "#front"));
        Assert.Equal("box 1,0,2,1\nx 12\n0 RR\ncolors:\nR FF0000 2", Cli.Run("pixels", sprite + "#back:1,0,2,1"));
        Assert.Equal(Cli.Run("pixels", sprite + "#back:1,0,2,1"), Cli.Run("pixels", sprite + "#back", "--box", "1,0,2,1"));
    }

    [Fact]
    public void ABlendedColorGetsACharacterTheSpriteDoesNotUse()
    {
        var sprite = WriteText("size 1,1\ncolors:\nA FF0000\nB 0000FF80\nlayer a at 0,0\nA\n\nlayer b at 0,0\nB", ".sprite");
        Assert.EndsWith("\n0 C\ncolors:\nC 7F0080 1", Cli.Run("pixels", sprite));
    }

    [Fact]
    public void LayersAndBoxesCanBeCompared()
    {
        var sprite = WriteText(Text, ".sprite");
        Assert.Equal("{\"different\":0,\"bounds\":null}", Cli.Run("diff", WritePng(1, Blue, Blue), sprite + "#front:1,0,1,2"));
        var output = NewPath();
        Assert.Equal("{\"different\":1,\"bounds\":\"2,1,1,1\"}", Cli.Run("diff", sprite + "#front:1,0,2,2", WritePng(2, Blue, Clear, Blue, Red), "--out", output));
        Assert.Equal([0x0000FF3F, Clear, 0x0000FF3F, 0xFF00FFFF], PixelsOf(output));
    }

    [Fact]
    public void PreviewAndTheCommandsThatTakeAnImageReadALayer()
    {
        var sprite = WriteText(Text, ".sprite");
        Assert.EndsWith("\"area\":\"0,0,5,3\"}", Cli.Run("preview", NewPath(), "--view", $"A={sprite}#back + {sprite}#front:1,0,1,2@4,1"));
        var copy = NewPath(".sprite");
        Cli.Run("sprite", sprite + "#front", copy);
        Cli.Run("layer", copy, sprite + "#back:0,0,2,1", "more", "--at", "1,1");
        Assert.Equal("size 3,2\n\ncolors:\nA 0000FF\nB FF0000\n\nlayer base at 1,0\nA\nA\n\nlayer more at 1,1\nBB\n", File.ReadAllText(copy));
    }

    [Fact]
    public void ALayerSurvivesAResize()
    {
        var (old, sprite) = (WriteText(Text, ".sprite"), WriteText(Text, ".sprite"));
        Assert.Contains("\"before\":\"2,1,3,2\"", Cli.Run("resize", sprite, "--left", "2", "--top", "1"));
        foreach (var layer in new[] { "back", "front" })
            Assert.Equal("{\"different\":0,\"bounds\":null}", Cli.Run("diff", $"{old}#{layer}", $"{sprite}#{layer}:2,1,3,2"));
    }

    [Fact]
    public void AFileNameCanHoldAnything()
    {
        var path = NewPath("#a.sprite#b.sprite");
        File.WriteAllText(path, Text);
        Assert.Contains("RRR", Cli.Run("pixels", path));
        Assert.Contains(".B.", Cli.Run("pixels", path + "#front"));
    }

    [Fact]
    public void BadReferencesAreRefused()
    {
        var (sprite, png) = (WriteText(Text, ".sprite"), WritePng(1, Red));
        Refusal.Contains("there is no layer \"hat\"; the sprite has back, front", "pixels", sprite + "#hat");
        Refusal.Contains("has no layers; only a .sprite does", "pixels", png + "#hat");
        Refusal.Contains("give the box once", "pixels", png + ":0,0,1,1", "--box", "0,0,1,1");
        Refusal.Contains("box 0,0,4,1 is outside the 3x2 image", "diff", png, sprite + "#back:0,0,4,1");
        Refusal.Contains("to compare a part, put its box after the file", "diff", png, sprite);
        Refusal.Contains("is one of the inputs", "diff", png + ":0,0,1,1", png, "--out", png);
    }
}
