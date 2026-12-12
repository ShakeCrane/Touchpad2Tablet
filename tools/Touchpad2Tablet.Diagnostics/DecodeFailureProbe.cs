using System;
using System.Collections.Generic;
using System.Linq;
using AsusTouchpad;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Drives the real decoder with a report it cannot possibly decode, using the descriptor of a device that is
/// actually present. This is how "reports arrive but nothing decodes" (the decode-failed verdict) is proven to be
/// reachable without waiting for a misbehaving touchpad.
/// </summary>
internal static class DecodeFailureProbe
{
    public static int Run(string[] args)
    {
        var devices = TouchpadNative.Enumerate();
        if (devices.Count == 0)
        {
            Console.WriteLine("FAIL no touchpad found, so there is no descriptor to test against");
            return 1;
        }

        var device = devices[0];
        Console.WriteLine($"device: {device.Name} [{device.Vendor:X4}:{device.Product:X4}]");

        // Which counter moves depends on the device: a descriptor with a single report id takes the "no id byte"
        // path and fails later, so check the whole family instead of one counter.
        var countersBefore = new (string Name, Func<long> Read)[]
        {
            ("NoMatchingSlots", () => device.NoMatchingSlots),
            ("NoContactCountValue", () => device.NoContactCountValue),
            ("SlotValueMissing", () => device.SlotValueMissing),
            ("MissingValues", () => device.MissingValues),
            ("NoContactsDecoded", () => device.NoContactsDecoded)
        }.Select(c => (c.Name, Before: c.Read())).ToList();

        var decodedBefore = device.FramesDecoded;

        // A report id that the descriptor does not declare cannot match any slot collection.
        var bogus = new byte[8];
        bogus[0] = 0xEE;

        var frame = TouchpadNative.Decode(device, bogus);

        Console.WriteLine($"decode(bogus id 0xEE)      = {(frame is null ? "null" : "a frame")}");

        var moved = new List<string>();
        foreach (var (name, before) in countersBefore)
        {
            var now = name switch
            {
                "NoMatchingSlots" => device.NoMatchingSlots,
                "NoContactCountValue" => device.NoContactCountValue,
                "SlotValueMissing" => device.SlotValueMissing,
                "MissingValues" => device.MissingValues,
                _ => device.NoContactsDecoded
            };
            if (now != before) moved.Add($"{name} {before} -> {now}");
        }

        Console.WriteLine(moved.Count > 0
            ? "counters that moved: " + string.Join("; ", moved)
            : "counters that moved: none");
        Console.WriteLine($"FramesDecoded    {decodedBefore} -> {device.FramesDecoded}");

        var refused = frame is null;
        var counted = moved.Count > 0;
        var notDecoded = device.FramesDecoded == decodedBefore;

        Console.WriteLine(refused && counted && notDecoded
            ? "PASS an undecodable report is refused, counted as a failure, and not counted as a decoded frame"
            : $"FAIL refused={refused} counted={counted} not-decoded={notDecoded}");

        return refused && counted && notDecoded ? 0 : 1;
    }
}
