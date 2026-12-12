using System.Collections.Generic;
using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The first screen, the diagnostics list and the report all describe the same run. Two of them disagreed three
/// times already (backend, foreground, whitelist), each time because one of them guessed instead of reading the same
/// fact. This walks a matrix of states and fails when two surfaces contradict each other.
/// </summary>
public class CrossSurfaceConsistencyTests
{
    private sealed record State(
        string Name,
        bool DriverMissing,
        bool BackendIsTablet,
        bool DeviceSelected,
        bool EnumerationRan,
        bool Capturing,
        string? Foreground,
        bool ForegroundMatches,
        bool OutputConnected);

    private static readonly State[] States =
    {
        new("fresh install, no driver", true, true, true, true, false, null, false, false),
        new("virtual pen, idle", false, false, true, true, false, null, false, true),
        new("capturing, whitelisted game", false, true, true, true, true, "osu!.exe", true, true),
        new("whitelisted but not capturing", false, true, true, true, false, "osu!.exe", true, true),
        new("unlisted program in front", false, false, true, true, false, "somegame.exe", false, true),
        new("no touchpad at all", false, true, false, true, false, null, false, false),
        new("before enumeration", false, true, false, false, false, null, false, false)
    };

    private static DiagnosticFacts Facts(State state) => new()
    {
        EnumerationRan = state.EnumerationRan,
        DevicesAccepted = state.DeviceSelected ? 1 : 0,
        ActivationMode = "Whitelist",
        OutputBackend = state.BackendIsTablet ? "tablet" : "vmulti",
        Capturing = state.Capturing,
        ServiceActive = state.Capturing,
        OutputConnected = state.OutputConnected,
        UsbIpClientFound = !state.DriverMissing,
        ForegroundApplication = state.Foreground,
        ForegroundMatchesRules = state.ForegroundMatches
    };

    private static FirstStepAdvice Advice(State state) => FirstStep.Choose(
        state.DriverMissing, state.BackendIsTablet, state.DeviceSelected, state.EnumerationRan,
        state.Capturing, state.Foreground, tipDownOnContact: false,
        foregroundMatchesRules: state.ForegroundMatches);

    [Fact]
    public void NoSurfaceClaimsCaptureWhileAnotherSaysItIsIdle()
    {
        foreach (var state in States)
        {
            var advice = Advice(state);
            var findings = DiagnosticAnalyzer.Analyze(Facts(state));

            var adviceSaysWorking = advice.Sentence.Contains("已经在输出");
            var verdictSaysIdle = findings.Any(f =>
                f.Code is "not-activated" or "no-raw-reports" && f.Severity != DiagnosticAnalyzer.Info);

            Assert.False(adviceSaysWorking && verdictSaysIdle,
                $"[{state.Name}] the first screen says it is working while the diagnostics list says it is idle");
        }
    }

    [Fact]
    public void TheWhitelistIsNeverDescribedTwoDifferentWays()
    {
        foreach (var state in States.Where(s => s.Foreground is not null))
        {
            var advice = Advice(state);
            var findings = DiagnosticAnalyzer.Analyze(Facts(state));

            var adviceUnlisted = advice.Sentence.Contains("不在白名单里");
            var verdictUnlisted = findings.Any(f => f.Code == "not-activated" && f.Message.Contains("不在白名单里"));

            Assert.Equal(adviceUnlisted, verdictUnlisted);
        }
    }

    [Fact]
    public void ADriverProblemIsNeverDescribedAsSomethingElse()
    {
        foreach (var state in States.Where(s => s.DriverMissing && s.BackendIsTablet))
        {
            var advice = Advice(state);
            var findings = DiagnosticAnalyzer.Analyze(Facts(state));

            Assert.True(advice.Blocking, $"[{state.Name}] a missing driver should block");
            Assert.Contains(findings, f => f.Code == "driver-missing" && f.Severity == DiagnosticAnalyzer.High);
        }
    }

    [Fact]
    public void EveryStateSaysSomethingUseful()
    {
        foreach (var state in States)
        {
            var advice = Advice(state);

            Assert.False(string.IsNullOrWhiteSpace(advice.Sentence), $"[{state.Name}] the first screen is silent");
            Assert.DoesNotContain("；；", advice.Sentence);
        }
    }
}
