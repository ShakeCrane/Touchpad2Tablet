using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A privacy review found the log had no promise anyone could check: it wrote the full device interface path on every
/// start (a path the report promises never to include), and exception text carried <c>C:\Users\&lt;name&gt;</c> into a
/// file that players paste into public issues.
/// </summary>
public class LogPrivacyPromiseTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string[] AppSources() =>
        Directory.GetFiles(Path.Combine(Root(), "src", "Touchpad2Tablet.App"), "*.cs", SearchOption.AllDirectories);

    [Fact]
    public void NoLogLineWritesTheDeviceInterfacePath()
    {
        var offenders = AppSources()
            .SelectMany(path => File.ReadAllLines(path).Select((line, index) => (path, line, index)))
            .Where(entry => entry.line.Contains("savedPath=", StringComparison.Ordinal))
            .Select(entry => $"{Path.GetFileName(entry.path)}:{entry.index + 1}")
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void ExceptionTextIsSanitisedBeforeItReachesTheLog()
    {
        var offenders = AppSources()
            .SelectMany(path => File.ReadAllLines(path).Select((line, index) => (path, line, index)))
            .Where(entry => entry.line.Contains("AppLog.Write", StringComparison.Ordinal)
                            && (entry.line.Contains("ex.Message", StringComparison.Ordinal)
                                || entry.line.Contains("+ ex);", StringComparison.Ordinal)
                                || entry.line.Contains("exception.Message", StringComparison.Ordinal)))
            .Select(entry => $"{Path.GetFileName(entry.path)}:{entry.index + 1}")
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void TheInstallerPathIsReducedToItsFileName()
    {
        var window = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));

        Assert.Contains("driver install started: \" + Path.GetFileName(script)", window, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePrivacyDocumentDescribesTheLog()
    {
        var privacy = File.ReadAllText(Path.Combine(Root(), "docs", "PRIVACY.md"));

        Assert.Contains("## Logs", privacy, StringComparison.Ordinal);
        Assert.Contains("--trace-reports", privacy, StringComparison.Ordinal);
        Assert.Contains("logs", privacy, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSanitiserKeepsWhatAMaintainerNeeds()
    {
        var text = Touchpad2Tablet.Core.Diagnostics.LogSafeException.Describe(
            new IOException("C:\\Users\\someone\\AppData\\Local\\Touchpad2Tablet\\settings.json is locked"));

        Assert.Contains("IOException", text, StringComparison.Ordinal);
        Assert.Contains("hr=0x", text, StringComparison.Ordinal);
        Assert.DoesNotContain("someone", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Users", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheVerboseFormKeepsTheMessageForExplicitTracing()
    {
        var text = Touchpad2Tablet.Core.Diagnostics.LogSafeException.DescribeVerbose(new IOException("disk is full"));

        Assert.Contains("disk is full", text, StringComparison.Ordinal);
    }
}
