using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Windows;
using AsusTouchpad;
using Touchpad2Tablet.Core.Diagnostics;
using Touchpad2Tablet.Core.Input;
using Touchpad2Tablet.Core.Settings;
using Touchpad2Tablet.VirtualTablet;
using System.Runtime.InteropServices;

namespace Touchpad2Tablet.App;

/// <summary>
/// Everything the diagnostic report is made of, kept out of the window so the data shapes and the serialiser can
/// be read (and reasoned about) without scrolling through UI code.
/// </summary>
/// <summary>
/// One published point with both ends of the chain. Copied under the session sample lock, so a reader
/// can never see the raw value of one frame next to the mapped value of another. Units are in the names:
/// <c>U16</c> is the 0..65535 normalised range, <c>01</c> the 0..1 fraction the backends take.
/// </summary>
internal readonly record struct PublishedSample(
    ushort NormalizedU16X, ushort NormalizedU16Y,
    uint RawUsageX, uint RawUsageY,
    double Mapped01X, double Mapped01Y,
    double Published01X, double Published01Y,
    string Backend, bool Tip, int SessionGeneration, string? DevicePath, DateTimeOffset AtUtc);

/// <summary>Snapshot of the raw-input registration attempt, taken by the caller.</summary>
internal readonly record struct RegistrationSnapshot(bool Attempted, bool Succeeded, int Win32Error)
{
    public static RegistrationSnapshot FromReceiver() =>
        new(TouchpadReceiver.LastRegistration.Attempted,
            TouchpadReceiver.LastRegistration.Succeeded,
            TouchpadReceiver.LastRegistration.Win32Error);
}

/// <summary>Snapshot of the HID enumeration that produced the device list.</summary>
internal sealed record DiscoverySnapshot(
    long RawDevices,
    long NonHidDevices,
    long HidDevices,
    long Accepted,
    DateTimeOffset? DiscoveredAtUtc,
    long RejectedNotListed,
    IReadOnlyList<string> Rejected)
{
    public static DiscoverySnapshot Capture()
    {
        lock (TouchpadDiscovery.Rejected)
            return new(
                TouchpadDiscovery.RawDevices,
                TouchpadDiscovery.NonHidDevices,
                TouchpadDiscovery.HidDevices,
                TouchpadDiscovery.Accepted,
                TouchpadDiscovery.DiscoveredAtUtc,
                TouchpadDiscovery.RejectedNotListed,
                TouchpadDiscovery.Rejected.Select(r => r.Reason).ToArray());
    }
}

/// <summary>Result of the user-invoked observation window, carried into the report.</summary>
internal sealed record DiagnosticDiagnoseSample(
    DateTimeOffset AtUtc,
    string Severity,
    string Code,
    string Message,
    long Frames,
    long WithContact,
    long EmptyFrames,
    long SingleFrames,
    long MultiFrames,
    int? ReportLength);

/// <summary>Live state at the moment the report was produced, so it can explain "it does nothing".</summary>
internal sealed record DiagnosticRuntime(
    bool Capturing,
    string OutputBackend,
    string VirtualTabletState,
    string SelectedDeviceName,
    int DeviceCount,
    long Frames,

    /// <summary>Session frames that carried no contact at all; "never in contact" is a claim about these.</summary>
    long FramesWithNoContacts,

    /// <summary>How long the session has run, which is the evidence behind any "nothing arrives" claim.</summary>
    double CaptureSeconds,

    /// <summary>Whether the active backend has a live output; false while capturing means no pen can move.</summary>
    bool OutputConnected,

    /// <summary>The program in the foreground when the report was taken; null when it was this app.</summary>
    string? ForegroundApplication,

    /// <summary>How many displays the output has to span; the page warns above one.</summary>
    int MonitorCount,

    /// <summary>The touchpad reported its own removal and is being re-acquired.</summary>
    bool DeviceRemoved,

    /// <summary>False when another program owns the emergency hotkey.</summary>
    bool HotkeyAvailable,
    long SingleFrames,
    long MultiFrames,
    long PenWrites,
    long GateSuppressed,
    long GatePassed,
    long GatePromoted,
    string GateState,
    string? LastInputError,
    DateTimeOffset? CaptureStartedAtUtc,
    string? ReceiverStartupError,
    bool ServiceActive,
    bool TestListening,
    bool EmergencyPaused,
    bool ReceiverAlive,
    PublishedSample? Published,
    int SessionGeneration,
    /// <summary>The backend actually in use; differs from the configured one during a temporary fallback.</summary>
    string EffectiveBackend,
    bool GateAvailable,
    long GateAwayFromPen,
    long GatePromotedButtons,
    long GateAtPen,
    double ActivationLatencyMs,
    double DeactivationLatencyMs,
    double ProcessCpuMs,
    double SessionCpuMs,
    int ThreadCount,
    int HandleCount,
    double WorkingSetMb,
    double PrivateMb)
{
    /// <summary>Longest gap between two pen writes this session, in milliseconds.</summary>
    public long LongestPenGapMs { get; init; }

    /// <summary>Pen writes slower than the threshold this session.</summary>
    public long SlowPenWrites { get; init; }
}
