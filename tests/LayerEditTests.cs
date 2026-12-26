using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

/// <summary>A sprite with one layer "part", changed by a command and read back.</summary>
static class Edited
{
    public const string Colors = "colors:\nK 000000 line\nS 5B6C8C\nT 43506E\nQ 5B6C8C the same color\n\n";

    public static string Sprite(string rows, string size = "12,12", string at = "2,2") => WriteText($"size {size}\n{Colors}layer part at {at}\n{rows}\n", ".sprite");

    /// <summary>What the file has from the layer's line on.</summary>
    public static string Layer(string path) => File.ReadAllText(path) is var text ? text[text.IndexOf("layer part", StringComparison.Ordinal)..].TrimEnd('\n') : "";

    /// <param name="target">What follows the file: the layer, and the box if any.</param>
    public static string Run(string command, string path, string target, params string[] options)
    {
        Cli.Run([command, path + target, .. options]);
        return Layer(path);
    }

    public static void Refuses(string message, string command, string path, string target, params string[] options)
    {
        var before = File.ReadAllText(path);
        Refusal.Contains(message, [command, path + target, .. options]);
        Assert.Equal(before, File.ReadAllText(path));
    }
}

public class LayerEditTests
{
    // Spaces, row numbers and Windows line ends that the tool would not write itself, and a color list between the layers.
    const string Odd = "size 6,4\r\nlayer  a at 1,1  hidden\r\n 1 KK.\r\n 2 K.K \r\n\r\ncolors:\r\nK 000000   line\r\n\r\nlayer b at 0,0\r\nK";

    [Fact]
    public void OnlyTheRowsThatDifferChange()
    {
        var path = WriteText(Odd, ".sprite");
        Assert.Equal("{\"layer\":\"1,1,3,2\",\"line\":2,\"changed\":1,\"bounds\":\"2,2,1,1\"}", Cli.Run("fill", path + "#a:2,2,1,1", "--color", "K"));
        Assert.Equal(Odd.Replace("2 K.K ", "2 KKK "), File.ReadAllText(path));
    }

    [Fact]
    public void RowsAndAColorAreAddedWhereTheyBelong()
    {
        var path = WriteText(Odd, ".sprite");
        Cli.Run("fill", path + "#a:0,3,1,1", "--color", "FF0000");
        Assert.Equal(Odd.Replace("a at 1,1", "a at 0,1").Replace("KK.", ".KK.").Replace("K.K \r\n", ".K.K \r\nA...\r\n").Replace("line\r\n", "line\r\nA FF0000\r\n"), File.ReadAllText(path));
    }

    [Fact]
    public void ALastLineWithoutALineEndCanGetRowsBelowIt()
    {
        var path = WriteText(Odd, ".sprite");
        Cli.Run("fill", path + "#b:0,1,1,1", "--color", "K");
        Assert.Equal(Odd + "\r\nK", File.ReadAllText(path));
    }

    [Fact]
    public void RowsAreNeverTakenAway() => Assert.Equal("layer part at 2,2\n..\nK.", Edited.Run("fill", Edited.Sprite("KK\nK."), "#part:0,0,12,3", "--color", "."));

    [Fact]
    public void AnEditThatChangesNothingLeavesTheFileAlone()
    {
        var path = WriteText(Odd, ".sprite");
        Assert.Contains("\"changed\":0,\"bounds\":null", Cli.Run("fill", path + "#a:1,1,1,1", "--color", "K"));
        Assert.Equal(Odd, File.ReadAllText(path));
    }

    [Fact]
    public void BadTargetsAreRefused()
    {
        var path = Edited.Sprite("K");
        Edited.Refuses("say which layer to change", "flip", path, "", "left-right");
        Edited.Refuses("there is no layer \"hat\"; the sprite has part", "flip", path, "#hat", "left-right");
        Edited.Refuses("box 0,0,13,1 is outside the 12x12 sprite", "flip", path, "#part:0,0,13,1", "left-right");
        Edited.Refuses("nothing is visible in layer \"part\"", "flip", Edited.Sprite("."), "#part", "left-right");
    }
}

public class FlipTests
{
    [Fact]
    public void FlipsInPlace()
    {
        Assert.Equal("layer part at 2,2\n.STK\n...K", Edited.Run("flip", Edited.Sprite(".KTS\n.K.."), "#part", "left-right"));
        Assert.Equal("layer part at 2,2\nK..\nKTS", Edited.Run("flip", Edited.Sprite("KTS\nK.."), "#part", "top-bottom"));
    }

    [Fact]
    public void OnlyTheBoxIsFlippedAndCharactersStay() => Assert.Equal("layer part at 2,2\nKQSS", Edited.Run("flip", Edited.Sprite("KSQS"), "#part:3,2,2,1", "left-right"));

    [Fact]
    public void AnotherDirectionIsRefused() => Edited.Refuses("expected left-right or top-bottom", "flip", Edited.Sprite("K"), "#part", "left");
}

public class MoveTests
{
    [Fact]
    public void MovesABoxOverWhatIsThereAndLeavesAGap() =>
        // The box is SQ above an empty pixel, which erases nothing below it, and characters stay.
        Assert.Equal("layer part at 2,2\nK.TT\nKSTT\nKQTT\nKSTT", Edited.Run("move", Edited.Sprite("KSTT\nKQTT\nK.TT\nKSTT"), "#part:3,2,1,3", "--by", "0,1"));

    [Theory]
    [InlineData("3-4", "1,0", "layer part at 2,2\nKSK.\n.KTK\n.KQK\nKKK.")]
    [InlineData("3", "-1,0", "layer part at 1,2\n.KSK\nKTK.\n.KQK\n.KKK")]
    [InlineData("2", "0,-1", "layer part at 2,1\nKSK\n...\nKTK\nKQK\nKKK")]
    public void MovesRows(string rows, string by, string expected) => Assert.Equal(expected, Edited.Run("move", Edited.Sprite("KSK\nKTK\nKQK\nKKK"), "#part", "--rows", rows, "--by", by));

    [Fact]
    public void Refusals()
    {
        var path = Edited.Sprite("KST");
        Edited.Refuses("to move the whole layer, change line 8 of the file to \"layer part at 3,1\"", "move", path, "#part", "--by", "1,-1");
        Edited.Refuses("--by is needed", "move", path, "#part:2,2,1,1");
        Edited.Refuses("--by 0,0 moves nothing", "move", path, "#part:2,2,1,1", "--by", "0,0");
        Edited.Refuses("is further than the 12x12 sprite is big", "move", path, "#part:2,2,1,1", "--by", "13,0");
        Edited.Refuses("give a box or --rows, not both", "move", path, "#part:2,2,1,1", "--rows", "2", "--by", "1,0");
        Edited.Refuses("--rows must be the first and last row", "move", path, "#part", "--rows", "4-2", "--by", "1,0");
        Edited.Refuses("--rows must be the first and last row", "move", path, "#part", "--rows", "2-12", "--by", "1,0");
        Edited.Refuses("nothing is visible in 0,3,12,1", "move", path, "#part", "--rows", "3", "--by", "1,0");
        Edited.Refuses("sticks out of the 12x12 sprite; first make room with \"pngcli resize <file> --left 1\"", "move", path, "#part", "--rows", "2", "--by", "-3,0");
    }
}

public class MirrorTests
{
    [Theory]
    [InlineData("right", "layer part at 2,2\nKSTTSK\nK....K")]
    [InlineData("left", "layer part at 0,2\nTSKKST\n..KK..", "3,2")]
    [InlineData("bottom", "layer part at 2,2\nKST\nK..\nK..\nKST")]
    [InlineData("top", "layer part at 2,0\nK..\nKST\nKST\nK..")]
    public void MakesTheOtherHalf(string side, string expected, string at = "2,2")
    {
        Assert.Equal(expected, Edited.Run("mirror", Edited.Sprite("KST\nK..", at: at), "#part", side));
    }

    [Theory]
    [InlineData("right", "KSTSK")]
    [InlineData("left", "TSKST")]
    public void TheMiddleIsNotRepeated(string side, string row) => Assert.EndsWith("\n" + row, Edited.Run("mirror", Edited.Sprite("KST"), "#part", side, "--middle", "1"));

    [Fact]
    public void ReplacesWhatIsThereAndUsesTheBox() =>
        // The box is an ear and the way to the middle of the head.
        Assert.Equal("layer part at 2,2\nKS....SK", Edited.Run("mirror", Edited.Sprite("KS..TTTT"), "#part:2,2,4,1", "right"));

    [Fact]
    public void Refusals()
    {
        var path = Edited.Sprite("KST");
        Edited.Refuses("sticks out of the 12x12 sprite; first make room with \"pngcli resize <file> --left 1\"", "mirror", path, "#part", "left");
        Edited.Refuses("is all of 2,2,3,1", "mirror", path, "#part", "right", "--middle", "3");
        Edited.Refuses("--middle must be a whole number from 0 to 3", "mirror", path, "#part", "right", "--middle", "4");
        Edited.Refuses("expected left, right, top or bottom", "mirror", path, "#part", "up");
    }
}

public class FillTests
{
    const string Ring = ".KKK.\nK...K\nK.K.K\n.KKK.";

    [Fact]
    public void FillsTheConnectedAreaButNotAcrossCorners() =>
        Assert.Equal("layer part at 2,2\n.KKK.\nKSSSK\nKSKSK\n.KKK.", Edited.Run("fill", Edited.Sprite(Ring), "#part", "--at", "3,3", "--color", "S"));

    [Fact]
    public void ACharacterWithTheSameColorIsAnotherArea() => Assert.EndsWith("\nTTQS", Edited.Run("fill", Edited.Sprite("SSQS"), "#part", "--at", "2,2", "--color", "T"));

    [Fact]
    public void ABoxIsFilledWhole() => Assert.Equal("layer part at 2,2\n.TTT.\nKTTTK\nK.K.K\n.KKK.", Edited.Run("fill", Edited.Sprite(Ring), "#part:3,2,3,2", "--color", "T"));

    [Fact]
    public void ABoxLimitsTheConnectedArea() => Assert.EndsWith("\nSTTS", Edited.Run("fill", Edited.Sprite("SSSS"), "#part:3,2,2,1", "--at", "3,2", "--color", "T"));

    [Fact]
    public void Refusals()
    {
        var path = Edited.Sprite(".KKK.\nK...K\n.KK.K");
        Edited.Refuses("the transparent area at 3,3 is open to the edge of the sprite; close the gap", "fill", path, "#part", "--at", "3,3", "--color", "S");
        Edited.Refuses("say what to fill: --at x,y", "fill", path, "#part", "--color", "S");
        Edited.Refuses("--color is needed", "fill", path, "#part", "--at", "3,3");
        Edited.Refuses("--at 12,0 is outside the 12x12 sprite", "fill", path, "#part", "--at", "12,0", "--color", "S");
        Edited.Refuses("--at 0,0 is outside box 1,1,2,2", "fill", path, "#part:1,1,2,2", "--at", "0,0", "--color", "S");
    }
}

public class RecolorTests
{
    // The same colors with other characters, and one that only the first has.
    static (string First, string Second) TwoFiles() => (
        WriteText("size 2,1\r\ncolors:\r\nB B82800 was B82800\r\nC F88800\r\nD 101010\r\n\r\nlayer a at 0,0\r\nBC\r\n\r\nlayer b at 0,0 hidden\r\nD.\r\n", ".sprite"),
        WriteText("size 1,1\ncolors:\nC B82800 note\n\nlayer a at 0,0\nC", ".sprite"));

    [Fact]
    public void AMapChangesTheColorsOfSeveralFilesByColor()
    {
        var (first, second) = TwoFiles();
        var (one, two) = (File.ReadAllText(first), File.ReadAllText(second));
        // Swapping two colors is no problem.
        var printed = Cli.Run("recolor", first, second, "--map", "B82800=F88800,F88800=B82800");
        Assert.StartsWith($"{first}: 2 color(s) changed\n{second}: 1 color(s) changed, without F88800\nLIGHT TO DARK ORDER CHANGED in {first}#a: with their brightness, F88800 (60) became B82800 (31), B82800 (31) became F88800 (60)", printed);
        Assert.Equal(one.Replace("B B82800 was", "B F88800 was").Replace("C F88800", "C B82800"), File.ReadAllText(first));
        Assert.Equal(two.Replace("B82800", "F88800"), File.ReadAllText(second));
        // As "recolors" prints it.
        Assert.EndsWith("\nlight to dark order kept", Cli.Run("recolor", first, second, "--map", "B82800>202020 F88800>D0D0D0"));
    }

    [Theory]
    [InlineData("B82800=0000FF,ABCDEF=000000", "ABCDEF is in none of the files, so nothing was changed")]
    [InlineData("B82800:0000FF", "expected --map \"old=new,old=new\"")]
    [InlineData("B82800=00000000", "expected --map")]
    [InlineData("B82800=0000FF,B82800=000000", "--map has B82800 twice")]
    public void AMapThatIsWrongChangesNothing(string map, string message)
    {
        var (first, second) = TwoFiles();
        var before = File.ReadAllText(first);
        Refusal.Contains(message, "recolor", first, second, "--map", map);
        Assert.Equal(before, File.ReadAllText(first));
    }

    [Fact]
    public void AMapChangesOnlyABoxOrALayer()
    {
        const string text = "size 4,2\ncolors:\nR FF0000 skin\nG 00FF00\nB 0000FF\n\nlayer a at 0,0\nRRGB\n.RGG\n\nlayer b at 1,1\n1 RR\n";
        var (first, second) = (WriteText(text, ".sprite"), WriteText(text, ".sprite"));
        // R is used outside too and needs another character. Only this part has B, so its color changes, also as the new one of R.
        Assert.Equal($"{first}: 2 color(s) changed\n{second}:0,0,1,1: 1 color(s) changed, without 0000FF\nlight to dark order kept".Replace($"{first}:", $"{first}:1,0,3,1:"),
            Cli.Run("recolor", first + ":1,0,3,1", second + ":0,0,1,1", "--map", "FF0000=00FF00,0000FF=000080"));
        Assert.Equal(text.Replace("0000FF", "000080").Replace("RRGB", "RGGB"), File.ReadAllText(first));
        Assert.Equal(text.Replace("RRGB", "GRGB"), File.ReadAllText(second));

        // One box for every file, a color that no character has, and a swap.
        File.WriteAllText(first, text);
        Cli.Run("recolor", first, "--box", "2,0,2,2", "--map", "00FF00=FF0000,FF0000=ABCDEF");
        Assert.Equal(text.Replace("G 00FF00", "G FF0000").Replace("B 0000FF", "B 0000FF\nA ABCDEF").Replace("1 RR", "1 RA"), File.ReadAllText(first));

        // Two parts of one file.
        File.WriteAllText(first, text);
        Cli.Run("recolor", first + "#b:1,1,1,1", first + "#a:0,0,1,1", "--map", "FF0000=0000FF");
        Assert.Equal(text.Replace("1 RR", "1 BR").Replace("RRGB", "BRGB"), File.ReadAllText(first));
    }

    [Fact]
    public void AColorThatOnlyThePartUsesChangesInTheList()
    {
        const string text = "size 3,1\ncolors:\nR FF0000 note\nG 00FF00\n\nlayer a at 0,0\nGRR\n";
        var path = WriteText(text, ".sprite");
        Assert.Equal("{\"layer\":\"0,0,3,1\",\"line\":6,\"changed\":2,\"bounds\":\"1,0,2,1\",\"character\":\"R\"}", Cli.Run("recolor", path + "#a:1,0,2,1", "--from", "FF0000", "--to", "0000FF"));
        Assert.Equal(text.Replace("FF0000", "0000FF"), File.ReadAllText(path));
        Assert.Contains("\"changed\":0,\"bounds\":null", Cli.Run("recolor", path + "#a", "--from", "R", "--to", "0000FF"));
    }

    [Fact]
    public void AllFilesOrNone()
    {
        var (first, second) = TwoFiles();
        var before = File.ReadAllText(first);
        File.SetAttributes(second, FileAttributes.ReadOnly);
        Assert.Throws<UnauthorizedAccessException>(() => Cli.Run("recolor", first, second, "--map", "B82800=0000FF"));
        File.SetAttributes(second, FileAttributes.Normal);
        Assert.Equal(before, File.ReadAllText(first));
        Refusal.Contains("is outside the 1x1 sprite", "recolor", first, second + ":1,0,1,1", "--map", "B82800=0000FF");
        Refusal.Contains("there is no layer \"x\"", "recolor", first, second + "#x", "--map", "B82800=0000FF");
        Refusal.Contains("F88800 is in none of the parts", "recolor", first + ":0,0,1,1", second, "--map", "B82800=0000FF,F88800=000000");
        Refusal.Contains("give the box once", "recolor", first + ":0,0,1,1", "--box", "0,0,1,1", "--map", "B82800=0000FF");
        Refusal.Contains("not both", "recolor", first, "--map", "B82800=0000FF", "--from", "B");
        Assert.Equal(before, File.ReadAllText(first));
    }

    static string TwoLayers() => WriteText($"size 4,2\n{Edited.Colors}layer part at 0,0\nKSSQ\n\nlayer other at 0,1\nS\n", ".sprite");

    [Fact]
    public void ThePartGetsItsOwnCharacterEvenForAColorTheSpriteHas()
    {
        var path = TwoLayers();
        var before = File.ReadAllText(path);
        Assert.Equal("{\"layer\":\"0,0,4,1\",\"line\":9,\"changed\":2,\"bounds\":\"1,0,2,1\",\"character\":\"A\"}", Cli.Run("recolor", path + "#part", "--from", "S", "--to", "43506E"));
        Assert.Equal(before.Replace("the same color\n", "the same color\nA 43506E part\n").Replace("KSSQ", "KAAQ"), File.ReadAllText(path));
    }

    [Fact]
    public void ABoxAndAnExistingCharacter()
    {
        var path = TwoLayers();
        Cli.Run("recolor", path + "#part:0,0,2,1", "--from", "S", "--to", "T");
        Assert.Equal(TwoLayersText("KTSQ"), File.ReadAllText(path));
        // Part of a layer counts as a part too.
        Cli.Run("recolor", path + "#part:2,0,1,1", "--from", "S", "--to", "FF0000");
        Assert.Contains("\nA FF0000 part\n", File.ReadAllText(path));
        static string TwoLayersText(string row) => File.ReadAllText(TwoLayers()).Replace("KSSQ", row);
    }

    [Fact]
    public void AColorMeansEveryCharacterThatHasIt()
    {
        var path = TwoLayers();
        Cli.Run("recolor", path + "#part", "--from", "5B6C8C", "--to", "FF0000");
        Assert.Contains("\nKAAA\n", File.ReadAllText(path));
    }

    [Fact]
    public void Refusals()
    {
        var path = TwoLayers();
        Edited.Refuses("T is not used in", "recolor", path, "#part", "--from", "T", "--to", "FF0000");
        Edited.Refuses("it has K Q S", "recolor", path, "#part", "--from", "T", "--to", "FF0000");
        Edited.Refuses("--from can't be transparent", "recolor", path, "#part", "--from", ".", "--to", "FF0000");
        Edited.Refuses("--to is needed", "recolor", path, "#part", "--from", "S");
        Edited.Refuses("expected a character of the sprite, or a color", "recolor", path, "#part", "--from", "S", "--to", "red");
    }
}

public class BandTests
{
    static string Band(string through, params string[] options)
    {
        var path = Edited.Sprite("K", at: "0,11");
        Cli.Run(["band", path + "#band", "--through", through, .. options]);
        var text = File.ReadAllText(path);
        return text[text.IndexOf("layer band", StringComparison.Ordinal)..].TrimEnd('\n');
    }

    [Fact]
    public void ANewLayerWithAnOutlineAndFill() =>
        Assert.Equal("layer band at 1,3\nKKKK\nKSSK\nKKKK", Band("1,4 4,4", "--thickness", "3", "--outline", "K", "--fill", "S"));

    [Fact]
    public void ASlopeIsEquallyThickInEveryColumn() =>
        Assert.Equal("layer band at 0,2\nSS.......\nSSSSSS...\n..SSSSSSS\n......SSS", Band("0,2 8,4", "--thickness", "2", "--fill", "S"));

    [Fact]
    public void ACurveGoesThroughItsPointsAndIsSymmetrical() =>
        Assert.Equal("layer band at 0,2\n....KKK....\n..KKSSSKK..\nKKSSSSSSSKK\nKSSSKKKSSSK\nKSKK...KKSK\nKK.......KK", Band("0,5 5,3 10,5", "--thickness", "4", "--outline", "K", "--fill", "S"));

    [Fact]
    public void AnUprightOneCountsSideways() => Assert.Equal("layer band at 2,1\nSS\nSS\nSS", Band("2,1 2,3", "--thickness", "2", "--fill", "S"));

    [Fact]
    public void AThinOneThatTurnsHasNoCorners()
    {
        // A hook: every pixel touches the next by a side or a corner, and no three make an L.
        var rows = Band("1,1 6,3 2,8", "--fill", "K").Split('\n')[1..];
        for (var y = 0; y < rows.Length - 1; y++)
            for (var x = 0; x < rows[0].Length - 1; x++)
                Assert.True(new[] { rows[y][x], rows[y][x + 1], rows[y + 1][x], rows[y + 1][x + 1] }.Count(c => c == 'K') <= 2);
    }

    [Fact]
    public void AThickOneThatTurnsIsAsThickAcross() => Assert.Equal(
        "layer band at 1,1\n.KK......\n.KKKKK...\nKKKKKKKK.\n..KKKKKKK\n.....KKKK\n....KKKKK\n..KKKKKK.\nKKKKKK...\n.KKKK....\n..K......",
        Band("2,2 8,5 2,9", "--thickness", "3", "--fill", "K"));

    [Fact]
    public void StaysInsideALayerAndClosesTheOutlineThere()
    {
        var path = Edited.Sprite(".QQQ.\nQQQQQ\nQQQQQ\n.QQQ.");
        Cli.Run("band", path + "#strap", "--through", "-3,3 20,3", "--thickness", "3", "--outline", "K", "--fill", "S", "--inside", "part");
        Assert.EndsWith("\nlayer strap at 2,2\n.KKK.\nKSSSK\nKKKKK\n", File.ReadAllText(path));
    }

    [Fact]
    public void DrawsOverALayerThatIsThereAndStaysInTheBox()
    {
        var path = Edited.Sprite("KKKKK\nKSSSK\nKKKKK");
        Assert.Equal("layer part at 2,2\nKKKKK\nKTTTK\nKKKKK", Edited.Run("band", path, "#part:3,2,3,3", "--through", "0,3 11,3", "--fill", "T"));
    }

    [Fact]
    public void AnOutlineAloneLeavesTheInsideAsItIs() =>
        Assert.Equal("layer part at 2,2\nKKKKK\nKTTTK\nKKKKK", Edited.Run("band", Edited.Sprite("TTTTT\nTTTTT\nTTTTT"), "#part", "--through", "2,3 6,3", "--thickness", "3", "--outline", "K", "--fill", "."));

    [Theory]
    [InlineData("the band sticks out of the 12x12 sprite; first make room with \"pngcli resize <file> --left 1 --top 1\"", "-1,0 3,0", "--thickness", "3", "--fill", "S")]
    [InlineData("--through needs at least 2 points", "1,1", "--fill", "S")]
    [InlineData("point 1,1 is in --through twice in a row", "1,1 1,1", "--fill", "S")]
    [InlineData("is too far away", "1,1 99999,1", "--fill", "S")]
    [InlineData("expected x,y in whole pixels: 1", "1 2", "--fill", "S")]
    [InlineData("--outline, --fill or both are needed", "1,1 2,1")]
    [InlineData("--thickness 2 has no room for a fill", "1,1 2,1", "--thickness", "2", "--outline", "K", "--fill", "S")]
    [InlineData("no part of the band is in the box or layer", "1,1 2,1", "--fill", "S", "--inside", "part")]
    [InlineData("there is no layer \"hat\"", "1,1 2,1", "--fill", "S", "--inside", "hat")]
    public void Refusals(string message, string through, params string[] options) =>
        Edited.Refuses(message, "band", Edited.Sprite("K"), "#band", ["--through", through, .. options]);
}

public class GrowTests
{
    const string Strap = "..KKKKK..\nKKSSSSSKK\nKSSSSSSSK\nKSTTTTTSK\nKKKKKKKKK";

    static string Grow(string rows, params string[] options) => Edited.Run("grow", Edited.Sprite(rows), "#part", options);

    [Fact]
    public void ThickerKeepsTheOutlineAndShading()
    {
        var path = Edited.Sprite(Strap);
        Assert.EndsWith(",\"unsure\":[]}", Cli.Run("grow", path + "#part", "--bottom", "1"));
        Assert.Equal("layer part at 2,2\n..KKKKK..\nKKSSSSSKK\nKSSSSSSSK\nKSSSSSSSK\nKSTTTTTSK\nKKKKKKKKK", Edited.Layer(path));
        Cli.Run("grow", path + "#part", "--bottom", "-1");
        Assert.Equal("layer part at 2,2\n" + Strap + "\n.........", Edited.Layer(path));
    }

    [Theory]
    [InlineData("--left", "layer part at 1,2\nKKKK.\nKSSTK\nKKKK.")]
    [InlineData("--right", "layer part at 2,2\nKKKK.\nKSSTK\nKKKK.")]
    [InlineData("--top", "layer part at 2,1\nKKK.\nKSTK\nKSTK\nKKK.")]
    public void EachSide(string side, string expected) => Assert.Equal(expected, Grow("KKK.\nKSTK\nKKK.", side, "1"));

    [Fact]
    public void SeveralSidesAtOnce() => Assert.Equal("layer part at 1,1\nKKKKK\nKSSSK\nKSSSK\nKSSSK\nKKKKK", Grow("KKK\nKSK\nKKK", "--left", "1", "--top", "1", "--right", "1", "--bottom", "1"));

    [Fact]
    public void OnlyThePartUpToTheFirstGapMoves() => Assert.Equal("layer part at 2,2\nKK\nK.\nKK\nKK", Grow("KK\nK.\nKK", "--bottom", "1"));

    [Fact]
    public void SaysWhereTheMainColorDidNotDecide()
    {
        // The second column has no main color; the longest other one is stretched.
        var path = Edited.Sprite("KKKKK\nKTSSK\nKTSSK\nKQSSK\nKKKKK");
        Assert.EndsWith(",\"unsure\":[\"3,2,1,6\"]}", Cli.Run("grow", path + "#part", "--bottom", "1"));
        Assert.Equal("layer part at 2,2\nKKKKK\nKTSSK\nKTSSK\nKTSSK\nKQSSK\nKKKKK", Edited.Layer(path));
    }

    [Fact]
    public void AColorThatMostOfAColumnHasIsSureAndTheOthersAreListedApart()
    {
        // The first and last column are nearly all outline. The second and the fifth have no main color, and are not next to each other.
        var path = Edited.Sprite("TKKKKKT\nKTSSTSK\nKTSSTSK\nKQSSQSK\nKKKKKKK");
        Assert.EndsWith(",\"unsure\":[\"3,2,1,6\",\"6,2,1,6\"]}", Cli.Run("grow", path + "#part", "--bottom", "1"));
        Assert.Equal("layer part at 2,2\nTKKKKKT\nKTSSTSK\nKTSSTSK\nKTSSTSK\nKQSSQSK\nKKKKKKK", Edited.Layer(path));
    }

    [Fact]
    public void ABoxStretchesOnlyItsColumns()
    {
        Assert.Equal("layer part at 2,2\nKKKK\nKSSK\nKKSK\n..KK", Edited.Run("grow", Edited.Sprite("KKKK\nKSSK\nKKKK"), "#part:4,2,2,3", "--bottom", "1"));
        Edited.Refuses("would cover the layer's own pixel at 2,4, outside the box", "grow", Edited.Sprite("K\nK\nK"), "#part:2,2,1,2", "--bottom", "1");
    }

    [Theory]
    [InlineData("first make room with \"pngcli resize <file> --left 1 --bottom 3\"", "--left", "3", "--bottom", "12")]
    [InlineData("nothing to change", "--left", "0")]
    [InlineData("nothing would be left; shrink by less", "--left", "-3")]
    [InlineData("--top must be a whole number from -256 to 256: 1.5", "--top", "1.5")]
    public void Refusals(string message, params string[] options) => Edited.Refuses(message, "grow", Edited.Sprite("K"), "#part", options);
}

public class OutTests
{
    [Fact]
    public void EveryOutputPathCanBeGivenAsAnOption()
    {
        var png = WritePng(1, 0xFF0000FF);
        var (sprite, drawn, sheet, placed, preview) = (NewPath(".sprite"), NewPath(), NewPath(".sheet"), NewPath(), NewPath());
        Cli.Run("sprite", png, "--out", sprite);
        Cli.Run("draw", "--out", drawn, sprite);
        Cli.Run("cut", png, WriteText($"cut{Path.GetFileNameWithoutExtension(sheet)} 0,0,1,1"), "--out", sheet);
        Cli.Run("place", png, png, "--out", placed, "--at", "0,0");
        Cli.Run("preview", "--view", $"A={png}", "--out", preview);
        Assert.All([sprite, drawn, sheet, placed, preview], p => Assert.True(File.Exists(p)));
    }

    [Fact]
    public void Refusals()
    {
        Refusal.Contains("the output path was given twice, as b.png and as --out c.png", "draw", "a.sprite", "b.png", "--out", "c.png");
        Refusal.Contains("expected 1 argument(s) next to --out, got 0", "draw", "--out", "c.png");
        Refusal.Contains("unknown option --out", "pixels", "a.png", "--out", "c.png");
    }
}
