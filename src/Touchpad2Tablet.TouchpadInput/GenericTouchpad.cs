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
public record TouchFrame(List<TouchPoint> Points, uint ContactCount, uint? Scan);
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
    public TouchFrame? Push(uint count, uint? timestamp, List<(TouchPoint Point, bool Active)> slots)
    {
        // The declared count is advisory everywhere: it is missing on single-finger frames of some devices,
        // repeated per contact collection on others, and occasionally garbage. It never decides whether a
        // contact that is in range gets reported.
        if (count > 127)
            ImpossibleCounts++;

        var actives = slots.Where(slot => slot.Active).Select(slot => slot.Point).ToList();
        if (actives.Count == 0)
            return new(new(), 0, timestamp);

        // A device that repeats a contact id is broken, but dropping the whole frame would hide the contacts
        // that are fine. Keep the first of each id.
        var distinct = new List<TouchPoint>(actives.Count);
        var seenIds = new HashSet<uint>();
        foreach (var point in actives)
        {
            if (seenIds.Add(point.Id))
                distinct.Add(point);
            else
                DuplicateContactsIgnored++;
        }

        if (count != distinct.Count)
            DeclaredCountMismatches++;

        return new(distinct, (uint)distinct.Count, timestamp);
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

    public static TouchFrame? Decode(TouchpadDevice d, byte[] raw)
    {
        if (raw.Length == 0)
            return null;
        // Uniqueness has to be judged on report ids that actually carry contact slots: a composite device
        // that also exposes a mouse or pen collection declares several ids, and requiring exactly one used
        // to disable this fallback on precisely those devices.
        // One pass over the descriptor per report: the axes never change after enumeration, and this used to walk
        // the whole axis list (with its nested field predicates) three times for every frame.
        var allSlots = Slots(d).ToList();
        var slotReportIds = allSlots.Select(slot => slot.ReportId).ToList();

        // The matching rule lives in SlotSelector so it can be tested without a touchpad. It is exactly the rule that
        // broke on composite devices (a mouse collection in the same HID descriptor declares a second report id).
        var match = SlotSelector.Decide(slotReportIds, raw.Length > 0 ? raw[0] : null, raw.Length, d.InputLength);

        var slots = match.Kind == SlotMatch.Direct
            ? allSlots.Where(x => x.ReportId == match.ReportId).ToList()
            : new List<TouchpadDevice.Axis>();
        var report = raw;

        if (match.Kind == SlotMatch.Prepend)
        {
            // The buffer carries no report-id byte even though the descriptor declares one. Filtering the
            // slots was not enough: every HidP call below would then read the buffer at the wrong offset.
            // Prepend the id and decode against that copy.
            report = new byte[raw.Length + 1];
            report[0] = match.ReportId;
            Buffer.BlockCopy(raw, 0, report, 1, raw.Length);
            slots = allSlots.Where(x => x.ReportId == match.ReportId).ToList();
            if (slots.Count > 0)
                d.DecodeReportIds++;
        }

        if (slots.Count == 0)
        {
            d.NoMatchingSlots++;
            return null;
        }
        var effectiveReportId = slots[0].ReportId;
        var countField = d.Fields.FirstOrDefault(f => f.Report == effectiveReportId && f.Page == 13 && f.Usage == 0x54 && !f.Button);
        if (countField == null)
        {
            d.NoContactCountField++;
            return null;
        }
        var count = Value(d, report, 13, countField.Link, 0x54);
        if (!count.HasValue)
        {
            // Same reasoning as above: this report carries no usable information, so it is dropped rather than
            // mistaken for a release.
            d.NoContactCountValue++;
            return null;
        }

        var scanField = d.Fields.FirstOrDefault(f => f.Report == effectiveReportId && f.Page == 13 && f.Usage == 0x56 && !f.Button);
        var scan = scanField == null ? null : Value(d, report, 13, scanField.Link, 0x56);
        var contacts = new List<(TouchPoint, bool)>();
        // One buffer for the whole report instead of one per contact slot: this ran on every frame, and the
        // contents are read and discarded before the next slot.
        ushort[] buttons = new ushort[MaxButtonsPerLink];
        var visited = 0;
        foreach (var x in slots)
        {
            // A descriptor can declare as many slots as it likes; walking thousands of them per frame would cost more
            // than the pen is worth, and the ones beyond the limit cannot be fingers on a touchpad anyway.
            if (++visited > MaxContactSlots)
            {
                d.SlotsBeyondLimit++;
                break;
            }

            var y = d.Axes.First(a => a.Usage == 0x31 && a.Link == x.Link && a.ReportId == x.ReportId);
            uint n = (uint)buttons.Length;
            if (HidP_GetUsages(0, 13, x.Link, buttons, ref n, d.Descriptor, report, (uint)report.Length) != Success)
            {
                d.SlotUsagesFailed++;
                continue;
            }

            var vx = Value(d, report, 1, x.Link, 0x30);
            var vy = Value(d, report, 1, y.Link, 0x31);
            var id = Value(d, report, 13, x.Link, 0x51);
            if (!vx.HasValue || !vy.HasValue || !id.HasValue)
            {
                // A short buffer or a link that does not match the layout: skip this contact, keep the rest.
                d.SlotValueMissing++;
                continue;
            }
            bool confidence = d.Fields.Any(f => f.Report == effectiveReportId && f.Link == x.Link && f.Page == 13 && f.Usage == 0x47 && f.Button);
            bool active = buttons.Take((int)n).Contains((ushort)0x42) && (!confidence || buttons.Take((int)n).Contains((ushort)0x47));
            var normalizedX = NormalizeAxis(vx.Value, x);
            var normalizedY = NormalizeAxis(vy.Value, y);

            if (active)
            {
                // Only a contact that is in range is worth reporting as "the newest sample": untouched links
                // keep stale values.
                d.LastRawX = vx;
                d.LastRawY = vy;
                d.LastNormalizedX = normalizedX;
                d.LastNormalizedY = normalizedY;
                d.LastAxisMinX = x.Min;
                d.LastAxisMaxX = x.Max;
            }
            contacts.Add((new(id.Value, normalizedX, normalizedY, vx.Value, vy.Value), active));
        }

        d.FramesDecoded++;
        if (contacts.Count == 0)
        {
            // Every slot in this report was unusable (short buffer, layout mismatch, missing values). Saying
            // "no contact" here would look exactly like a finger lift and release the pen mid-stroke.
            d.NoContactsDecoded++;
            return null;
        }

        return d.Frames.Push(count.Value, scan, contacts);
    }
}