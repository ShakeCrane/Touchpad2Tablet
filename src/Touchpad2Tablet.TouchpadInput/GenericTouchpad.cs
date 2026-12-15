// ---------------------------------------------------------------------------------------------------
// Patched copy of the OpenTabletDriver "AsusTouchpad" reader, vendored so the repository - not a git
// submodule's working tree - is what the build actually compiles.
//
// Upstream: OpenTabletDriver (LGPL-3.0, see LICENSE-OpenTabletDriver-LGPL-3.0.txt in the release package).
// Local changes, all in service of other vendors' touchpads:
//   * frame assembly prefers slots that are actually in contact instead of taking the first N by link order
//     (hybrid-mode devices report one contact per frame on an arbitrary link);
//   * a device that declares a single report id but delivers buffers without the id byte is decoded using
//     that id, instead of silently producing nothing;
//   * runtime counters so the diagnostic report can say why a device produced no touch points.
// ---------------------------------------------------------------------------------------------------
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace AsusTouchpad;
public record HidField(byte Report, ushort Page, ushort Usage, ushort Link, bool Button, bool Absolute, int Min, int Max, int PhysicalMin, int PhysicalMax, uint Units, int Exponent, int Bits);
public readonly record struct TouchFrame
{
    public TouchPoints Points { get; }
    public uint ContactCount { get; }
    public uint? Scan { get; }

    public TouchFrame(List<TouchPoint> points, uint contactCount, uint? scan)
    {
        var snapshot = new TouchPoints();
        foreach (var point in points) snapshot.Append(point);
        Points = snapshot;
        ContactCount = contactCount;
        Scan = scan;
    }

    internal TouchFrame(TouchPoints points, uint? scan)
    {
        Points = points;
        ContactCount = (uint)points.Count;
        Scan = scan;
    }
}

// Built locally, then owned by one published frame. A preview may retain it indefinitely.
// The normal zero/one-finger case needs neither a List nor a separate point allocation.
public struct TouchPoints : IReadOnlyList<TouchPoint>
{
    private TouchPoint first;
    private List<TouchPoint>? additional;
    public int Count { get; private set; }

    public readonly TouchPoint this[int index] => (uint)index >= (uint)Count
        ? throw new ArgumentOutOfRangeException(nameof(index))
        : index == 0 ? first : additional![index - 1];

    internal void Append(TouchPoint point)
    {
        if (Count == 0) first = point;
        else (additional ??= new List<TouchPoint>(1)).Add(point);
        Count++;
    }

    public readonly IEnumerator<TouchPoint> GetEnumerator()
    {
        for (int i = 0; i < Count; i++) yield return this[i];
    }

    readonly System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}

public sealed partial class TouchpadDevice
{
    public uint Vendor, Product;
    public string Name = "Precision Touchpad", Signature = "";
    public TouchpadConnection Connection { get; internal set; }
    public string DescriptorStatus { get; set; } = "unchecked";
    public int InputLength;

    /// <summary>Descriptor summary, so a report can be matched against a known-good device.</summary>
    public ushort LinkCollectionNodes, DeclaredInputBytes;
    /// <summary>Runtime decode counters, so a report can say why a device produced nothing.</summary>
    public long ShortPackets, HandleMismatchDrops, MalformedReports, UnexpectedReportLengths;

    /// <summary>Report length seen on the wire; differs from the declared one on devices that omit the id.</summary>
    public int? ObservedReportLength;

    /// <summary>When the first and the most recent raw report arrived, per device.</summary>
    public DateTimeOffset? FirstReportAtUtc, LastReportAtUtc;

    /// <summary>
    /// The newest contact, kept as raw usages next to the normalised values. A report saying "the pointer is
    /// in the wrong place" is only actionable if the raw value and what it was mapped to are both visible.
    /// </summary>
    public uint? LastRawX, LastRawY;
    public ushort? LastNormalizedX, LastNormalizedY;
    public int? LastAxisMinX, LastAxisMaxX;

    public long SlotUsagesFailed, SlotValueMissing, NoContactsDecoded, SlotsBeyondLimit;

    public long FramesDecoded, NoMatchingSlots, NoContactCountField, NoContactCountValue, MissingValues,
        DecodeReportIds, RawReports, EmptyFrames, MaxContactsSeen;
    public readonly List<HidField> Fields = new();
    public readonly ContactFrames Frames = new();
    internal TouchpadNative.Layout? CachedLayout;
    public float? Width => Millimeters(Axes.FirstOrDefault(a => a.Usage == 0x30));
    public float? Height => Millimeters(Axes.FirstOrDefault(a => a.Usage == 0x31));

    static float? Millimeters(Axis? axis)
    {
        if (axis == null || axis.PhysicalMax <= axis.PhysicalMin)
            return null;
        int exponent = axis.Exponent & 15;
        if (exponent >= 8)
            exponent -= 16;
        double factor = axis.Units == 0x11 ? 10 : axis.Units == 0x13 ? 25.4 : 0;
        double value = ((double)axis.PhysicalMax - axis.PhysicalMin) * Math.Pow(10, exponent) * factor;
        return value > 1 && value < 1000 ? (float)value : null;
    }
}

public sealed class ContactFrames
{
    /// <summary>
    /// Turns the decoded slots of one report into a frame.
    ///
    /// Vendors disagree about <c>ContactCount</c>: some set it only for multi-touch and report 0 for a single
    /// finger, some repeat it inside every contact collection (so the first one read is often the untouched
    /// link's 0), and hybrid devices split one scan across several reports. Trusting the count therefore
    /// drops real contacts - which is exactly what "the touchpad works in Windows but produces no pointer
    /// here" looked like.
    ///
    /// The rule is: report the contacts that are actually in range, one frame per report, with the count set
    /// from what was observed. Nothing is held back waiting for more reports, so a contact can never be lost
    /// to a scan time that changed in between; multi-finger gestures simply arrive as consecutive
    /// one-contact frames, which is all this application supports anyway.
    /// </summary>
    public TouchFrame Push(uint count, uint? timestamp, List<(TouchPoint Point, bool Active)> slots)
    {
        var distinct = new TouchPoints();
        foreach (var slot in slots)
            if (slot.Active) Add(ref distinct, slot.Point);
        return Finish(count, timestamp, distinct);
    }

    internal void Add(ref TouchPoints distinct, TouchPoint point)
    {
        // The decoder bounds this list at 16 contacts. Most reports contain zero or one.
        for (int i = 0; i < distinct.Count; i++)
            if (distinct[i].Id == point.Id)
            {
                DuplicateContactsIgnored++;
                return;
            }
        distinct.Append(point);
    }

    internal TouchFrame Finish(uint count, uint? timestamp, TouchPoints distinct)
    {
        if (count > 127) ImpossibleCounts++;
        if (distinct.Count > 0 && count != distinct.Count) DeclaredCountMismatches++;
        return new(distinct, timestamp);
    }

    /// <summary>Frame-assembly decisions worth seeing in a diagnostic report.</summary>
    public long ImpossibleCounts, DuplicateContactsIgnored, DeclaredCountMismatches;
}

/// <summary>A raw-input device that was not accepted, and why.</summary>
public sealed record RejectedTouchpad(uint Vendor, uint Product, ushort UsagePage, ushort Usage, string Reason);

/// <summary>
/// Outcome of the last enumeration. Without this a report can only show devices that were accepted, so a
/// touchpad that never made it into the list - the usual reason "it works in Windows but not here" - left
/// no trace at all.
/// </summary>
public static class TouchpadDiscovery
{
    public static DateTimeOffset? DiscoveredAtUtc;

    public static readonly List<RejectedTouchpad> Rejected = new();
    public static long RawDevices, NonHidDevices, HidDevices, Accepted, RejectedNotListed;

    /// <summary>Entries kept per report; the count of the rest is still recorded.</summary>
    public const int RejectedListLimit = 24;

    /// <summary>
    /// One enumeration's counters, kept apart from the shared statics until the pass finishes.
    ///
    /// Two enumerations can overlap - the reconnect probe runs on the thread pool while the window refreshes devices -
    /// and before this they both cleared and incremented the same static numbers, so a report could claim "0 devices
    /// were rejected" while another pass had just rejected several.
    /// </summary>
    public sealed class Pass
    {
        public long RawDevices;
        public long NonHidDevices;
        public long HidDevices;
        public long Accepted;
        public long RejectedNotListed;
    }

    [ThreadStatic]
    private static Pass? _currentPass;

    /// <summary>The pass this thread is filling in, created on first use.</summary>
    public static Pass CurrentPass => _currentPass ??= new Pass();

    /// <summary>Clears the list at the start of a pass; the numbers live on <see cref="CurrentPass"/>.</summary>
    public static void Reset()
    {
        lock (Rejected)
            Rejected.Clear();
        _currentPass = new Pass();
        DiscoveredAtUtc = DateTimeOffset.UtcNow;
    }

    /// <summary>Copies a finished pass into the shared statics, once, so readers see a consistent set.</summary>
    public static void Publish(Pass pass)
    {
        lock (Rejected)
        {
            RawDevices = pass.RawDevices;
            NonHidDevices = pass.NonHidDevices;
            HidDevices = pass.HidDevices;
            Accepted = pass.Accepted;
            RejectedNotListed = pass.RejectedNotListed;
            DiscoveredAtUtc = DateTimeOffset.UtcNow;
        }
    }

    public static void Reject(uint vendor, uint product, ushort page, ushort usage, string reason)
    {
        lock (Rejected)
        {
            if (Rejected.Count < RejectedListLimit)
                Rejected.Add(new RejectedTouchpad(vendor, product, page, usage, reason));
            else
            {
                // Keep the failed touchpad collection even on PCs with many unrelated HID devices.
                if (page == 13 && usage == 5)
                {
                    int index = Rejected.FindLastIndex(r => r.UsagePage != 13 || r.Usage != 5);
                    if (index >= 0) Rejected[index] = new RejectedTouchpad(vendor, product, page, usage, reason);
                }
                CurrentPass.RejectedNotListed++;
            }
        }
    }
}

public static partial class TouchpadNative
{
    [DllImport("hid.dll")]
    static extern int HidP_GetButtonCaps(int type, IntPtr caps, ref ushort count, IntPtr data);
    public static List<TouchpadDevice> Enumerate()
    {
        if (!OperatingSystem.IsWindows())
            return new();
        var result = new List<TouchpadDevice>();
        uint count = 0;
        if (GetRawInputDeviceList(null, ref count, (uint)Marshal.SizeOf<RawDevice>()) == uint.MaxValue)
            throw new System.ComponentModel.Win32Exception();
        var list = new RawDevice[count];
        if (GetRawInputDeviceList(list, ref count, (uint)Marshal.SizeOf<RawDevice>()) == uint.MaxValue)
            throw new System.ComponentModel.Win32Exception();
        TouchpadDiscovery.Reset();
        TouchpadDiscovery.CurrentPass.RawDevices = count;

        foreach (var raw in list.Take((int)count))
        {
            if (raw.Type != 2)
            {
                TouchpadDiscovery.CurrentPass.NonHidDevices++;
                continue;
            }

            TouchpadDiscovery.CurrentPass.HidDevices++;
            IntPtr info = Marshal.AllocHGlobal(64);
            TouchpadDevice? dev = null;
            try
            {
                uint n = 32;
                Marshal.WriteInt32(info, 32);
                if (GetRawInputDeviceInfo(raw.Handle, 0x2000000b, info, ref n) == uint.MaxValue)
                {
                    TouchpadDiscovery.Reject(0, 0, 0, 0, "RIDI_DEVICEINFO failed");
                    continue;
                }

                var page = (ushort)Marshal.ReadInt16(info, 20);
                var usage = (ushort)Marshal.ReadInt16(info, 22);
                if (page != 13 || usage != 5)
                {
                    // Not a Digitizer/TouchPad collection. This is the most common reason a device that
                    // works in Windows is missing from the list entirely.
                    TouchpadDiscovery.Reject((uint)Marshal.ReadInt32(info, 8), (uint)Marshal.ReadInt32(info, 12),
                        page, usage, "这不是 Precision Touchpad：用途页/用途不符合");
                    continue;
                }
                dev = new TouchpadDevice
                {
                    Handle = raw.Handle,
                    Vendor = (uint)Marshal.ReadInt32(info, 8),
                    Product = (uint)Marshal.ReadInt32(info, 12)
                };
                n = 0;
                GetRawInputDeviceInfo(raw.Handle, 0x20000007, IntPtr.Zero, ref n);
                IntPtr name = Marshal.AllocHGlobal(checked((int)n * 2 + 2));
                try
                {
                    if (GetRawInputDeviceInfo(raw.Handle, 0x20000007, name, ref n) == uint.MaxValue)
                        throw new System.ComponentModel.Win32Exception();
                    dev.Path = Marshal.PtrToStringUni(name) ?? "";
                }
                finally
                {
                    Marshal.FreeHGlobal(name);
                }

                try
                {
                    var parts = dev.Path.Substring(4).Split('#');
                    dev.Connection = TouchpadBus.Lookup(string.Join("\\", parts.Take(3)));
                    using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + string.Join("\\", parts.Take(3)));
                    dev.Name = ((key?.GetValue("FriendlyName") ?? key?.GetValue("DeviceDesc")) as string)?.Split(';').Last() ?? dev.Name;
                }
                catch
                {
                }

                n = 0;
                if (GetRawInputDeviceInfo(raw.Handle, 0x20000005, IntPtr.Zero, ref n) == uint.MaxValue || n == 0)
                {
                    TouchpadDiscovery.Reject(dev.Vendor, dev.Product, page, usage, "no preparsed data");
                    throw new InvalidOperationException("No preparsed data");
                }
                dev.Descriptor = Marshal.AllocHGlobal((int)n);
                if (GetRawInputDeviceInfo(raw.Handle, 0x20000005, dev.Descriptor, ref n) == uint.MaxValue)
                    throw new System.ComponentModel.Win32Exception();

                DescribeDescriptor(dev, (int)n);
                if (HidP_GetCaps(dev.Descriptor, info) != Success)
                    throw new InvalidOperationException("HID capabilities unavailable");
                dev.InputLength = (ushort)Marshal.ReadInt16(info, 4);
                ReadFields(dev, (ushort)Marshal.ReadInt16(info, 48), false);
                ReadFields(dev, (ushort)Marshal.ReadInt16(info, 46), true);
                foreach (var f in dev.Fields.Where(f => f.Page == 1 && f.Absolute && !f.Button && (f.Usage == 0x30 || f.Usage == 0x31) && f.Max > f.Min))
                    dev.Axes.Add(new(f.Link, f.Usage, f.Min, f.Max, f.PhysicalMin, f.PhysicalMax, f.Units, f.Exponent, f.Report, f.Bits));
                var slots = Slots(dev).ToList();
                if (slots.Count == 0)
                {
                    TouchpadDiscovery.Reject(dev.Vendor, dev.Product, page, usage,
                        "no complete contact slots (needs X/Y, Contact ID, Tip Switch and Contact Count per link)");
                    throw new InvalidOperationException("No complete absolute contact fields");
                }
                dev.Signature = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(dev.InputLength + string.Join("|", dev.Fields))));
                result.Add(dev);
                dev = null;
                TouchpadDiscovery.CurrentPass.Accepted++;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine("Touchpad discovery: " + ex.Message);
            }
            finally
            {
                dev?.Dispose();
                Marshal.FreeHGlobal(info);
            }
        }

        // One consistent set of numbers for whoever reads them next; overlapping passes cannot interleave now.
        TouchpadDiscovery.Publish(TouchpadDiscovery.CurrentPass);

        return result;
    }

    /// <summary>
    /// Summary of the descriptor. The value that identifies a device model is <see cref="TouchpadDevice.Signature"/>,
    /// which is derived from the field list and therefore comparable between machines; a hash of the preparsed
    /// data would depend on the Windows HID parser version and could not be compared anywhere else.
    /// </summary>
    static void DescribeDescriptor(TouchpadDevice dev, int size)
    {
        IntPtr caps = Marshal.AllocHGlobal(64);
        try
        {
            if (HidP_GetCaps(dev.Descriptor, caps) == Success)
            {
                // HIDP_CAPS: Usage(0), UsagePage(2), InputReportByteLength(4, includes the report id),
                // Output(6), Feature(8), 17 reserved ushorts (10..43), NumberLinkCollectionNodes(44).
                dev.DeclaredInputBytes = (ushort)Marshal.ReadInt16(caps, 4);
                dev.LinkCollectionNodes = (ushort)Marshal.ReadInt16(caps, 44);
            }
        }
        catch
        {
        }
        finally
        {
            Marshal.FreeHGlobal(caps);
        }

    }

    static void ReadFields(TouchpadDevice dev, ushort count, bool buttons)
    {
        if (count == 0)
            return;
        IntPtr buffer = Marshal.AllocHGlobal(count * 72);
        try
        {
            int status = buttons ? HidP_GetButtonCaps(0, buffer, ref count, dev.Descriptor) : HidP_GetValueCaps(0, buffer, ref count, dev.Descriptor);
            if (status != Success)
                throw new InvalidOperationException("HID field discovery failed");
            for (int i = 0; i < count; i++)
            {
                IntPtr p = IntPtr.Add(buffer, i * 72);
                ushort lo = (ushort)Marshal.ReadInt16(p, 56), hi = Marshal.ReadByte(p, 12) != 0 ? (ushort)Marshal.ReadInt16(p, 58) : lo;
                ushort page = (ushort)Marshal.ReadInt16(p);
                if (!buttons && (ushort)Marshal.ReadInt16(p, 20) != 1)
                    continue;
                foreach (ushort usage in page == 1 ? new ushort[]
                {
                    0x30,
                    0x31
                }

                : page == 13 ? new ushort[]
                {
                    0x42,
                    0x47,
                    0x51,
                    0x54,
                    0x56
                }

                : Array.Empty<ushort>())
                    if (usage >= lo && usage <= hi)
                        dev.Fields.Add(new(Marshal.ReadByte(p, 2), page, usage, (ushort)Marshal.ReadInt16(p, 6), buttons, Marshal.ReadByte(p, 15) != 0, buttons ? 0 : Marshal.ReadInt32(p, 40), buttons ? 0 : Marshal.ReadInt32(p, 44), buttons ? 0 : Marshal.ReadInt32(p, 48), buttons ? 0 : Marshal.ReadInt32(p, 52), buttons ? 0 : (uint)Marshal.ReadInt32(p, 36), buttons ? 0 : Marshal.ReadInt32(p, 32), buttons ? 1 : (ushort)Marshal.ReadInt16(p, 18)));
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>Most contact slots looked at in one report. Real touchpads declare two to ten.</summary>
    private const int MaxContactSlots = 16;

    /// <summary>Most buttons read from one link. The buffer used to be fixed at 128 with no explanation on overflow.</summary>
    private const int MaxButtonsPerLink = 128;

    internal static IEnumerable<TouchpadDevice.Axis> Slots(TouchpadDevice d) => d.Axes.Where(x => x.Usage == 0x30 && d.Axes.Any(y => y.Usage == 0x31 && y.Link == x.Link && y.ReportId == x.ReportId) && d.Fields.Any(f => f.Report == x.ReportId && f.Link == x.Link && f.Page == 13 && f.Usage == 0x51 && !f.Button) && d.Fields.Any(f => f.Report == x.ReportId && f.Link == x.Link && f.Page == 13 && f.Usage == 0x42 && f.Button) && d.Fields.Any(f => f.Report == x.ReportId && f.Page == 13 && f.Usage == 0x54 && !f.Button));
    static uint? Value(TouchpadDevice d, byte[] raw, ushort page, ushort link, ushort usage) => HidP_GetUsageValue(0, page, link, usage, out uint v, d.Descriptor, raw, (uint)raw.Length) == Success ? v : null;
    public static ushort NormalizeAxis(uint raw, TouchpadDevice.Axis axis)
    {
        long value = raw;
        if (axis.Min < 0 && axis.BitSize > 0 && axis.BitSize <= 32)
        {
            long sign = 1L << (axis.BitSize - 1);
            value &= (1L << axis.BitSize) - 1;
            value = (value ^ sign) - sign;
        }

        return (ushort)Math.Round(Math.Clamp(((double)value - axis.Min) / ((double)axis.Max - axis.Min), 0, 1) * 65535);
    }

    internal sealed record Slot(TouchpadDevice.Axis X, TouchpadDevice.Axis Y, bool Confidence);
    internal sealed record ReportLayout(Slot[] Slots, ushort CountLink, ushort? ScanLink);
    internal sealed class Layout
    {
        internal readonly Dictionary<byte, ReportLayout> Reports = new();
        internal readonly byte[] Ids;

        internal Layout(TouchpadDevice device)
        {
            // Axes and HID fields are immutable after enumeration. A reconnect creates a new device.
            foreach (var group in Slots(device).GroupBy(a => a.ReportId))
            {
                var id = group.Key;
                var count = device.Fields.First(f => f.Report == id && f.Page == 13 && f.Usage == 0x54 && !f.Button);
                var scan = device.Fields.FirstOrDefault(f => f.Report == id && f.Page == 13 && f.Usage == 0x56 && !f.Button);
                var slots = group.Take(MaxContactSlots + 1).Select(x => new Slot(x,
                    device.Axes.First(a => a.Usage == 0x31 && a.Link == x.Link && a.ReportId == id),
                    device.Fields.Any(f => f.Report == id && f.Link == x.Link && f.Page == 13 && f.Usage == 0x47 && f.Button)));
                Reports.Add(id, new ReportLayout(slots.ToArray(), count.Link, scan?.Link));
            }
            Ids = Reports.Keys.ToArray();
        }
    }

    [ThreadStatic] private static ushort[]? usageBuffer;
    [ThreadStatic] private static byte[]? prefixedReport;

    public static TouchFrame? Decode(TouchpadDevice d, byte[] raw)
    {
        if (raw.Length == 0) return null;
        var layout = d.CachedLayout ??= new Layout(d);
        var report = raw;
        if (!layout.Reports.TryGetValue(raw[0], out var format))
        {
            var match = SlotSelector.Decide(layout.Ids, raw[0], raw.Length, d.InputLength);
            if (match.Kind != SlotMatch.Prepend)
            {
                d.NoMatchingSlots++;
                return null;
            }
            format = layout.Reports[match.ReportId];
            int size = raw.Length + 1;
            report = size > 4096 ? new byte[size]
                : prefixedReport?.Length == size ? prefixedReport : prefixedReport = new byte[size];
            report[0] = match.ReportId;
            Buffer.BlockCopy(raw, 0, report, 1, raw.Length);
            d.DecodeReportIds++;
        }
        var count = Value(d, report, 13, format.CountLink, 0x54);
        if (!count.HasValue)
        {
            // Same reasoning as above: this report carries no usable information, so it is dropped rather than
            // mistaken for a release.
            d.NoContactCountValue++;
            return null;
        }

        var scan = format.ScanLink is ushort scanLink ? Value(d, report, 13, scanLink, 0x56) : null;
        var contacts = new TouchPoints();
        var buttons = usageBuffer ??= new ushort[MaxButtonsPerLink];
        bool anyValidSlot = false;
        int visited = 0;
        foreach (var slot in format.Slots)
        {
            if (++visited > MaxContactSlots) { d.SlotsBeyondLimit++; break; }
            var x = slot.X;
            var y = slot.Y;
            uint n = (uint)buttons.Length;
            if (HidP_GetUsages(0, 13, x.Link, buttons, ref n, d.Descriptor, report, (uint)report.Length) != Success)
            {
                d.SlotUsagesFailed++;
                continue;
            }

            // Only the prefix returned by HidP belongs to this slot.
            var usages = buttons.AsSpan(0, (int)Math.Min(n, (uint)buttons.Length));
            bool active = usages.Contains((ushort)0x42) && (!slot.Confidence || usages.Contains((ushort)0x47));
            // A lift needs at least one complete slot. Later idle slots contribute no coordinates.
            if (!active && anyValidSlot) continue;
            var vx = Value(d, report, 1, x.Link, 0x30);
            var vy = Value(d, report, 1, y.Link, 0x31);
            var id = Value(d, report, 13, x.Link, 0x51);
            if (!vx.HasValue || !vy.HasValue || !id.HasValue)
            {
                // A short buffer or a link that does not match the layout: skip this contact, keep the rest.
                d.SlotValueMissing++;
                continue;
            }
            anyValidSlot = true;
            if (!active) continue;
            var normalizedX = NormalizeAxis(vx.Value, x);
            var normalizedY = NormalizeAxis(vy.Value, y);
            d.LastRawX = vx;
            d.LastRawY = vy;
            d.LastNormalizedX = normalizedX;
            d.LastNormalizedY = normalizedY;
            d.LastAxisMinX = x.Min;
            d.LastAxisMaxX = x.Max;
            d.Frames.Add(ref contacts, new(id.Value, normalizedX, normalizedY, vx.Value, vy.Value));
        }

        d.FramesDecoded++;
        if (!anyValidSlot)
        {
            // Every slot in this report was unusable (short buffer, layout mismatch, missing values). Saying
            // "no contact" here would look exactly like a finger lift and release the pen mid-stroke.
            d.NoContactsDecoded++;
            return null;
        }

        return d.Frames.Finish(count.Value, scan, contacts);
    }
}