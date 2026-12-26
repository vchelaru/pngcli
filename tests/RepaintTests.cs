using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

public class RepaintTests
{
    const uint K = 0x202020FF, R = 0xC04040FF, B = 0x4060C0FF, W = 0xE0E0E0FF, Green = 0x00FF00FF, Clear = 0;

    static uint[] Rows(params string[] rows) => [.. rows.SelectMany(r => r).Select(c => c switch { 'K' => K, 'R' => R, 'B' => B, 'W' => W, 'g' => Green, _ => Clear })];

    // A red hat and a red coat on a head; the second frame is 1 lower with an arm out, and the third has the first one's picture.
    static readonly string[] First = ["..KKKK..", ".KRRRRK.", ".KWWWWK.", ".KWKWWK.", "..KWWK..", ".KRRRRK.", ".KRRRRK.", ".KRRRRK.", "..KKKK..", "........", "........"];
    static readonly string[] Second = ["........", "..KKKK..", ".KRRRRK.", ".KWWWWK.", ".KWKWWK.", "..KWWK..", ".KRRRRKK", ".KRRRRRK", ".KRRRRKK", "..KKKK..", "........"];
    static readonly string[] Coat = ["........", "........", "........", "........", "........", "..gggg..", "..gggg..", "..gggg..", "........", "........", "........"];

    static string Folder(string[]? second = null)
    {
        var folder = Directory.CreateDirectory(NewPath("")).FullName;
        File.Copy(WritePng(24, Rows([.. First.Zip(second ?? Second, First).Select(r => r.First + r.Second + r.Third)])), Path.Combine(folder, "sheet.png"));
        static string Frame(int left) => $$"""{ "textureName": "sheet.png", "leftCoordinate": {{left}}, "rightCoordinate": {{left + 8}}, "bottomCoordinate": 11 }""";
        File.WriteAllText(Path.Combine(folder, "a.achj"), $$"""{ "coordinateType": "Pixel", "animationChains": [{ "name": "Walk", "frames": [{{Frame(0)}}, {{Frame(8)}}, {{Frame(16)}}] }, { "name": "Left", "frames": [{{Frame(0)}}, {{Frame(8)}}, {{Frame(16)}}] }] }""");
        Cli.Run("sprite", Path.Combine(folder, "a.achj#Walk/0"), Path.Combine(folder, "green.sprite"));
        Cli.Run("recolor", Path.Combine(folder, "green.sprite:0,5,8,4"), "--map", "C04040=00FF00");
        return folder;
    }

    static string Repaint(string folder, string frames, params string[] options) => Cli.Run(["repaint", Path.Combine(folder, "new.frames"), Path.Combine(folder, "green.sprite"), Path.Combine(folder, $"a.achj#{frames}"), .. options]);

    static uint[] Layer(string folder, string name)
    {
        var output = NewPath();
        Cli.Run("draw", WriteText(Cli.Run("pixels", Path.Combine(folder, $"new.sprite#{name}"))), output);
        return PixelsOf(output);
    }

    [Fact]
    public void NewColorsGoToTheSamePartInOtherFramesAndNotToTheRestWithThatColor()
    {
        var folder = Folder();
        var printed = Repaint(folder, "Walk").Split('\n');
        Assert.Equal("Walk/0 - 12 pixels recolored, sure", printed[0]);
        Assert.StartsWith("Walk/1 - 13 pixels recolored", printed[1]);
        Assert.Equal("Walk/2 - the same picture as Walk/0", printed[2]);
        Assert.Equal(Rows(Coat), Layer(folder, "Walk/0"));
        // The hat stays, and the arm, which the first frame doesn't have, goes along with the coat.
        Assert.Equal(Rows([.. Second.Select((r, y) => y < 6 ? "........" : r.Replace('K', '.').Replace('R', 'g'))]), Layer(folder, "Walk/1"));
        Assert.Equal("drawing new.sprite#Walk/0 on a.achj\n\nWalk/0 at 0,0\nWalk/2 at 0,0\n\ndrawing new.sprite#Walk/1 on a.achj\n\nWalk/1 at 0,0\n", File.ReadAllText(Path.Combine(folder, "new.frames")));

        // Later frames are added, and what was corrected stays.
        var layers = File.ReadAllText(Path.Combine(folder, "new.sprite"));
        printed = Repaint(folder, "Walk/0", "--mirrored").Split('\n');
        Assert.EndsWith("new.frames, and stays as it is", printed[0]);
        Assert.Equal("Left/0 - the same picture as Walk/0", printed[1]);
        Assert.Equal(layers, File.ReadAllText(Path.Combine(folder, "new.sprite")));
        Assert.EndsWith("Walk/1 at 0,0\n\ndrawing new.sprite#Walk/0 on a.achj\n\nLeft/0 at 0,0\n", File.ReadAllText(Path.Combine(folder, "new.frames")));
        // The file works for drawing.
        var output = NewPath();
        Cli.Run("draw", Path.Combine(folder, "new.frames"), output);
        Assert.Equal("{\"different\":0,\"bounds\":null}", Cli.Run("diff", Path.Combine(folder, "green.sprite"), output + ":16,0,8,11"));
    }

    [Fact]
    public void AMovedFrameIsLinedUpFirst()
    {
        // One long red bar, with only its place to tell the recolored lower half by, 6 lower in the second frame.
        static uint[] Bar(int top, int greenFrom) => [.. Enumerable.Range(0, 30).SelectMany(y => y < top || y >= top + 20 ? [Clear, Clear, Clear] : new[] { K, y >= greenFrom ? Green : R, K })];
        var (first, example, second) = (WritePng(3, Bar(0, 99)), WritePng(3, Bar(0, 10)), WritePng(3, Bar(6, 99)));
        var (frames, output) = (NewPath(".frames"), NewPath());
        Cli.Run("repaint", frames, example, first, second);
        Cli.Run("draw", frames, output, "--cells");
        Assert.Equal(Bar(6, 16), PixelsOf(output).Chunk(3).Where((_, i) => i % 2 == 1).SelectMany(r => r));
    }

    [Fact]
    public void PlacesThatLookLikeNothingInTheFirstFrameAreListed()
    {
        // Red on its own between other things, and a color that the first frame lacks.
        var folder = Folder(["........", "........", "...WBW..", "..WBRBW.", "...WBW..", "........", ".KRRRRK.", ".KRRRRK.", ".KRRRRK.", "..KKKK..", "........"]);
        var printed = Repaint(folder, "Walk").Split('\n');
        Assert.Matches("NOT SURE of [0-9]+: .*(?<![0-9])4,3,1,1", printed[1]);
        Assert.EndsWith("; 4060C0 is not in Walk/0, and stays as it is at 4,2,1,1 3,3,1,1 5,3,1,1 4,4,1,1", printed[1]);
        Assert.StartsWith("To correct a place, fill its box in the frame's layer: pngcli fill ", printed[^1]);
    }

    [Fact]
    public void Refusals()
    {
        var folder = Folder();
        string In(string name) => Path.Combine(folder, name);
        void Refuses(string message, string example, params string[] options)
        {
            Refusal.Contains(message, ["repaint", In("new.frames"), example, In("a.achj#Walk"), .. options]);
            Assert.False(File.Exists(In("new.frames")) || File.Exists(In("new.sprite")));
        }
        Refuses("is 1x1, and the frame it was made from 8x11", WritePng(1, R));
        Refuses("has the same colors as its frame", In("a.achj#Walk/0"));
        Refuses("--on takes the one frame", In("green.sprite"), "--on", In("a.achj#Walk"));
        // Compared with another frame, pixels come and go.
        Refuses("only new colors can be found in other frames", In("green.sprite"), "--on", In("a.achj#Walk/1"));
        File.WriteAllText(In("new.sprite"), "mine");
        Refusal.Contains("already exists", "repaint", In("new.frames"), In("green.sprite"), In("a.achj#Walk"));
        Assert.Equal("mine", File.ReadAllText(In("new.sprite")));
    }
}
