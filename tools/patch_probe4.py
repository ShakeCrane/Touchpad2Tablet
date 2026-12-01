import io

p = r'tools\Touchpad2Tablet.Diagnostics\GameScreenProbe.cs'
s = io.open(p, encoding='utf-8').read()


def sub(old, new, count=1):
    global s
    assert old in s, old[:80]
    s = s.replace(old, new, count)


# The keep-alive has to *move* the pen a little: a repeated identical report produces no mouse
# message, and osu! then keeps its drawn cursor faded out for the whole capture.
sub("""    private static void SendPenAt(
        VMultiPenOutput output, Point origin, int width, int height, double fractionX, double fractionY)
    {""",
    """    private static int _jitterToggle;

    private static void SendPenAt(
        VMultiPenOutput output, Point origin, int width, int height, double fractionX, double fractionY)
    {
        // Two device units of wobble is invisible on screen but keeps generating mouse movement,
        // which is what keeps the game's own cursor drawn.
        var jitter = (Interlocked.Increment(ref _jitterToggle) & 1) == 0 ? 0 : 2;""")

sub("""        var penX = origin.X + (int)Math.Round(width * fractionX);
        var penY = origin.Y + (int)Math.Round(height * fractionY);
        output.SendPen(""",
    """        var penX = origin.X + (int)Math.Round(width * fractionX) + jitter;
        var penY = origin.Y + (int)Math.Round(height * fractionY);
        output.SendPen(""")

io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('patched jitter')
