using System.Buffers.Binary;
using System.IO.Compression;
using StbImageSharp;

namespace PngCli.Tests;

/// <summary>PNGs made for the tests in a temp folder, written without the tool's own encoder.</summary>
static class TestFiles
{
    static readonly string Root = Directory.CreateTempSubdirectory("pngcli-").FullName;
    static int count;

    static TestFiles() => AppDomain.CurrentDomain.ProcessExit += (_, _) => Directory.Delete(Root, recursive: true);

    public static string NewPath(string extension = ".png") => Path.Combine(Root, $"{Interlocked.Increment(ref count)}{extension}");

    public static string WriteText(string text, string extension = ".txt")
    {
        var path = NewPath(extension);
        File.WriteAllText(path, text);
        return path;
    }

    /// <param name="pixels">RRGGBBAA of each pixel, row by row.</param>
    public static string WritePng(int width, params uint[] pixels) => WritePng(width, pixels.Length / width, 8, 6,
        [.. pixels.SelectMany(p => new[] { (byte)(p >> 24), (byte)(p >> 16), (byte)(p >> 8), (byte)p })]);

    public static string WritePng(int width, int height, byte bitDepth, byte colorType, byte[] data, byte[]? palette = null)
    {
        var path = NewPath();
        using var file = File.Create(path);
        file.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10]);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        (header[8], header[9]) = (bitDepth, colorType);
        Chunk("IHDR"u8, header);
        if (palette != null) Chunk("PLTE"u8, palette);
        var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal))
            foreach (var row in data.Chunk(data.Length / height)) { zlib.WriteByte(0); zlib.Write(row); }
        Chunk("IDAT"u8, compressed.ToArray());
        Chunk("IEND"u8, []);
        return path;

        void Chunk(ReadOnlySpan<byte> type, byte[] content)
        {
            byte[] body = [.. type, .. content];
            var number = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(number, content.Length);
            file.Write(number);
            file.Write(body);
            var crc = uint.MaxValue;
            foreach (var b in body)
            {
                crc ^= b;
                for (var i = 0; i < 8; i++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB88320 : crc >> 1;
            }
            BinaryPrimitives.WriteUInt32BigEndian(number, ~crc);
            file.Write(number);
        }
    }

    /// <summary>The RRGGBBAA of each pixel of a PNG.</summary>
    public static uint[] PixelsOf(string path) =>
        [.. ImageResult.FromMemory(File.ReadAllBytes(path), ColorComponents.RedGreenBlueAlpha).Data.Chunk(4).Select(p => BinaryPrimitives.ReadUInt32BigEndian(p))];
}
