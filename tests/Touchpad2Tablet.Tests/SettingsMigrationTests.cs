using Touchpad2Tablet.Core.Settings;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Upgrade rules for the stored profile. This path runs exactly once per user upgrade, so it is the
/// one place where a mistake would silently change everybody's click behaviour.
/// </summary>
public class SettingsMigrationTests
{
    [Fact]
    public void LegacyProfileSwitchesToMoveOnly()
    {
        // Schema 0 = every contact pressed the tip, which made aiming a drag.
        var result = SettingsMigration.Apply(schemaVersion: 0, tipDownOnContact: true);

        Assert.True(result.Changed);
        Assert.Equal(SettingsMigration.CurrentSchema, result.SchemaVersion);
        Assert.False(result.TipDownOnContact);
    }

    [Fact]
    public void CurrentProfileIsLeftAlone()
    {
        var result = SettingsMigration.Apply(SettingsMigration.CurrentSchema, tipDownOnContact: true);

        Assert.False(result.Changed);
        Assert.Equal(SettingsMigration.CurrentSchema, result.SchemaVersion);
        Assert.True(result.TipDownOnContact);
    }

    [Fact]
    public void CurrentProfileWithMoveOnlyIsAlsoLeftAlone()
    {
        var result = SettingsMigration.Apply(SettingsMigration.CurrentSchema, tipDownOnContact: false);

        Assert.False(result.Changed);
        Assert.False(result.TipDownOnContact);
    }

    [Fact]
    public void LegacyProfileThatWasAlreadyMoveOnlyStillBumpsTheSchema()
    {
        var result = SettingsMigration.Apply(schemaVersion: 0, tipDownOnContact: false);

        Assert.True(result.Changed);
        Assert.Equal(SettingsMigration.CurrentSchema, result.SchemaVersion);
        Assert.False(result.TipDownOnContact);
    }
}
