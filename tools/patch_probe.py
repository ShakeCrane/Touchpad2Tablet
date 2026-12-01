import io

p = r'tools\Touchpad2Tablet.Diagnostics\GameScreenProbe.cs'
s = io.open(p, encoding='utf-8').read()

old = "        return new Still(width, height, luma);"
new = '''        if (Environment.GetEnvironmentVariable("T2T_SAVE_STILLS") == "1")
        {
            var path = Path.Combine(AppContext.BaseDirectory, $"still-{DateTime.UtcNow:HHmmssfff}.png");
            SaveLuma(path, width, height, luma);
            Console.WriteLine("  still saved: " + path);
        }

        return new Still(width, height, luma);'''
assert old in s
s = s.replace(old, new, 1)

old2 = "    private static byte[]? Capture(int x, int y, int width, int height)"
new2 = '''    private static void SaveLuma(string path, int width, int height, byte[] luma)
    {
        using var bitmap = new System.Drawing.Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var v = luma[(y * width) + x];
                bitmap.SetPixel(x, y, System.Drawing.Color.FromArgb(v, v, v));
            }
        }

        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }

    private static byte[]? Capture(int x, int y, int width, int height)'''
assert old2 in s
s = s.replace(old2, new2, 1)

io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('patched')
