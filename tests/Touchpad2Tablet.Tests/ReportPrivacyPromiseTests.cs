using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The report is meant to be pasted into a public issue. The interface used to promise "no device paths, no user
/// name, no raw reports" while the file carried exactly those. Nothing tested the promise, so it drifted for a long
/// time. This holds the two together.
/// </summary>
public class ReportPrivacyPromiseTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string Services() =>
        File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "ReportServices.cs"));

    private static string Xaml() =>
        File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml"));

    [Fact]
    public void TheDevicePathIsNotWritten()
    {
        var services = Services();

        // a boolean is enough to support the conversation; the interface path identifies the machine
        Assert.DoesNotContain("selectedDevicePath = settings.SelectedDevicePath", services);
        Assert.Contains("devicePathSelected = ", services, StringComparison.Ordinal);
    }

    [Fact]
    public void TheWhitelistEntriesAreNotWritten()
    {
        var services = Services();

        // entries are executable paths; one under C:\Users\<name> would put the user name in the file
        Assert.DoesNotContain("whitelist = (settings.WhitelistApplications", services);
        Assert.Contains("whitelistCount = ", services, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRawBytesAreReplacedByAFingerprint()
    {
        var services = Services();

        Assert.DoesNotContain("hex = System.Convert.ToHexString", services);
        Assert.Contains("fingerprint = Fingerprint(", services, StringComparison.Ordinal);
    }

    [Fact]
    public void TheInterfaceSaysWhatIsActuallyThere()
    {
        var xaml = Xaml();

        Assert.Contains("白名单条数", xaml, StringComparison.Ordinal);
        Assert.Contains("指纹", xaml, StringComparison.Ordinal);
        Assert.Contains("不是轨迹历史", xaml, StringComparison.Ordinal);

        // and it no longer claims a clean list that the file does not have
        Assert.DoesNotContain("不含设备完整路径、序列号、用户名、计算机名、原始触摸轨迹或网络信息。提交前请自行检查。", xaml);
    }

    [Fact]
    public void TheSelfDescriptionMatchesThePayload()
    {
        var services = Services();
        var block = services[services.IndexOf("privacy = new", StringComparison.Ordinal)..];

        // the flags the file publishes about itself must agree with what it writes
        Assert.Contains("devicePathsIncluded = false", block, StringComparison.Ordinal);
        Assert.Contains("applicationRuleListsIncluded = false", block, StringComparison.Ordinal);
        Assert.Contains("rawInputReportsIncluded = false", block, StringComparison.Ordinal);
        Assert.Contains("rawReportFingerprintsIncluded", block, StringComparison.Ordinal);
    }
}
