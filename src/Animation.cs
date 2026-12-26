using System.Globalization;
using System.IO.Enumeration;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;

namespace PngCli;

/// <param name="Image">The path of the image it is on.</param>
/// <param name="X">The offset of the frame's middle, with y up.</param>
record AnimationFrame(string Chain, int Number, string Image, Box Box, decimal X, decimal Y, bool FlipHorizontal, bool FlipVertical, bool FlipDiagonal)
{
    public string Name => $"{Chain}/{Number}";
}

/// <summary>The frames of an .achj or .achx animation file, which is only ever read. An image of a frame is unflipped, as on its sheet.</summary>
class Animation
{
    static readonly string[] Extensions = [".achj", ".achx"];

    readonly string file;
    readonly List<(string Name, AnimationFrame[] Frames)> chains = [];

    public static bool IsAnimation(string path) => Extensions.Any(e => path.EndsWith(e, StringComparison.OrdinalIgnoreCase));

    /// <summary>Where the file name ends in "hero.achj#WalkDown/0", or -1 when it isn't an animation.</summary>
    public static int FileEnd(string text)
    {
        var chain = text.IndexOf('#');
        var end = chain < 0 ? text.Length : chain;
        // A "#" can also be in a folder's name.
        while (end < text.Length && !IsAnimation(text[..end])) end = text.IndexOf('#', end + 1) is >= 0 and var next ? next : text.Length;
        return IsAnimation(text[..end]) ? end : -1;
    }

    public Animation(string path)
    {
        file = path;
        if (!File.Exists(path)) throw new CliError($"file not found: {path}");
        var folder = Path.GetDirectoryName(path) ?? "";
        string? coordinates;
        IEnumerable<(string Name, IEnumerable<Func<string, string?>> Frames)> source;
        try
        {
            if (path.EndsWith("x", StringComparison.OrdinalIgnoreCase))
            {
                var root = XDocument.Load(path).Root!;
                coordinates = (string?)root.Element("CoordinateType");
                source = root.Elements("AnimationChain").Select(c => ((string?)c.Element("Name") ?? "",
                    c.Elements("Frame").Select(f => (Func<string, string?>)(name => (string?)f.Element(name)))));
            }
            else
            {
                var root = JsonNode.Parse(File.ReadAllText(path), documentOptions: new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip })!.AsObject();
                coordinates = (string?)root["coordinateType"];
                source = (root["animationChains"]?.AsArray() ?? []).Select(c => ((string?)c!["name"] ?? "",
                    (c["frames"]?.AsArray() ?? []).Select(f => (Func<string, string?>)(name => f![JsonNamingPolicy.CamelCase.ConvertName(name)]?.ToString()))));
            }
            foreach (var (name, frames) in source) chains.Add((name, [.. frames.Select((f, i) => ReadFrame(name, i, f))]));
        }
        catch (Exception e) when (e is JsonException or XmlException or InvalidOperationException or NullReferenceException) { throw new CliError($"can't read {path}: {e.Message}"); }
        if (coordinates != "Pixel") throw new CliError($"{path} has its frames in {coordinates ?? "UV"} coordinates, and only Pixel is read; change its coordinate type to Pixel first");

        AnimationFrame ReadFrame(string chain, int number, Func<string, string?> value)
        {
            var (left, top) = (Edge("Left"), Edge("Top"));
            return new(chain, number, Shorten(Path.Combine(folder, value("TextureName") ?? "")), new(left, top, Edge("Right") - left, Edge("Bottom") - top),
                Number("RelativeX"), Number("RelativeY"), Flag("FlipHorizontal"), Flag("FlipVertical"), Flag("FlipDiagonal"));

            int Edge(string side) => (int)Math.Round(Number(side + "Coordinate"));
            decimal Number(string name) => value(name) is not { } text ? 0
                : decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var pixels) && Math.Abs(pixels) < int.MaxValue / 2 ? pixels
                : throw new CliError($"{path}: {name} of frame {chain}/{number} is not a number: {text}");
            bool Flag(string name) => bool.TryParse(value(name), out var isSet) && isSet;
        }
    }

    /// <summary>The path without "..", and relative when the animation's was.</summary>
    static string Shorten(string path) => (Path.IsPathRooted(path) ? Path.GetFullPath(path) : Path.GetRelativePath(".", path)).Replace('\\', '/');

    /// <summary>The other chains with the same boxes in the same order.</summary>
    public IEnumerable<string> Mirrored(string chain) => chains.Find(c => c.Name == chain).Frames is { } frames
        ? chains.Where(c => c.Name != chain && c.Frames.Select(f => (f.Image, f.Box)).SequenceEqual(frames.Select(f => (f.Image, f.Box)))).Select(c => c.Name) : [];

    /// <param name="name">A chain, whose name can have "*" in it, then "/number" for one frame of it. Empty for every frame.</param>
    public AnimationFrame[] Find(string name)
    {
        var frames = chains.Where(c => name == "" || FileSystemName.MatchesSimpleExpression(name, c.Name)).SelectMany(c => c.Frames).ToArray();
        if (frames.Length > 0) return frames;
        if (name.LastIndexOf('/') is >= 0 and var slash && int.TryParse(name.AsSpan(slash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            var named = chains.Where(c => FileSystemName.MatchesSimpleExpression(name.AsSpan(0, slash), c.Name)).ToArray();
            frames = [.. named.SelectMany(c => c.Frames.Where(f => f.Number == number))];
            if (frames.Length > 0) return frames;
            if (named.Length > 0) throw new CliError($"{file}: {named[0].Name} has {named[0].Frames.Length} frame(s), counted from 0, so there is no {name}");
        }
        throw new CliError($"{file} has no frames in \"{name}\"; its chains are {string.Join(", ", chains.Select(c => $"{c.Name} ({c.Frames.Length})"))}");
    }
}
