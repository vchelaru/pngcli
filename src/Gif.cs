namespace PngCli;

/// <summary>Writes an animated GIF that loops forever. The encoder is a shorter form of the one in aecli, so both write the same kind of file.</summary>
static class Gif
{
    /// <summary>Most players show anything shorter much slower.</summary>
    public const decimal ShortestTime = 0.02m;
    const int MaxColors = 256;

    /// <summary>How long each frame is shown, in the hundredths of a second that a GIF counts in. What is rounded off goes to the next frame, so that the whole stays on time.</summary>
    public static int[] Delays(decimal[] seconds)
    {
        var (time, shown) = (0m, 0);
        return [.. seconds.Select(s =>
        {
            time += s;
            var delay = (int)Math.Round(time * 100, MidpointRounding.AwayFromZero) - shown;
            shown += delay;
            return delay;
        })];
    }

    /// <param name="frames">Opaque pictures of one size. They are gone through twice, so that they don't all have to be in memory.</param>
    /// <returns>Whether every color is as it was. With more than a GIF can have, they are rounded.</returns>
    public static bool Write(string path, int width, int height, IEnumerable<Image> frames, int[] delays)
    {
        var colors = new HashSet<uint>();
        foreach (var frame in frames)
            for (var i = 0; i < frame.Pixels.Length; i += 4) colors.Add(Grid.Color(frame.Pixels.AsSpan(i, 4)) | 0xFF);
        var lost = 0;
        while (colors.Select(Rounded).Distinct().Skip(MaxColors).Any()) lost++;
        uint[] palette = [.. colors.Select(Rounded).Distinct()];
        var indices = palette.Select((c, i) => (c, i)).ToDictionary(p => p.c, p => (byte)p.i);
        var bits = 1;
        while (1 << bits < palette.Length) bits++;

        using var file = File.Create(path);
        file.Write("GIF89a"u8);
        Short(width);
        Short(height);
        file.Write([(byte)(0x80 | 0x70 | bits - 1), 0, 0]);
        for (var i = 0; i < 1 << bits; i++)
        {
            var color = i < palette.Length ? palette[i] : 0;
            file.Write([(byte)(color >> 24), (byte)(color >> 16), (byte)(color >> 8)]);
        }
        file.Write([0x21, 0xFF, 0x0B, .. "NETSCAPE2.0"u8, 3, 1, 0, 0, 0]);
        foreach (var (frame, delay) in frames.Zip(delays))
        {
            // Each frame covers all of the one before.
            file.Write([0x21, 0xF9, 4, 1 << 2]);
            Short(delay);
            file.Write([0, 0, 0x2C, 0, 0, 0, 0]);
            Short(width);
            Short(height);
            var codeSize = Math.Max(2, bits);
            file.Write([0, (byte)codeSize]);
            var pixels = new byte[width * height];
            for (var i = 0; i < pixels.Length; i++) pixels[i] = indices[Rounded(Grid.Color(frame.Pixels.AsSpan(i * 4, 4)))];
            Compress(file, pixels, codeSize);
        }
        file.WriteByte(0x3B);
        return lost == 0;

        // The middle of the colors that become one.
        uint Rounded(uint color)
        {
            var low = (1u << lost) - 1;
            var all = low << 24 | low << 16 | low << 8;
            var middle = lost == 0 ? 0 : 1u << lost - 1;
            return color & ~all | middle << 24 | middle << 16 | middle << 8 | 0xFF;
        }

        void Short(int value) => file.Write([(byte)value, (byte)(value >> 8)]);
    }

    /// <summary>LZW with codes that get longer, in blocks of 255 bytes.</summary>
    static void Compress(Stream file, byte[] pixels, int minimumSize)
    {
        const int maxCodes = 4096;
        var (alphabet, end) = (1 << minimumSize, (1 << minimumSize) + 1);
        // The code for a known code and the pixel after it, or 0.
        var children = new int[maxCodes * alphabet];
        var (size, next, waiting, waitingBits) = (minimumSize + 1, end + 1, 0, 0);
        var block = new List<byte>(255);
        Emit(alphabet);
        int prefix = pixels[0];
        foreach (var pixel in pixels.AsSpan(1))
        {
            if (children[prefix * alphabet + pixel] is not 0 and var child) { prefix = child; continue; }
            Emit(prefix);
            if (next < maxCodes)
            {
                children[prefix * alphabet + pixel] = next;
                // The reader is one code behind.
                if (next++ == 1 << size && size < 12) size++;
            }
            else
            {
                Emit(alphabet);
                Array.Clear(children);
                (size, next) = (minimumSize + 1, end + 1);
            }
            prefix = pixel;
        }
        Emit(prefix);
        Emit(end);
        if (waitingBits > 0) Add((byte)waiting);
        if (block.Count > 0) Flush();
        file.WriteByte(0);

        void Emit(int code)
        {
            waiting |= code << waitingBits;
            for (waitingBits += size; waitingBits >= 8; waitingBits -= 8, waiting >>= 8) Add((byte)waiting);
        }

        void Add(byte value)
        {
            block.Add(value);
            if (block.Count == 255) Flush();
        }

        void Flush()
        {
            file.Write([(byte)block.Count, .. block]);
            block.Clear();
        }
    }
}
