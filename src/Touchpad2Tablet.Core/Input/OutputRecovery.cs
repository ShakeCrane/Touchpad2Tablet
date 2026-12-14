namespace Touchpad2Tablet.Core.Input;

public enum OutputFault { None, TabletAttach, TabletDetached, PenOpen, PenWrite }
public enum RecoveryStep { Wait, ProbePen, RetryTablet }

/// <summary>Retry only when the active receiver has no working output. Never tear down a usable fallback.</summary>
public static class OutputRecovery
{
    public static RecoveryStep Choose(bool canPublish, bool connected, bool tabletPreferred,
        bool tabletDue, bool penDue, bool diagnosing)
    {
        if (!canPublish || connected || diagnosing) return RecoveryStep.Wait;
        if (tabletPreferred && tabletDue) return RecoveryStep.RetryTablet;
        return penDue ? RecoveryStep.ProbePen : RecoveryStep.Wait;
    }
}
