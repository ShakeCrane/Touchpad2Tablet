namespace Touchpad2Tablet.Core.Settings;

/// <summary>
/// Pure migration rules for the stored profile. Keeping the rules here (instead of inline in the
/// window) means an upgrade path can be unit tested without a running UI.
/// </summary>
public static class SettingsMigration
{
    /// <summary>Schema 1: contacts no longer press the pen tip by default.</summary>
    public const int CurrentSchema = 1;

    /// <summary>Result of applying the migration to one stored profile.</summary>
    public readonly record struct Result(int SchemaVersion, bool TipDownOnContact, bool Changed);

    /// <summary>
    /// Applies every migration up to <see cref="CurrentSchema"/>.
    /// </summary>
    /// <param name="schemaVersion">Schema recorded in the file (0 for profiles written before it existed).</param>
    /// <param name="tipDownOnContact">Stored "press the tip on contact" flag.</param>
    public static Result Apply(int schemaVersion, bool tipDownOnContact)
    {
        var version = schemaVersion;
        var tipDown = tipDownOnContact;
        var changed = false;

        if (version < 1)
        {
            // A precision touchpad has no hover state, so pressing the tip for every contact turned
            // every cursor movement into a held-button drag. Stored profiles switch to move-only; the
            // window's toggle switches it back per user.
            tipDown = false;
            version = 1;
            changed = true;
        }

        return new Result(version, tipDown, changed);
    }
}
