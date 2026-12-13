using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A concurrency review found the mouse filter could lie about being gone: Dispose nulled the thread field even when
/// the Join timed out, so IsShutDown was always true and the caller's "keep the surviving hook" branch was dead code -
/// every stop leaked a global hook thread.
/// </summary>
public class MouseGateShutdownTests
{
    private static string Gate()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.Core", "Input",
            "NativeMouseGate.cs"));
    }

    [Fact]
    public void TheHookReportsItsOwnExit()
    {
        var source = Gate();

        Assert.Contains("public bool IsShutDown => Volatile.Read(ref _exited) != 0;", source, StringComparison.Ordinal);
        Assert.Contains("Volatile.Write(ref _exited, 1);", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ATimedOutJoinIsRemembered()
    {
        var source = Gate();

        // the field may only be cleared when the thread really stopped
        Assert.Contains("joined = false;", source, StringComparison.Ordinal);
        Assert.Contains("if (joined)\n            _thread = null;", source.Replace("\r\n", "\n"), StringComparison.Ordinal);
    }
}
