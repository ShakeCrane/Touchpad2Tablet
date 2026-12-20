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
    public void HelpAndReportingStayReachableOutsideScrollingPages()
    {
        var view = System.Xml.Linq.XDocument.Load(System.IO.Path.Combine(Root(), "src",
            "Touchpad2Tablet.App", "MainWindow.xaml"));
        foreach (var handler in new[] { "Guide_Click", "SubmitReport_Click" })
        {
            var button = Assert.Single(view.Descendants(), node => (string?)node.Attribute("Click") == handler);
            Assert.DoesNotContain(button.Ancestors(), node =>
                node.Name.LocalName is "ScrollViewer" or "TabItem" or "TabControl");
        }
    }

    [Theory]
    [InlineData("estella", false, "auto", "vmulti", "开启内置数位板")]
    [InlineData("estella", true, "override", "vmulti", "游戏名单")]
    [InlineData("estella", true, "fixed", "vmulti", "高级设置")]
    [InlineData("estella", true, "auto", "tablet", "提交问题")]
    [InlineData("inari", false, "auto", "vmulti", "提交问题")]
    public void RecentGameGuidanceRespectsTheActualOutput(string game, bool enabled, string route, string backend, string next)
    {
        var last = new DiagnosticFacts { Game = game, Route = route, EffectiveBackend = backend,
            OutputConnected = true, PenWrites = 1 };
        Assert.Contains(next, FirstStep.LastGameHint(last, enabled));
        Assert.Contains("连接异常", FirstStep.LastGameHint(last with { OutputConnected = false }, enabled));
        Assert.Contains("检查触摸板", FirstStep.LastGameHint(last with { PenWrites = 0 }, enabled));
        Assert.Contains("托盘", FirstStep.LastGameHint(last with { HotkeyAvailable = false }, enabled));
    }

    [Fact]
    public void NeitherTheWindowNorTheDocsSayPausedWithoutSayingWhy()
    {
        var window = Window();

        // "暂停" on its own reads as "it is broken"; the design reason has to be in the same sentence
        Assert.DoesNotContain("当前状态：暂停工作", window);
        Assert.Contains("已选择总是关闭", window, System.StringComparison.Ordinal);
        Assert.DoesNotContain("切到 osu! 就会自动开始", window);
        Assert.Contains("切到名单中的游戏即可定位", window);
    }

    [Fact]
    public void ThePostInstallSentenceNamesSomethingADoableNextStep()
    {
        var window = Window();

        Assert.DoesNotContain("插拔一次游戏窗口", window);
        Assert.Contains("切回游戏，用单指试试定位", window, System.StringComparison.Ordinal);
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
        var mount = Assert.Single(rows, row => row.Text.Contains("还没连上"));

        Assert.DoesNotContain("只在白名单里的程序", mount.Text);
        Assert.Contains("总是开启", mount.Text, System.StringComparison.Ordinal);
    }
}
