using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A player who had never used a tablet read the first screen and reported what stopped them. These are the sentences
/// that made them think the program was broken or gave them nothing to do.
/// </summary>
public class FirstTimePlayerCopyTests
{
    private static string Root()
    {
        var directory = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
        while (directory is not null && !System.IO.File.Exists(System.IO.Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string Window() =>
        System.IO.File.ReadAllText(System.IO.Path.Combine(Root(), "src", "Touchpad2Tablet.App",
            "MainWindow.xaml.cs"));

    [Fact]
    public void NeitherTheWindowNorTheDocsSayPausedWithoutSayingWhy()
    {
        var window = Window();

        // "暂停" on its own reads as "it is broken"; the design reason has to be in the same sentence
        Assert.DoesNotContain("当前状态：暂停工作", window);
        Assert.Contains("按设计暂停", window, System.StringComparison.Ordinal);
        Assert.Contains("切到 osu! 就会自动开始", window, System.StringComparison.Ordinal);
    }

    [Fact]
    public void ThePostInstallSentenceNamesSomethingADoableNextStep()
    {
        var window = Window();

        Assert.DoesNotContain("插拔一次游戏窗口", window);
        Assert.Contains("切到 osu! 试一次", window, System.StringComparison.Ordinal);
    }

    [Fact]
    public void NoScreenTextCarriesMarkdownBold()
    {
        // a TextBlock renders the asterisks literally
        var firstStep = System.IO.File.ReadAllText(System.IO.Path.Combine(Root(), "src",
            "Touchpad2Tablet.Core", "Diagnostics", "FirstStep.cs"));

        Assert.DoesNotContain("**", firstStep);
    }

    [Fact]
    public void TheDocsNameButtonsThatExist()
    {
        var readme = System.IO.File.ReadAllText(System.IO.Path.Combine(Root(), "README.md"));

        // "一键配置" survives only in the historical release-notes index; the guidance must not point at it
        Assert.DoesNotContain("开始 → 一键配置", readme);
        Assert.Contains("「应用推荐设置」", readme, System.StringComparison.Ordinal);
    }

    [Fact]
    public void TheMountSentenceMatchesTheMode()
    {
        // claiming "only mounts for whitelisted programs" is false under AlwaysOn and Blacklist
        var facts = new ChecklistFacts
        {
            SelectedDeviceName = "pad",
            DeviceCount = 1,
            BackendIsTablet = true,
            DriverInstalled = true,
            TabletRunning = false,
            ActivationMode = "AlwaysOn",
            ActivationModeLabel = "总是开启",
            WhitelistCount = 3,
            ReceiverAlive = true,
            TipDownOnContact = true,
            SuppressNativeMouseMove = true
        };

        var rows = ChecklistComposer.Compose(facts);
        var mount = Assert.Single(rows, row => row.Text.Contains("尚未挂载"));

        Assert.DoesNotContain("只在白名单里的程序", mount.Text);
        Assert.Contains("总是开启", mount.Text, System.StringComparison.Ordinal);
    }
}
