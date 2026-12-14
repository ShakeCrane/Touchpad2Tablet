using System.Runtime.InteropServices;

namespace AsusTouchpad;

/// <summary>Build local input buffers from the Windows descriptor. Never submit reports to a device.</summary>
public static class DescriptorCheck
{
    [DllImport("hid.dll")]
    private static extern int HidP_SetUsageValue(int type, ushort page, ushort link, ushort usage,
        uint value, nint descriptor, [In, Out] byte[] report, uint size);

    [DllImport("hid.dll")]
    private static extern int HidP_SetUsages(int type, ushort page, ushort link, ushort[] usages,
        ref uint count, nint descriptor, [In, Out] byte[] report, uint size);

    private const int Success = 0x110000;

    // The enumerator owns the descriptor. Call synchronously before the reader starts.
    public static string Run(TouchpadDevice source)
    {
        if (source.Descriptor == 0 || source.InputLength <= 0 || source.InputLength > 65535)
            return "unsupported";
        var d = new TouchpadDevice { Descriptor = source.Descriptor, InputLength = source.InputLength };
        d.Axes.AddRange(source.Axes);
        d.Fields.AddRange(source.Fields);
        try
        {
            var x = TouchpadNative.Slots(d).FirstOrDefault();
            if (x == null) return "no-slot";
            var y = d.Axes.First(a => a.Link == x.Link && a.ReportId == x.ReportId && a.Usage == 0x31);
            if (x.Min < 0 || y.Min < 0 || x.Max <= x.Min || y.Max <= y.Min) return "unsupported";
            var count = d.Fields.First(f => f.Report == x.ReportId && f.Page == 13 && f.Usage == 0x54 && !f.Button);
            uint size = (uint)d.InputLength;
            byte[] report = new byte[size];
            report[0] = x.ReportId;
            bool Set(ushort page, ushort link, ushort usage, uint value) =>
                HidP_SetUsageValue(0, page, link, usage, value, d.Descriptor, report, size) == Success;
            var buttons = d.Fields.Any(f => f.Report == x.ReportId && f.Link == x.Link && f.Page == 13 &&
                f.Usage == 0x47 && f.Button) ? new ushort[] { 0x42, 0x47 } : new ushort[] { 0x42 };
            uint n = (uint)buttons.Length;
            if (!Set(13, count.Link, 0x54, 1) || !Set(13, x.Link, 0x51, 0) ||
                HidP_SetUsages(0, 13, x.Link, buttons, ref n, d.Descriptor, report, size) != Success)
                return "unsupported";
            foreach (var fraction in new[] { 0d, 0.5d, 1d })
            {
                var px = (uint)Math.Round(x.Min + ((double)x.Max - x.Min) * fraction);
                var py = (uint)Math.Round(y.Min + ((double)y.Max - y.Min) * (1 - fraction));
                if (!Set(1, x.Link, 0x30, px) || !Set(1, y.Link, 0x31, py)) return "unsupported";
                var frame = TouchpadNative.Decode(d, report);
                if (frame == null || frame.Points.Count != 1) return "no-contact";
                var point = frame.Points[0];
                if (point.RawX != px || point.RawY != py ||
                    Math.Abs(point.X - fraction * 65535) > 1 + 32768d / (x.Max - x.Min) ||
                    Math.Abs(point.Y - (1 - fraction) * 65535) > 1 + 32768d / (y.Max - y.Min))
                    return "axis-mismatch";
            }
            Array.Clear(report);
            report[0] = x.ReportId;
            return TouchpadNative.Decode(d, report)?.Points.Count == 0 ? "ok" : "lift-mismatch";
        }
        catch (Exception) { return "unsupported"; }
        finally { d.Descriptor = 0; }
    }
}
