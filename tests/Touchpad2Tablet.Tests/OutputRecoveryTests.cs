using Touchpad2Tablet.Core.Diagnostics;
using Touchpad2Tablet.Core.Input;
using Xunit;

namespace Touchpad2Tablet.Tests;

public sealed class OutputRecoveryTests
{
    [Theory]
    [InlineData(true, true, true, true, true, false, RecoveryStep.Wait)]
    [InlineData(false, false, true, true, true, false, RecoveryStep.Wait)]
    [InlineData(true, false, true, true, true, true, RecoveryStep.Wait)]
    [InlineData(true, false, true, true, true, false, RecoveryStep.RetryTablet)]
    [InlineData(true, false, true, false, true, false, RecoveryStep.ProbePen)]
    [InlineData(true, false, false, true, true, false, RecoveryStep.ProbePen)]
    [InlineData(true, false, false, true, false, false, RecoveryStep.Wait)]
    public void RecoveryRespectsWorkingOutputPauseAndTests(bool active, bool connected, bool tablet,
        bool tabletDue, bool penDue, bool diagnosing, RecoveryStep expected)
        => Assert.Equal(expected, OutputRecovery.Choose(active, connected, tablet, tabletDue, penDue, diagnosing));

    [Theory]
    [InlineData(OutputFault.None, false)]
    [InlineData(OutputFault.TabletDetached, true)]
    [InlineData(OutputFault.TabletAttach, true)]
    [InlineData(OutputFault.PenWrite, true)]
    [InlineData(OutputFault.PenOpen, true)]
    [InlineData((OutputFault)99, false)]
    public void ShareOnlyKnownFailureStages(OutputFault stage, bool expected)
    {
        var facts = new DiagnosticFacts { OutputFailure = stage, EffectiveBackend = "vmulti",
            LastInputError = "PRIVATE", ReceiverStartupError = "PRIVATE" };
        var code = IssueDraft.Diagnosis(facts);
        var draft = Uri.UnescapeDataString(IssueDraft.Build(new Version(1, 21), 26100, null, null,
            facts, false, false, code));
        Assert.Equal(expected, draft.Contains("lastOutputFault="));
        if (expected) Assert.Contains("lastOutputFault=" + stage, draft);
        if (stage == OutputFault.PenOpen) Assert.Equal("pen-open", code);
        if (stage == OutputFault.PenWrite) Assert.Equal("pen-write", code);
        Assert.DoesNotContain("PRIVATE", draft);
    }
}
