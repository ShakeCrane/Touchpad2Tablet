using System.Collections.Generic;

namespace AsusTouchpad;

/// <summary>How a raw report should be matched against the descriptor's contact slots.</summary>
public enum SlotMatch
{
    /// <summary>The first byte is the report id and slots for it exist.</summary>
    Direct,

    /// <summary>Nothing matched, but the descriptor declares one id: the buffer has no id byte, so prepend one.</summary>
    Prepend,

    /// <summary>Nothing matched and there is no single id to assume. The report cannot be decoded.</summary>
    None
}

/// <summary>
/// The decision "which contact slots does this raw report belong to", lifted out of the decoder.
///
/// It used to sit inside a method that also calls native HID routines, so the only way to check it was to plug in a
/// real touchpad. The rules themselves are small and are exactly where vendor differences showed up: a composite
/// device that also exposes a mouse declares several report ids, and requiring exactly one used to disable the
/// fallback on precisely those devices.
/// </summary>
public static class SlotSelector
{
    public static (SlotMatch Kind, byte ReportId) Decide(IReadOnlyList<byte> slotReportIds, byte? firstByte)
    {
        if (slotReportIds.Count == 0)
            return (SlotMatch.None, (byte)0);

        if (firstByte is { } id)
        {
            foreach (var candidate in slotReportIds)
            {
                if (candidate == id)
                    return (SlotMatch.Direct, candidate);
            }
        }

        // No slot carries this id. If the descriptor declares exactly one, the buffer most likely omits the id byte.
        var distinct = new HashSet<byte>(slotReportIds);
        return distinct.Count == 1
            ? (SlotMatch.Prepend, slotReportIds[0])
            : (SlotMatch.None, (byte)0);
    }
}
