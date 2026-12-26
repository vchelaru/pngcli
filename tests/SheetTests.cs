using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

public class SheetTests
{
    const uint Red = 0xFF0000FF, Blue = 0x0000FFFF, Glass = 0x0000FF80, Clear = 0;

    /// <summary>An empty folder with a red 2x1 sprite and a blue 1x1 PNG in it.</summary>
    static string Folder()
    {
        var folder = Directory.CreateDirectory(NewPath("")).FullName;
        Directory.CreateDirectory(Path.Combine(folder, "my art"));
        File.WriteAllText(Path.Combine(folder, "red.sprite"), "size 2,1\ncolors:\nR FF0000\nlayer a at 0,0\nRR");
        File.Copy(WritePng(1, Blue), Path.Combine(folder, "my art", "blue at 9.png"));
        return folder;
    }

    static string WriteSheet(string text)
    {
        var path = Path.Combine(Folder(), "all.sheet");
        File.WriteAllText(path, text);
        return path;
    }

    static uint[] Draw(string sheet)
    {
        var output = NewPath();
        Cli.Run("draw", sheet, output);
        return PixelsOf(output);
    }

    static string Cut(string png, string boxes, out string sheet)
    {
        sheet = Path.Combine(Directory.CreateDirectory(NewPath("")).FullName, "all.sheet");
        return Cli.Run("cut", png, WriteText(boxes), sheet);
    }

    [Fact]
    public void EachSpriteGoesToItsPlaceAndCanBeUsedAgain() => Assert.Equal(
        [Red, Red, Blue, Clear, Red, Red], Draw(WriteSheet("size 3,2\r\n\r\nred.sprite at 0,0\r\nmy art/blue at 9.png at 2,0\r\nred.sprite at 1,1\r\n")));

    [Fact]
    public void MovingASpriteIsOneLine() =>
        Assert.Equal([Clear, Red, Red, Blue, Clear, Clear], Draw(WriteSheet("size 3,2\n\nred.sprite at 1,0\nmy art/blue at 9.png at 0,1\n")));

    [Fact]
    public void OtherCommandsReadASheet() => Assert.Contains("0,0,3,1\nx 012\n0 AA.\n", Cli.Run("pixels", WriteSheet("size 3,1\nred.sprite at 0,0")));

    [Theory]
    [InlineData("size 3,2\nred.sprite at 0,0\nred.sprite at 1,0", "line 3: red.sprite would take up 1,0,2,1, which overlaps red.sprite at 0,0,2,1, on line 2")]
    [InlineData("size 3,2\nred.sprite at 2,0", "line 2: red.sprite would take up 2,0,2,1, outside the 3x2 sheet")]
    [InlineData("size 3,2\nred.sprite at 0,-1", "line 2: red.sprite would take up 0,-1,2,1, outside")]
    [InlineData("size 3,2\nred.sprite at 2147483647,0", "outside the 3x2 sheet")]
    [InlineData("size 3,2\nred.sprite 0,0", "line 2: expected \"<file> at x,y\"")]
    [InlineData("size 3,2\nred.sprite at 0", "line 2: expected \"<file> at x,y\"")]
    [InlineData("size 3,2\nred at 0,0", "line 2: expected a .sprite or .png file: red")]
    [InlineData("size 3,2\n\nno.sprite at 0,0", "line 3: file not found: ")]
    [InlineData("red.sprite at 0,0", "line 1: a sheet starts with its size")]
    [InlineData("", "is empty; a sheet starts with its size")]
    public void ABadSheetIsRefusedAndNothingIsWritten(string text, string message)
    {
        var output = NewPath();
        Refusal.Contains(message, "draw", WriteSheet(text), output);
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void CuttingAndDrawingKeepsEveryPixel()
    {
        uint[] pixels = [Red, Glass, Clear, Red, Glass, Clear, Clear, Blue, Red, Clear, Blue, Red];
        // The two halves of the top row are the same picture, so they are one file.
        Assert.Equal("{\"placed\":3,\"sprites\":2,\"pngs\":0,\"outsidePixels\":0,\"outsideBounds\":null,\"hiddenColorPixels\":0}",
            Cut(WritePng(6, pixels), "bar/left one 0,0,3,1\n\nBar\\Left one 3,0,3,1\nrest 0,1,6,1\n", out var sheet));
        Assert.Equal("size 6,2\n\nbar/left one.sprite at 0,0\nbar/left one.sprite at 3,0\nrest.sprite at 0,1\n", File.ReadAllText(sheet));
        Assert.Equal(pixels, Draw(sheet));
    }

    [Fact]
    public void WhatIsInNoBoxIsReported()
    {
        Assert.Contains("\"outsidePixels\":2,\"outsideBounds\":\"1,0,2,2\"", Cut(WritePng(3, Red, Red, Clear, Clear, Clear, Glass), "a 0,0,1,2", out var sheet));
        Assert.Equal([Red, Clear, Clear, Clear, Clear, Clear], Draw(sheet));
    }

    [Fact]
    public void ArtWithTooManyColorsStaysAPng()
    {
        uint[] pixels = [Red, .. Enumerable.Range(0, 94).Select(i => (uint)i << 8 | 0xFF)];
        Assert.Contains("\"sprites\":1,\"pngs\":1,", Cut(WritePng(95, pixels), "a 0,0,1,1\nmany 1,0,94,1", out var sheet));
        Assert.EndsWith("\nmany.png at 1,0\n", File.ReadAllText(sheet));
        Assert.Equal(pixels, Draw(sheet));
    }

    [Theory]
    [InlineData("a 0,0,2,1\nb 1,0,1,1", "line 2: b at 1,0,1,1 overlaps a at 0,0,2,1, on line 1")]
    [InlineData("a 0,0,1,1\nA 1,0,1,1", "line 2: A already is another picture, on line 1")]
    [InlineData("a 0,0,4,1", "line 1: box 0,0,4,1 is outside the 3x1 image")]
    [InlineData("a 0,0,1", "line 1: expected x,y,w,h")]
    [InlineData("0,0,1,1", "line 1: expected \"<name> x,y,w,h\"")]
    [InlineData("../a 0,0,1,1", "\"../a\" can't be a file name")]
    [InlineData("/a 0,0,1,1", "\"/a\" can't be a file name")]
    [InlineData("C:/a 0,0,1,1", "\"C:/a\" can't be a file name")]
    [InlineData("", "no boxes")]
    public void ABadBoxListIsRefusedAndNothingIsWritten(string boxes, string message)
    {
        var folder = Directory.CreateDirectory(NewPath("")).FullName;
        Refusal.Contains(message, "cut", WritePng(3, Red, Blue, Clear), WriteText(boxes), Path.Combine(folder, "all.sheet"));
        Assert.Empty(Directory.EnumerateFileSystemEntries(folder));
    }

    [Fact]
    public void NoFileIsReplaced()
    {
        var folder = Folder();
        Refusal.Contains("red.sprite already exists", "cut", WritePng(2, Red, Red), WriteText("new 0,0,1,1\nred 1,0,1,1"), Path.Combine(folder, "all.sheet"));
        Assert.False(File.Exists(Path.Combine(folder, "new.sprite")));
        File.WriteAllText(Path.Combine(folder, "all.sheet"), "");
        Refusal.Contains("all.sheet already exists", "cut", WritePng(1, Red), WriteText("a 0,0,1,1"), Path.Combine(folder, "all.sheet"));
    }
}
