using System.IO.Compression;

namespace Nullref.Timesheets.MockData;

/// <summary>
/// Draws a small receipt-like PNG (paper with rows of dark "text") for demonstration expenses, so the receipt thumbnail has something
/// to show. Written by hand so the generator needs no imaging library.
/// </summary>
internal static class MockReceiptImage
{
    private const int Width = 160;
    private const int Height = 220;

    public static byte[] Png(int seed)
    {
        var random = new Random(seed);
        var raw = new byte[(Width * 3 + 1) * Height];

        for (var y = 0; y < Height; y++)
        {
            var row = y * (Width * 3 + 1);
            raw[row] = 0; // filter: none

            // Every fourth pair of lines is a row of text: dark runs of random length with gaps between them.
            var isText = y > 16 && y < Height - 16 && y % 8 < 3;
            var dark = false;
            var run = 0;
            for (var px = 0; px < Width; px++)
            {
                if (isText && px >= 16 && px < Width - 16)
                {
                    if (run == 0)
                    {
                        dark = !dark;
                        run = random.Next(3, 18);
                    }

                    run--;
                }
                else
                {
                    dark = false;
                }

                var shade = (byte)(dark ? 70 : (px < 4 || px >= Width - 4 ? 225 : 248));
                var at = row + 1 + px * 3;
                raw[at] = shade;
                raw[at + 1] = shade;
                raw[at + 2] = shade;
            }

        }

        using var output = new MemoryStream();
        output.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        var header = new byte[13];
        WriteInt(header, 0, Width);
        WriteInt(header, 4, Height);
        header[8] = 8; // bit depth
        header[9] = 2; // colour type: RGB
        WriteChunk(output, "IHDR", header);

        using (var compressed = new MemoryStream())
        {
            using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
                zlib.Write(raw);
            WriteChunk(output, "IDAT", compressed.ToArray());
        }

        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    private static void WriteChunk(Stream stream, string type, byte[] data)
    {
        var length = new byte[4];
        WriteInt(length, 0, data.Length);
        stream.Write(length);

        var body = new byte[4 + data.Length];
        System.Text.Encoding.ASCII.GetBytes(type, body);
        data.CopyTo(body, 4);
        stream.Write(body);

        var crc = new byte[4];
        WriteInt(crc, 0, unchecked((int)Crc32(body)));
        stream.Write(crc);
    }

    private static void WriteInt(byte[] target, int offset, int value)
    {
        target[offset] = (byte)(value >> 24);
        target[offset + 1] = (byte)(value >> 16);
        target[offset + 2] = (byte)(value >> 8);
        target[offset + 3] = (byte)value;
    }

    private static uint Crc32(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var k = 0; k < 8; k++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }

        return ~crc;
    }
}
