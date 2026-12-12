using System;
using Touchpad2Tablet.Core.Diagnostics;

namespace Touchpad2Tablet.App;

/// <summary>
/// Everything the report needs to know about this moment, gathered once by the window.
///
/// The mapping from a live session to the report block used to sit inside the click handler, where two pieces of
/// arithmetic (session seconds, session CPU) could only be checked by generating a report and reading it.
/// </summary>
internal sealed record RuntimeSnapshot
{
    public bool Capturing { get; init; }
    public string OutputBackend { get; init; } = "tablet";
    public bool TabletRunning { get; init; }
    public string SelectedDeviceName { get; init; } = "none";
    public int DeviceCount { get; init; }
    public bool VMultiConnected { get; init; }
    public bool HotkeyAvailable { get; init; } = true;
    public string? ForegroundApplication { get; init; }
    public int MonitorCount { get; init; }
    public bool DeviceRemoved { get; init; }

    public long Frames { get; init; }
    public long FramesWithNoContacts { get; init; }
    public long SingleFrames { get; init; }
    public long MultiFrames { get; init; }
    public long PenWrites { get; init; }

    public long GateSuppressed { get; init; } = -1;
    public long GatePassed { get; init; } = -1;
    public long GatePromoted { get; init; } = -1;
    public bool GateInstalled { get; init; }

    public string? LastInputError { get; init; }
    public DateTimeOffset? CaptureStartedAtUtc { get; init; }
    public string? ReceiverStartupError { get; init; }
    public bool ServiceActive { get; init; }
    public bool TestListening { get; init; }
    public bool EmergencyPaused { get; init; }
    public bool ReceiverAlive { get; init; }

    public double ActivationLatencyMs { get; init; }
    public double DeactivationLatencyMs { get; init; }
    public int SessionGeneration { get; init; }
    public string EffectiveBackend { get; init; } = "";

    public long LongestPenGapMs { get; init; }
    public long SlowPenWrites { get; init; }

    /// <summary>Process numbers, read once by the caller so the report describes one instant.</summary>
    public double ProcessCpuMs { get; init; }
    public double? SessionStartCpuMs { get; init; }
    public int ThreadCount { get; init; }
    public int HandleCount { get; init; }
    public double WorkingSetMb { get; init; }
    public double PrivateMb { get; init; }
    public DateTimeOffset NowUtc { get; init; } = DateTimeOffset.UtcNow;
}

internal static class ReportRuntimeFactory
{
    public static DiagnosticRuntime Build(RuntimeSnapshot snapshot, PublishedSample? published)
    {
        // The arithmetic lives in SessionTiming so both "no session yet" answers are covered by tests.
        var sessionCpu = SessionTiming.SessionCpuMs(snapshot.ProcessCpuMs, snapshot.SessionStartCpuMs);
        var captureSeconds = SessionTiming.CaptureSeconds(snapshot.NowUtc, snapshot.CaptureStartedAtUtc);

        return new DiagnosticRuntime(
            Capturing: snapshot.ReceiverAlive,
            OutputBackend: snapshot.OutputBackend,
            VirtualTabletState: snapshot.TabletRunning ? "running" : "not mounted",
            SelectedDeviceName: snapshot.SelectedDeviceName,
            DeviceCount: snapshot.DeviceCount,
            OutputConnected: snapshot.VMultiConnected || snapshot.TabletRunning,
            HotkeyAvailable: snapshot.HotkeyAvailable,
            ForegroundApplication: snapshot.ForegroundApplication,
            MonitorCount: snapshot.MonitorCount,
            DeviceRemoved: snapshot.DeviceRemoved,
            Frames: snapshot.Frames,
            FramesWithNoContacts: snapshot.FramesWithNoContacts,
            CaptureSeconds: captureSeconds,
            SingleFrames: snapshot.SingleFrames,
            MultiFrames: snapshot.MultiFrames,
            PenWrites: snapshot.PenWrites,
            GateSuppressed: snapshot.GateSuppressed,
            GatePassed: snapshot.GatePassed,
            GatePromoted: snapshot.GatePromoted,
            GateState: snapshot.GateInstalled ? "installed" : "not installed",
            LastInputError: snapshot.LastInputError,
            CaptureStartedAtUtc: snapshot.CaptureStartedAtUtc,
            ReceiverStartupError: snapshot.ReceiverStartupError,
            ServiceActive: snapshot.ServiceActive,
            TestListening: snapshot.TestListening,
            EmergencyPaused: snapshot.EmergencyPaused,
            ReceiverAlive: snapshot.ReceiverAlive,
            Published: published,
            SessionGeneration: snapshot.SessionGeneration,
            EffectiveBackend: snapshot.EffectiveBackend,
            GateAvailable: snapshot.GateInstalled,
            GateAwayFromPen: snapshot.GateInstalled ? snapshot.GateSuppressed : -1,
            GatePromotedButtons: snapshot.GateInstalled ? snapshot.GatePromoted : -1,
            GateAtPen: snapshot.GateInstalled ? snapshot.GatePassed : -1,
            ActivationLatencyMs: snapshot.ActivationLatencyMs,
            DeactivationLatencyMs: snapshot.DeactivationLatencyMs,
            ProcessCpuMs: snapshot.ProcessCpuMs,
            SessionCpuMs: sessionCpu,
            ThreadCount: snapshot.ThreadCount,
            HandleCount: snapshot.HandleCount,
            WorkingSetMb: snapshot.WorkingSetMb,
            PrivateMb: snapshot.PrivateMb)
        {
            LongestPenGapMs = snapshot.LongestPenGapMs,
            SlowPenWrites = snapshot.SlowPenWrites
        };
    }
}
