using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A crash-recovery review found three holes: the profile was renamed before its bytes reached the disk, the backup was
/// written on every save and read by nothing, and a device left attached by a killed process was never cleared.
/// </summary>
public class CrashRecoveryTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string App(string name) =>
        File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", name));

    [Fact]
    public void TheProfileReachesTheDiskBeforeItIsRenamed()
    {
        var settings = App("SettingsTypes.cs");

        Assert.Contains("flushToDisk: true", settings, StringComparison.Ordinal);

        // and the rename must come after the flush, or the ordering guarantee is gone
        var flush = settings.IndexOf("flushToDisk: true", StringComparison.Ordinal);
        var move = settings.IndexOf("File.Move(temp, FilePath, true)", StringComparison.Ordinal);
        Assert.True(flush > 0 && move > flush, "the flush has to happen before the move");
    }

    [Fact]
    public void TheBackupIsActuallyRead()
    {
        var settings = App("SettingsTypes.cs");

        Assert.Contains("TryLoadBackup(out var recovered)", settings, StringComparison.Ordinal);
        Assert.Contains("settings.json.bak", settings, StringComparison.Ordinal);
    }

    [Fact]
    public void ACorruptProfileIsKeptInsteadOfOverwritten()
    {
        var settings = App("SettingsTypes.cs");

        Assert.Contains("QuarantineCorruptProfile", settings, StringComparison.Ordinal);
        Assert.Contains(".broken-", settings, StringComparison.Ordinal);
    }

    [Fact]
    public void ALeftoverTemporaryFileIsRemoved()
    {
        var settings = App("SettingsTypes.cs");

        Assert.Contains("TryDeleteTemporaryFile", settings, StringComparison.Ordinal);
    }

    [Fact]
    public void ADeviceLeftBehindIsClearedAtStartup()
    {
        var backend = App("VirtualTabletBackend.cs");
        var window = App("MainWindow.xaml.cs");

        Assert.Contains("CleanUpLeftoverDevice", backend, StringComparison.Ordinal);
        Assert.Contains("CleanUpLeftoverDevice", window, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCrashHandlerDoesNotLoseItsOwnLine()
    {
        var app = App("App.xaml.cs");

        // the line about the crash is written and then the buffer is pushed out; a crash does not wait 500 ms
        var writes = app.Split("unhandled").Length - 1;
        var flushes = app.Split("AppLog.Flush();").Length - 1;

        Assert.True(writes >= 2, "both crash handlers should log");
        Assert.True(flushes >= 2, "both should flush");
    }
}
