using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

static class Refusal
{
    public static void Contains(string message, params string[] args) => Assert.Contains(message, Assert.Throws<CliError>(() => Cli.Run(args)).Message);
}

public class CliTests
{
    [Fact]
    public void TheOverviewListsEveryCommandAndEachHasHelp()
    {
        foreach (var command in new[] { "pixels", "draw", "sprite", "layer", "shape", "band", "fill", "recolor", "flip", "mirror", "move", "grow", "resize", "boxes", "cut", "palette", "measure", "recolors", "follow", "repaint", "place", "diff", "tiles", "preview", "lineup", "animate" })
        {
            Assert.Contains($"\n  {command} ", Cli.Run());
            Assert.Contains($"Usage: pngcli {command} ", Cli.Run(command, "--help"));
        }
    }

    [Fact]
    public void TheGridInDrawsHelpWorks()
    {
        var lines = Cli.Run("draw", "--help").Split('\n').SkipWhile(l => l != "  .AA.").TakeWhile(l => l != "");
        Assert.Equal("{\"width\":4,\"height\":3}", Cli.Run("draw", WriteText(string.Join("\n", lines)), NewPath()));
    }

    [Fact]
    public void AnUnknownCommand() => Refusal.Contains("unknown command: paint", "paint");

    [Theory]
    [InlineData("sheet")]
    [InlineData("frames")]
    public void AFileTypeIsNoCommand(string name) => Refusal.Contains($"{name} is a file type and not a command", name, "--help");

    [Fact]
    public void AnUnknownOption() => Refusal.Contains("unknown option --bx", "pixels", "a.png", "--bx", "0,0,1,1");

    [Fact]
    public void AnOptionWithoutItsValue() => Refusal.Contains("--box needs a value", "pixels", "a.png", "--box");

    [Fact]
    public void ARepeatedOption() => Refusal.Contains("--at was given more than once", "layer", "a", "b", "c", "--at", "0,0", "--at", "1,1");

    [Fact]
    public void AMissingArgument() => Refusal.Contains("expected 2 argument(s), got 1", "diff", "a.png");

    [Theory]
    [InlineData("pixels", "no.png"), InlineData("draw", "no.txt", "out.png")]
    public void AMissingFile(params string[] args) => Refusal.Contains($"file not found: {args[1]}", args);

    [Fact]
    public void AFileThatIsNotAPng() => Refusal.Contains("not a PNG", "pixels", WriteText("GIF89a"));

    [Fact]
    public void ADamagedPng()
    {
        var path = WritePng(1, 0xFF0000FF);
        File.WriteAllBytes(path, File.ReadAllBytes(path)[..40]);
        Refusal.Contains("the PNG is damaged", "pixels", path);
    }

    [Fact]
    public void A16BitPng() => Refusal.Contains("16 bits per channel", "pixels", WritePng(1, 1, 16, 6, new byte[8]));
}
