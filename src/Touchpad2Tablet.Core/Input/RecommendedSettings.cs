using System.Collections.Generic;

namespace Touchpad2Tablet.Core.Input;

/// <summary>
/// The settings that make the program work for an osu! player with no further tuning.
///
/// These numbers used to exist twice: once as the defaults of a fresh profile, and once inside the "应用推荐设置"
/// button. Two copies of the same decision is how a fresh install and a recommended setup drift apart, so the
/// values live here and both callers read them.
/// </summary>
public static class RecommendedSettings
{
    /// <summary>The programs an osu! player is likely to run.</summary>
    public static IReadOnlyList<string> Whitelist { get; } = new[] { "osu!.exe", "osu!lazer.exe", "osu-lazer.exe", "estella.exe" };

    public const double AreaLeft = 0;
    public const double AreaTop = 0;
    public const double AreaWidth = 100;
    public const double AreaHeight = 100;

    public const double RotationDegrees = 0;
    public const bool InvertX = false;
    public const bool InvertY = false;

    /// <summary>Filtering the pad's own relative movement is what lets the pen own the cursor.</summary>
    public const bool SuppressNativeMouseMove = true;

    /// <summary>Only produce input while a whitelisted program is in front.</summary>
    public const string ActivationMode = ActivationPolicy.Whitelist;
}
