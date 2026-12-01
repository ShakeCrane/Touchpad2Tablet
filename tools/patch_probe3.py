import io

p = r'tools\Touchpad2Tablet.Diagnostics\GameScreenProbe.cs'
s = io.open(p, encoding='utf-8').read()


def sub(old, new, count=1):
    global s
    assert old in s, old[:80]
    s = s.replace(old, new, count)


# 1. capture median frames while re-sending the hover report, so the game never fades its cursor.
sub("""            foreach (var (fx, fy, label) in sequence)
            {
                ParkPen(output, origin, width, height, fx, fy);
                var still = CaptureMedian(origin.X, origin.Y, width, height);""",
    """            foreach (var (fx, fy, label) in sequence)
            {
                ParkPen(output, origin, width, height, fx, fy);
                var keepAlive = () => SendPenAt(output, origin, width, height, fx, fy);
                var still = CaptureMedian(origin.X, origin.Y, width, height, keepAlive);""")

# 2. split the pen write out of ParkPen so it can be reused as a keep-alive
sub("""    private static void ParkPen(
        VMultiPenOutput output, Point origin, int width, int height, double fractionX, double fractionY)
    {""",
    """    private static void ParkPen(
        VMultiPenOutput output, Point origin, int width, int height, double fractionX, double fractionY)
    {
        SendPenAt(output, origin, width, height, fractionX, fractionY);
        Thread.Sleep(160);
    }

    /// <summary>
    /// Sends one hover report at the given fraction. osu! fades its drawn cursor after a moment
    /// without mouse movement, so the capture loop keeps repeating this to hold the cursor visible.
    /// </summary>
    private static void SendPenAt(
        VMultiPenOutput output, Point origin, int width, int height, double fractionX, double fractionY)
    {""")

# 3. the keep-alive must not interfere with the original sleep
sub("""        for (var frame = 0; frame < 4; frame++)
        {
            output.SendPen(
                Math.Clamp((penX - screenX) / (double)Math.Max(1, screenWidth - 1), 0d, 1d),
                Math.Clamp((penY - screenY) / (double)Math.Max(1, screenHeight - 1), 0d, 1d),
                tipDown: false, pressure: 0);
            Thread.Sleep(9);
        }

        Thread.Sleep(160);
    }""",
    """        output.SendPen(
            Math.Clamp((penX - screenX) / (double)Math.Max(1, screenWidth - 1), 0d, 1d),
            Math.Clamp((penY - screenY) / (double)Math.Max(1, screenHeight - 1), 0d, 1d),
            tipDown: false, pressure: 0);
    }""")

# 4. thread the keep-alive through CaptureMedian
sub("""    private static Still? CaptureMedian(int x, int y, int width, int height)
    {
        var frames = new List<byte[]>(MedianFrames);
        for (var i = 0; i < MedianFrames; i++)
        {""",
    """    private static Still? CaptureMedian(int x, int y, int width, int height, Action? keepAlive = null)
    {
        var frames = new List<byte[]>(MedianFrames);
        for (var i = 0; i < MedianFrames; i++)
        {
            keepAlive?.Invoke();""")

io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('patched keep-alive')
