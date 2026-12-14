using System;

namespace Touchpad2Tablet.Core.Input;

/// <summary>
/// The rules behind "the touchpad said it was removed - try to get it back". They live here so the two things that
/// matter can be tested: the throttle never fires early, and a device is only matched on its exact path.
/// </summary>
public static class DeviceRecovery
{
    /// <summary>How long to wait between attempts; the loop runs on the activation timer.</summary>
    public static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(2);

    public static bool Due(bool deviceRemoved, DateTime nowUtc, DateTime nextAttemptUtc) =>
        deviceRemoved && nowUtc >= nextAttemptUtc;

    /// <summary>
    /// A reappearing device has to be the same one the user selected. Matching on vendor/product alone would
    /// silently switch to a different touchpad that happens to share them.
    /// </summary>
    public static bool Matches(string? devicePath, string? selectedPath) =>
        !string.IsNullOrWhiteSpace(devicePath)
        && !string.IsNullOrWhiteSpace(selectedPath)
        && string.Equals(devicePath, selectedPath, StringComparison.OrdinalIgnoreCase);

    // A receiver can still advertise an unused touchpad after the physical pad has gone.
    public static bool CanRecover(string? candidate, string? selected, bool automatic, bool receiver) =>
        Matches(candidate, selected) || (automatic && !receiver && !string.IsNullOrWhiteSpace(candidate));
}
