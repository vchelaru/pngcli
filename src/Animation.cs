using System.Globalization;
using System.IO.Enumeration;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;

namespace PngCli;

/// <param name="Image">The path of the image it is on.</param>
/// <param name="X">The offset of the frame's middle, with y up.</param>
/// <param name="Seconds">How long it is shown, or 0 when the file doesn't say.</param>
record AnimationFrame(string Chain, int Number, string Image, Box Box, decimal X, decimal Y, bool FlipHorizontal, bool FlipVertical, bool FlipDiagonal, decimal Seconds)
{
    public string Name => $"{Chain}/{Number}";
    public Turn Turn => new(FlipHorizontal, FlipVertical, FlipDiagonal);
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
        string? coordinates, unit;
        IEnumerable<(string Name, IEnumerable<Func<string, string?>> Frames)> source;
        try
        {
            if (path.EndsWith("x", StringComparison.OrdinalIgnoreCase))
            {
                var root = XDocument.Load(path).Root!;
                (coordinates, unit) = ((string?)root.Element("CoordinateType"), (string?)root.Element("TimeMeasurementUnit"));
                source = root.Elements("AnimationChain").Select(c => ((string?)c.Element("Name") ?? "",
                    c.Elements("Frame").Select(f => (Func<string, string?>)(name => (string?)f.Element(name)))));
            }
            else
            {
                var root = JsonNode.Parse(File.ReadAllText(path), documentOptions: new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip })!.AsObject();
                (coordinates, unit) = ((string?)root["coordinateType"], (string?)root["timeMeasurementUnit"]);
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
                Number("RelativeX"), Number("RelativeY"), Flag("FlipHorizontal"), Flag("FlipVertical"), Flag("FlipDiagonal"),
                decimal.TryParse(value("FrameLength"), NumberStyles.Float, CultureInfo.InvariantCulture, out var length) ? unit == "Millisecond" ? length / 1000 : length : 0);

            int Edge(string side) => (int)Math.Round(Number(side + "Coordinate"));
            decimal Number(string name) => value(name) is not { } text ? 0
                : decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var pixels) && Math.Abs(pixels) < int.MaxValue / 2 ? pixels
                : throw new CliError($"{path}: {name} of frame {chain}/{number} is not a number: {text}");
            bool Flag(string name) => bool.TryParse(value(name), out var isSet) && isSet;
        }
    }

    /// <summary>The path without "..", and relative when the animation's was.</summary>
    static string Shorten(string path) => (Path.IsPathRooted(path) ? Path.GetFullPath(path) : Path.GetRelativePath(".", path)).Replace('\\', '/');

    /// <summary>The file with another image for some frames and every other character as it was, for writing it somewhere else.</summary>
    /// <param name="newFile">Where it will be. Images are found from its folder, so the paths of the other frames change with that.</param>
    public byte[] WithTexture(string newFile, IEnumerable<AnimationFrame> frames, string image)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(newFile))!;
        var isMoved = folder != Path.GetDirectoryName(Path.GetFullPath(file));
        var changed = frames.ToHashSet();
        var bytes = File.ReadAllBytes(file);
        var result = new List<byte>();
        var end = 0;
        foreach (var (frame, start, length) in chains.SelectMany(c => c.Frames).Zip(Textures(bytes), (f, t) => (f, t.Start, t.Length)))
        {
            if (length == 0 || (!changed.Contains(frame) && !isMoved)) continue;
            var path = Path.GetRelativePath(folder, Path.GetFullPath(changed.Contains(frame) ? image : frame.Image)).Replace('\\', '/');
            result.AddRange(bytes[end..start]);
            result.AddRange(Encoding.UTF8.GetBytes(IsXml ? new XText(path).ToString() : JsonEncodedText.Encode(path, JavaScriptEncoder.UnsafeRelaxedJsonEscaping).ToString()));
            end = start + length;
        }
        return [.. result, .. bytes[end..]];
    }

    bool IsXml => file.EndsWith("x", StringComparison.OrdinalIgnoreCase);

    /// <summary>Where the bytes of each frame's image name are, in the order of the frames, with no length when it has none.</summary>
    List<(int Start, int Length)> Textures(byte[] bytes)
    {
        var found = new List<(int Start, int Length)>();
        if (IsXml)
        {
            var text = Encoding.UTF8.GetString(bytes);
            var lines = new List<int> { 0 };
            for (var i = 0; i < text.Length; i++) if (text[i] == '\n' || (text[i] == '\r' && (i + 1 == text.Length || text[i + 1] != '\n'))) lines.Add(i + 1);
            // The byte order mark is a character here, and not for the reader.
            var mark = text.StartsWith('\uFEFF') ? 1 : 0;
            foreach (var element in XDocument.Parse(text[mark..], LoadOptions.SetLineInfo).Root!.Elements("AnimationChain").Elements("Frame").Select(f => f.Element("TextureName")))
            {
                if (element == null || element.Value == "") { found.Add((0, 0)); continue; }
                var info = (IXmlLineInfo)element;
                var start = text.IndexOf('>', lines[info.LineNumber - 1] + info.LinePosition - 1 + (info.LineNumber == 1 ? mark : 0)) + 1;
                found.Add((Encoding.UTF8.GetByteCount(text.AsSpan(0, start)), Encoding.UTF8.GetByteCount(text.AsSpan(start, text.IndexOf("</", start, StringComparison.Ordinal) - start))));
            }
            return found;
        }

        var skipped = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0;
        var reader = new Utf8JsonReader(bytes.AsSpan(skipped), new JsonReaderOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        // The names of the properties that the reader is in, by depth: animationChains, a chain, frames, a frame.
        var names = new string[64];
        while (reader.Read())
        {
            if (reader.CurrentDepth >= names.Length) continue;
            if (reader.TokenType == JsonTokenType.PropertyName) names[reader.CurrentDepth] = reader.GetString()!;
            if (names[1] != "animationChains" || names[3] != "frames") continue;
            if (reader is { TokenType: JsonTokenType.StartObject, CurrentDepth: 4 }) found.Add((0, 0));
            if (reader is { TokenType: JsonTokenType.String, CurrentDepth: 5 } && names[5] == "textureName" && found.Count > 0) found[^1] = ((int)reader.TokenStartIndex + skipped + 1, (int)(reader.BytesConsumed - reader.TokenStartIndex) - 2);
        }
        return found;
    }

    /// <summary>The other chains with the same boxes in the same order.</summary>
    public IEnumerable<string> Mirrored(string chain) => chains.Find(c => c.Name == chain).Frames is { } frames
        ? chains.Where(c => c.Name != chain && c.Frames.Select(f => (f.Image, f.Box)).SequenceEqual(frames.Select(f => (f.Image, f.Box)))).Select(c => c.Name) : [];

    /// <summary>The frames that "Walk*/0,2-3" names, as aecli reads it: the chain, and the first and last number of each part. "*" is every number. Null for anything else.</summary>
    static (string Chain, (int First, int Last)[] Numbers)? Selector(string name)
    {
        if (name.LastIndexOf('/') is not (>= 0 and var slash)) return null;
        var (chain, numbers) = (name[..slash], name[(slash + 1)..]);
        if (numbers == "*") return (chain, [(0, int.MaxValue)]);
        var parts = numbers.Split(',').Select(p => p.Split('-').Select(n => int.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1).ToArray())
            .Select(p => p is [var first] ? (first, first) : p is [var from, var to] && from <= to ? (from, to) : (-1, -1)).ToArray();
        return parts.Any(p => p.Item1 < 0) ? null : (chain, parts);
    }

    /// <summary>Whether a name that Find takes is for this frame, such as "Walk*/0-1" for "WalkDown/1".</summary>
    public static bool IsFor(string name, string frame) => name == frame || (Selector(name) is var (chain, numbers) && Selector(frame) is var (own, number)
        && FileSystemName.MatchesSimpleExpression(chain, own) && numbers.Any(n => n.First <= number[0].First && number[0].First <= n.Last));

    /// <param name="name">A chain, whose name can have "*" in it, then maybe "/" and the numbers of its frames, as in Selector. Empty for every frame.</param>
    public AnimationFrame[] Find(string name)
    {
        var frames = chains.Where(c => name == "" || FileSystemName.MatchesSimpleExpression(name, c.Name)).SelectMany(c => c.Frames).ToArray();
        if (frames.Length > 0) return frames;
        if (Selector(name) is var (chain, numbers))
        {
            var named = chains.Where(c => FileSystemName.MatchesSimpleExpression(chain, c.Name)).ToArray();
            // A number that no chain has is a mistake, also next to others.
            if (named.Length > 0 && numbers.All(n => named.Any(c => c.Frames.Length > (n.Last == int.MaxValue ? 0 : n.Last))))
                return [.. named.SelectMany(c => numbers.SelectMany(n => c.Frames.Where(f => n.First <= f.Number && f.Number <= n.Last))).Distinct()];
            if (named.Length > 0) throw new CliError($"{file}: {named[0].Name} has {named[0].Frames.Length} frame(s), counted from 0, so there is no {name}");
        }
        throw new CliError($"{file} has no frames in \"{name}\"; {(name.Contains('/') ? "frames are written as Walk/0, Walk/0-2, Walk/0,3 or Walk/*, and " : "")}its chains are {string.Join(", ", chains.Select(c => $"{c.Name} ({c.Frames.Length})"))}");
    }
}
