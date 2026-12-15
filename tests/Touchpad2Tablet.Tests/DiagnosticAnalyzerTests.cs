using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The verdict is the first thing a reader sees in a report, so a wrong rule is worse than no rule: it sends
/// someone hunting for the wrong problem. These tests pin the cases that actually happen in the field.
/// </summary>
public class DiagnosticAnalyzerTests
{
    private static DiagnosticFacts Healthy() => new()
    {
        RegistrationAttempted = true,
        RegistrationSucceeded = true,
        Capturing = true,
        ServiceActive = true,
        DevicesAccepted = 1,
        EnumerationRan = true,
        OutputConnected = true,
        OutputBackend = "tablet",
        VirtualTabletRunning = true,
        UsbIpClientFound = true,
        RawReports = 100,
        FramesDecoded = 100,
        FramesWithNoContacts = 60,
        PenWrites = 40,
        GateAvailable = true
    };

    [Fact]
    public void AWorkingSetupIsReportedAsHealthy()
    {
        var findings = DiagnosticAnalyzer.Analyze(Healthy());

        Assert.Single(findings);
        Assert.Equal("healthy", findings[0].Code);
    }

    [Fact]
    public void ARegistrationFailureIsTheFirstThingSaid()
    {
        var facts = Healthy() with { RegistrationSucceeded = false, RegistrationWin32Error = 87, RawReports = 0 };

        var findings = DiagnosticAnalyzer.Analyze(facts);

        Assert.Equal("raw-input-registration-failed", findings[0].Code);
        Assert.Contains("87", findings[0].Message);
    }

    [Fact]
    public void ReportsThatBelongToAnotherHandleAreNamed()
    {
        var facts = Healthy() with
        {
            TestListening = true, RawReports = 0, HandleMismatchDrops = 42, FramesDecoded = 0, CaptureSeconds = 60
        };

        var findings = DiagnosticAnalyzer.Analyze(facts);

        var finding = Assert.Single(findings, f => f.Code == "no-raw-reports");
        Assert.Contains("42", finding.Message);
    }

    [Fact]
    public void ADecodeFailureNamesTheBranchThatStoppedIt()
    {
        var facts = Healthy() with { RawReports = 500, FramesDecoded = 0, NoContactCountValue = 500, PenWrites = 0 };

        var findings = DiagnosticAnalyzer.Analyze(facts);

        var finding = Assert.Single(findings, f => f.Code == "decode-failed");
        Assert.Contains("接触计数", finding.Message);
    }

    [Fact]
    public void FramesThatNeverHoldAContactPointAtTheTipSwitchOrConfidenceBit()
    {
        var facts = Healthy() with
        {
            TestListening = true,
            FramesWithNoContacts = 100,
            PenWrites = 0,
            HasConfidenceField = true,
            CaptureSeconds = 60
        };

        var findings = DiagnosticAnalyzer.Analyze(facts);

        var finding = Assert.Single(findings, f => f.Code == "never-in-contact");
        Assert.Contains("Confidence", finding.Message);
    }

    [Fact]
    public void AutoStartThatDidNotActivateIsNotReportedAsHealthy()
    {
        var facts = Healthy() with { Capturing = false, ServiceActive = false, RawReports = 0, FramesDecoded = 0 };

        var findings = DiagnosticAnalyzer.Analyze(facts);

        Assert.Contains(findings, f => f.Code == "not-activated");
    }

    [Fact]
    public void AVirtualPenBackendIsFlaggedBecauseItCannotFeedTheTabletPage()
    {
        var findings = DiagnosticAnalyzer.Analyze(Healthy() with { OutputBackend = "vmulti", VirtualTabletRunning = false });

        Assert.Contains(findings, f => f.Code == "vmulti-backend");
    }

    [Fact]
    public void ABackendThatIsSelectedButNotMountedIsAMedium()
    {
        var findings = DiagnosticAnalyzer.Analyze(Healthy() with { VirtualTabletRunning = false });

        var finding = Assert.Single(findings, f => f.Code == "tablet-not-mounted");
        Assert.Equal(DiagnosticAnalyzer.Medium, finding.Severity);
    }

    [Fact]
    public void AnIdleTabletBackendIsNotAFault()
    {
        // The virtual tablet is only attached while a session runs, so "not mounted" at rest is the normal
        // state - reporting it made every tablet-backed setup look broken whenever no game was open.
        var findings = DiagnosticAnalyzer.Analyze(Healthy() with
        {
            Capturing = false,
            ServiceActive = false,
            VirtualTabletRunning = false,
            RawReports = 0,
            FramesDecoded = 0,
            PenWrites = 0
        });

        Assert.DoesNotContain(findings, f => f.Code == "tablet-not-mounted");
    }

    [Fact]
    public void ATouchTestNeverClaimsTheTabletIsMissing()
    {
        // Test mode is listen-only by design: no backend is opened, so nothing is mounted. Reporting that made
        // the screen right after "start touch test" accuse the setup, with a button that rewrites the backend.
        var findings = DiagnosticAnalyzer.Analyze(Healthy() with
        {
            TestListening = true,
            ServiceActive = false,
            VirtualTabletRunning = false
        });

        Assert.DoesNotContain(findings, f => f.Code == "tablet-not-mounted");
    }

    [Fact]
    public void ARescanIsNotOfferedWhileItWouldKillTheRunningSession()
    {
        // The "nothing arrives" verdict only exists during a touch test, which is exactly when a rescan would
        // kill a running session - so it must offer the report instead.
        var capturing = DiagnosticAnalyzer.Analyze(Healthy() with
        {
            TestListening = true, RawReports = 0, FramesDecoded = 0, CaptureSeconds = 60
        });
        Assert.Equal(Actions.OpenReport, Assert.Single(capturing, f => f.Code == "no-raw-reports").Action);

        var idle = DiagnosticAnalyzer.Analyze(Healthy() with
        {
            Capturing = false,
            ServiceActive = false,
            DevicesAccepted = 0,
            EnumerationRan = true,
            OutputConnected = true,
            DevicesRejected = 3,
            RawReports = 0,
            FramesDecoded = 0
        });
        Assert.Equal(Actions.RescanDevices, Assert.Single(idle, f => f.Code == "no-touchpad").Action);
    }

    [Fact]
    public void PausingAndIdlingAreReportedOnceNotTwice()
    {
        // Emergency pause is the reason nothing works; "not activated" would be a second, misleading cause.
        var findings = DiagnosticAnalyzer.Analyze(Healthy() with
        {
            Capturing = false,
            ServiceActive = false,
            EmergencyPaused = true,
            RawReports = 0,
            FramesDecoded = 0,
            PenWrites = 0
        });

        // Idle: the pause is not the reason, and it must not hide the real one.
        Assert.DoesNotContain(findings, f => f.Code == "emergency-paused");
        Assert.Contains(findings, f => f.Code == "not-activated");

        var pausedWhileCapturing = DiagnosticAnalyzer.Analyze(Healthy() with { EmergencyPaused = true });
        Assert.Contains(pausedWhileCapturing, f => f.Code == "emergency-paused");
    }

    [Fact]
    public void AMissingMouseFilterMattersOnlyWhileProducingPenInput()
    {
        Assert.Contains(DiagnosticAnalyzer.Analyze(Healthy() with { GateAvailable = false }),
            f => f.Code == "no-mouse-filter");

        // Not capturing, or a listen-only test, or the virtual pen backend: nothing to filter.
        Assert.DoesNotContain(DiagnosticAnalyzer.Analyze(Healthy() with { GateAvailable = false, Capturing = false }),
            f => f.Code == "no-mouse-filter");
        Assert.DoesNotContain(DiagnosticAnalyzer.Analyze(Healthy() with { GateAvailable = false, TestListening = true }),
            f => f.Code == "no-mouse-filter");
        Assert.DoesNotContain(DiagnosticAnalyzer.Analyze(Healthy() with { GateAvailable = false, OutputBackend = "vmulti" }),
            f => f.Code == "no-mouse-filter");
    }

    [Fact]
    public void NoTouchpadIsNamedTogetherWithTheFirstRejectionReason()
    {
        var facts = Healthy() with
        {
            DevicesAccepted = 0,
            EnumerationRan = true,
            OutputConnected = true,
            DevicesRejected = 21,
            FirstRejectionReason = "usage page/usage is not 0x0D/0x05",
            Capturing = false,
            RawReports = 0
        };

        var findings = DiagnosticAnalyzer.Analyze(facts);

        var finding = Assert.Single(findings, f => f.Code == "no-touchpad");
        Assert.Contains("0x0D/0x05", finding.Message);
        Assert.Contains("21", finding.Message);
    }

    [Fact]
    public void AnIdleSessionWithOnlyEmptyFramesIsNotAFaultYet()
    {
        // A touchpad emits empty frames while nobody is touching it; four seconds of that is not evidence.
        var findings = DiagnosticAnalyzer.Analyze(Healthy() with
        {
            TestListening = true, FramesWithNoContacts = 8, PenWrites = 0, CaptureSeconds = 4
        });

        Assert.DoesNotContain(findings, f => f.Code == "never-in-contact");
    }

    [Fact]
    public void SuppressionsThatDoNotAddUpAreReported()
    {
        // away + promoted < suppressed means something was dropped without a documented reason.
        var facts = Healthy() with
        {
            GateAvailable = true,
            GateSuppressed = 100,
            GateAwayFromPen = 90,
            GatePromotedButtons = 2
        };

        var finding = Assert.Single(DiagnosticAnalyzer.Analyze(facts), f => f.Code == "gate-unexplained");
        Assert.Contains("8", finding.Message);
    }

    [Fact]
    public void SuppressionsThatAddUpAreQuiet()
    {
        var facts = Healthy() with
        {
            GateAvailable = true,
            GateSuppressed = 100,
            GateAwayFromPen = 98,
            GatePromotedButtons = 2
        };

        Assert.DoesNotContain(DiagnosticAnalyzer.Analyze(facts), f => f.Code == "gate-unexplained");
    }

    [Fact]
    public void ABackendInUseThatDiffersFromTheProfileIsCalledOut()
    {
        var fallback = DiagnosticAnalyzer.Analyze(Healthy() with
        {
            OutputBackend = "tablet",
            EffectiveBackend = "vmulti"
        });
        Assert.Contains(fallback, f => f.Code == "backend-fallback");

        // Same backend: nothing to say.
        var matching = DiagnosticAnalyzer.Analyze(Healthy() with
        {
            OutputBackend = "tablet",
            EffectiveBackend = "tablet"
        });
        Assert.DoesNotContain(matching, f => f.Code == "backend-fallback");

        // Not reported at all (older producer): stay quiet rather than guess.
        var unknown = DiagnosticAnalyzer.Analyze(Healthy() with { OutputBackend = "tablet" });
        Assert.DoesNotContain(unknown, f => f.Code == "backend-fallback");
    }

    /// <summary>
    /// The state space a user can actually put the app in: four activation modes, two backends, filter on or off.
    /// Only "always on" (or a matching foreground) starts a session, so that is what the facts model; the point of
    /// this test is that no combination produces a verdict about a fault that the user's own choice created.
    /// </summary>
    [Theory]
    // activation mode, backend, filter enabled
    [InlineData("AlwaysOff", "tablet", true)]
    [InlineData("AlwaysOff", "vmulti", true)]
    [InlineData("Whitelist", "tablet", true)]
    [InlineData("Whitelist", "vmulti", false)]
    [InlineData("Blacklist", "tablet", false)]
    [InlineData("Blacklist", "vmulti", true)]
    [InlineData("AlwaysOn", "tablet", true)]
    [InlineData("AlwaysOn", "tablet", false)]
    [InlineData("AlwaysOn", "vmulti", true)]
    [InlineData("AlwaysOn", "vmulti", false)]
    public void NoCombinationAccusesTheUserOfTheirOwnSettings(string mode, string backend, bool filterEnabled)
    {
        var active = mode == "AlwaysOn";
        var tablet = backend == "tablet";

        var facts = Healthy() with
        {
            ActivationMode = mode,
            ServiceActive = active,
            Capturing = active,
            OutputBackend = backend,
            EffectiveBackend = backend,
            VirtualTabletRunning = tablet && active,
            // The gate is installed whenever a session runs, regardless of the filter checkbox.
            GateAvailable = tablet && active,
            GateSuppressed = tablet && active ? (filterEnabled ? 10 : 0) : -1,
            GateAwayFromPen = tablet && active ? (filterEnabled ? 10 : 0) : -1,
            GatePromotedButtons = tablet && active ? 0 : -1,
            GateAtPen = tablet && active ? 3 : -1
        };

        var findings = DiagnosticAnalyzer.Analyze(facts);

        // "Always off" is an explicit choice: the first page must stay quiet about it.
        if (mode == "AlwaysOff")
        {
            Assert.DoesNotContain(findings, f => f.Severity != DiagnosticAnalyzer.Info);
            Assert.DoesNotContain(findings, f => f.Code == "not-activated" && f.Severity == DiagnosticAnalyzer.Medium);
        }

        // Whitelist/blacklist with no match may say "not activated", but must not broaden that into other faults.
        if (!active)
            Assert.DoesNotContain(findings, f => f.Code is "no-mouse-filter" or "tablet-not-mounted");

        // A running session must never be described as "not activated", and a live filter must never be
        // reported as missing.
        if (active)
        {
            Assert.DoesNotContain(findings, f => f.Code == "not-activated");
            Assert.DoesNotContain(findings, f => f.Code == "no-mouse-filter");
            Assert.DoesNotContain(findings, f => f.Code == "backend-fallback");
        }

        // Whatever the combination, the first page must be backed by a reported finding.
        var top = DiagnosticAnalyzer.TopForHint(findings);
        if (top is not null)
            Assert.Contains(findings, f => f.Code == top.Code);
    }

    /// <summary>
    /// A listen-only test session is a different state again: no output backend, no mouse filter, no virtual
    /// device. None of the "something is missing" rules may fire in it - that mistake has been fixed twice, so it
    /// is pinned here.
    /// </summary>
    [Theory]
    // backend, seconds the session ran, frames seen, frames carrying a contact
    [InlineData("tablet", 5, 0, 0)]
    [InlineData("tablet", 20, 300, 0)]
    [InlineData("tablet", 20, 300, 120)]
    [InlineData("vmulti", 5, 0, 0)]
    [InlineData("vmulti", 20, 0, 0)]
    [InlineData("vmulti", 20, 200, 80)]
    public void AListenOnlySessionIsNeverBlamedForItsMissingOutput(
        string backend, double seconds, long frames, long withContact)
    {
        var facts = Healthy() with
        {
            ActivationMode = "Whitelist",
            ServiceActive = false,
            Capturing = true,
            TestListening = true,
            OutputBackend = backend,
            EffectiveBackend = backend,
            VirtualTabletRunning = false,
            GateAvailable = false,
            GateSuppressed = -1,
            GateAwayFromPen = -1,
            GatePromotedButtons = -1,
            GateAtPen = -1,
            RawReports = frames,
            FramesDecoded = frames,
            FramesWithNoContacts = frames - withContact,
            PenWrites = 0,
            CaptureSeconds = seconds
        };

        var findings = DiagnosticAnalyzer.Analyze(facts);

        // Nothing about output can be missing in a listen-only session.
        Assert.DoesNotContain(findings, f => f.Code == "no-mouse-filter");
        Assert.DoesNotContain(findings, f => f.Code == "tablet-not-mounted");
        Assert.DoesNotContain(findings, f => f.Code == "not-activated");

        // Silence only counts once the window is long enough.
        var silence = findings.FirstOrDefault(f => f.Code == "no-raw-reports");
        Assert.Equal(seconds >= 15 && frames == 0, silence is not null);

        // "Frames but never a contact" needs both enough time and every frame empty.
        var never = findings.FirstOrDefault(f => f.Code == "never-in-contact");
        Assert.Equal(seconds >= 15 && frames > 0 && withContact == 0, never is not null);
    }

    /// <summary>
    /// The emergency pause (Ctrl+Alt+F12) can be flipped in any state. It deserves a loud finding only when the
    /// user would otherwise believe input is being produced; in a listen-only session the pen is not being written
    /// anyway, and while nothing runs there is nothing to pause.
    /// </summary>
    [Theory]
    // paused, capturing, test session
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    public void TheEmergencyPauseOnlySpeaksUpWhenItChangesSomething(
        bool paused, bool capturing, bool testListening)
    {
        var facts = Healthy() with
        {
            ActivationMode = "AlwaysOn",
            EmergencyPaused = paused,
            Capturing = capturing,
            ServiceActive = capturing && !testListening,
            TestListening = testListening,
            // A listen-only session has no gate and no mounted device.
            GateAvailable = capturing && !testListening,
            GateSuppressed = capturing && !testListening ? 0 : -1,
            GateAwayFromPen = capturing && !testListening ? 0 : -1,
            GatePromotedButtons = capturing && !testListening ? 0 : -1,
            GateAtPen = capturing && !testListening ? 0 : -1,
            VirtualTabletRunning = capturing && !testListening
        };

        var findings = DiagnosticAnalyzer.Analyze(facts);
        var pause = findings.FirstOrDefault(f => f.Code == "emergency-paused");

        // Written as the rule *should* behave: a listen-only session writes no pen, nothing is being inhibited.
        var shouldSpeak = paused && capturing && !testListening;
        Assert.Equal(shouldSpeak, pause is not null);

        if (pause is not null)
        {
            Assert.Equal(DiagnosticAnalyzer.High, pause.Severity);
            Assert.Equal(Actions.ResumeInput, pause.Action);
        }
    }

    [Theory]
    [InlineData("info", "healthy")]
    [InlineData("medium", "attention")]
    [InlineData("high", "problem")]
    public void TheOverallStatusIsTheWorstThingInTheList(string severity, string expected)
    {
        var findings = new List<DiagnosticFinding>
        {
            new(DiagnosticAnalyzer.Info, "note-one", "m"),
            new(severity, "something", "m"),
            new(DiagnosticAnalyzer.Info, "note-two", "m")
        };

        Assert.Equal(expected, DiagnosticAnalyzer.OverallStatus(findings));
    }

    [Fact]
    public void AnEmptyListIsHealthyRatherThanUnknown()
    {
        Assert.Equal("healthy", DiagnosticAnalyzer.OverallStatus(Array.Empty<DiagnosticFinding>()));
    }

    [Fact]
    public void TheFirstPageLineIsAlwaysOneOfTheReportedFindings()
    {
        // The window shows TopForHint(...) and the report keeps the whole list, so the invariant a reader relies
        // on is: whatever the first page says, the same finding is in the report under the same code.
        var findings = DiagnosticAnalyzer.Analyze(Healthy() with
        {
            DevicesAccepted = 0,
            EnumerationRan = true,
            OutputConnected = true,
            DevicesRejected = 3,
            FirstRejectionReason = "usage page 0x0001/0x0002",
            Capturing = false
        });

        var top = DiagnosticAnalyzer.TopForHint(findings);
        Assert.NotNull(top);
        Assert.Contains(findings, f => f.Code == top!.Code && f.Message == top!.Message);
    }

    [Fact]
    public void InformationalFindingsNeverTakeOverTheFirstPage()
    {
        // A healthy setup still reports informational items (backend, counts); the first page must stay quiet.
        var findings = DiagnosticAnalyzer.Analyze(Healthy());
        Assert.Contains(findings, f => f.Severity == DiagnosticAnalyzer.Info);
        Assert.Null(DiagnosticAnalyzer.TopForHint(findings));
    }

    [Fact]
    public void TheFirstPagePrefersTheFirstSeriousFindingInReportOrder()
    {
        var findings = new List<DiagnosticFinding>
        {
            new(DiagnosticAnalyzer.Info, "info-one", "info"),
            new(DiagnosticAnalyzer.Medium, "medium-one", "medium"),
            new(DiagnosticAnalyzer.High, "high-one", "high")
        };

        var top = DiagnosticAnalyzer.TopForHint(findings);
        Assert.NotNull(top);
        Assert.Equal("medium-one", top!.Code);
    }

    [Fact]
    public void CountMismatchesAreInformationalRatherThanAFault()
    {
        var findings = DiagnosticAnalyzer.Analyze(Healthy() with { DeclaredCountMismatches = 900 });

        var finding = Assert.Single(findings, f => f.Code == "count-mismatch");
        Assert.Equal(DiagnosticAnalyzer.Info, finding.Severity);
    }

    [Fact]
    public void SilenceIsOnlyJudgedDuringATouchTest()
    {
        // Passive capture: the pad is untouched, so nothing arriving means nothing at all.
        var passive = DiagnosticAnalyzer.Analyze(Healthy() with
        {
            TestListening = false, RawReports = 0, FramesDecoded = 0, CaptureSeconds = 300
        });
        Assert.DoesNotContain(passive, f => f.Code == "no-raw-reports");

        // Just started: too early to say anything.
        var justStarted = DiagnosticAnalyzer.Analyze(Healthy() with
        {
            TestListening = true, RawReports = 0, FramesDecoded = 0, CaptureSeconds = 5
        });
        Assert.DoesNotContain(justStarted, f => f.Code == "no-raw-reports");

        // A test that ran a while with nothing: worth saying.
        var triedForAWhile = DiagnosticAnalyzer.Analyze(Healthy() with
        {
            TestListening = true, RawReports = 0, FramesDecoded = 0, CaptureSeconds = 45
        });
        Assert.Contains(triedForAWhile, f => f.Code == "no-raw-reports");
    }

    [Fact]
    public void ARecoverableProblemNamesTheFixTheWindowCanPerform()
    {
        // "not activated" is the most common complaint, and it is the one the window can fix itself.
        var findings = DiagnosticAnalyzer.Analyze(Healthy() with { Capturing = false, ServiceActive = false });

        var finding = Assert.Single(findings, f => f.Code == "not-activated");
        Assert.Equal(Actions.StartTouchTest, finding.Action);
    }

    [Fact]
    public void TheSwitchIsOfferedWithAndWithoutTheDriver()
    {
        var withDriver = DiagnosticAnalyzer.Analyze(Healthy() with { OutputBackend = "vmulti", VirtualTabletRunning = false });
        Assert.Equal(Actions.SwitchToTablet, Assert.Single(withDriver, f => f.Code == "vmulti-backend").Action);

        // Without the driver the same action starts the install flow, so it must still be offered.
        var withoutDriver = DiagnosticAnalyzer.Analyze(Healthy() with
        {
            OutputBackend = "vmulti",
            VirtualTabletRunning = false,
            UsbIpClientFound = false
        });
        Assert.Equal(Actions.SwitchToTablet, Assert.Single(withoutDriver, f => f.Code == "vmulti-backend").Action);
    }

    [Fact]
    public void ProblemsThatNeedEvidenceOfferTheReport()
    {
        // No blind fix exists for "reports arrive but no contact comes out", so the button must not pretend
        // one does: it opens the report where the counters are.
        var findings = DiagnosticAnalyzer.Analyze(Healthy() with
        {
            RawReports = 500,
            FramesDecoded = 0,
            NoMatchingSlots = 500,
            PenWrites = 0
        });

        Assert.Equal(Actions.OpenReport, Assert.Single(findings, f => f.Code == "decode-failed").Action);
    }

    [Fact]
    public void HighFindingsComeBeforeMediumAndInfo()
    {
        var facts = Healthy() with
        {
            RegistrationSucceeded = false,
            RegistrationWin32Error = 5,
            SampleStale = true,
            DeclaredCountMismatches = 10
        };

        var findings = DiagnosticAnalyzer.Analyze(facts);

        Assert.Equal(DiagnosticAnalyzer.High, findings[0].Severity);
        Assert.Equal(findings.Count - 1, findings.Select(f => f.Severity).ToList().LastIndexOf(DiagnosticAnalyzer.Info));
    }
}
