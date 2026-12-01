import io

p = r'tools\Touchpad2Tablet.Diagnostics\GameScreenProbe.cs'
s = io.open(p, encoding='utf-8').read()

start = s.index('    private static void SaveLuma(')
end = s.index('    private static byte[]? Capture(int x, int y, int width, int height)')
replacement = '''    /// <summary>
    /// Writes the median still as a plain 24-bit BMP. Deliberately dependency free: the diagnostic
    /// tool ships without System.Drawing so it stays a single small binary.
    /// </summary>
    private static void SaveLuma(string path, int width, int height, byte[] luma)
    {
        var rowSize = ((width * 3) + 3) & ~3;
        var imageSize = rowSize * height;
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var writer = new BinaryWriter(stream);

        writer.Write((byte)'B');
        writer.Write((byte)'M');
        writer.Write(14 + 40 + imageSize);
        writer.Write(0);
        writer.Write(14 + 40);

        writer.Write(40);
        writer.Write(width);
        writer.Write(height);
        writer.Write((short)1);
        writer.Write((short)24);
        writer.Write(0);
        writer.Write(imageSize);
        writer.Write(2835);
        writer.Write(2835);
        writer.Write(0);
        writer.Write(0);

        var row = new byte[rowSize];
        for (var y = height - 1; y >= 0; y--)
        {
            for (var x = 0; x < width; x++)
            {
                var v = luma[(y * width) + x];
                row[x * 3] = v;
                row[(x * 3) + 1] = v;
                row[(x * 3) + 2] = v;
            }

            writer.Write(row);
        }
    }

'''
s = s[:start] + replacement + s[end:]
s = s.replace('still-{DateTime.UtcNow:HHmmssfff}.png', 'still-{DateTime.UtcNow:HHmmssfff}.bmp')
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('replaced with BMP writer')
