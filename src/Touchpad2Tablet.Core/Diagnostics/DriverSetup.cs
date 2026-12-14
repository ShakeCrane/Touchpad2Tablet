namespace Touchpad2Tablet.Core.Diagnostics;

public enum SetupProblem { Download, Timeout, Verification, Reboot, Package, Installer, Unresponsive, Conflict }

public sealed record DriverSetup(bool Pen, SetupProblem Problem, int? Exit = null)
{
    // Setup runs before the main window and may run under a different account.
    // Pass just a numeric status to the first normal launch, never paths or logs.
    public const int Tablet = 10, PenOnly = 11, Both = 12, Conflict = 13;
    public static int Plan(bool tabletReady, bool penReady, bool installed, bool conflict)
    {
        var needPen = !penReady && !installed && !conflict;
        if (!tabletReady) return needPen ? Both : Tablet;
        if (needPen) return PenOnly;
        return penReady ? 0 : conflict ? Conflict : 20005;
    }

    public static DriverSetup? FromArguments(IEnumerable<string> args)
    {
        const string prefix = "--setup-result=";
        var arg = args.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.Ordinal));
        if (arg == null || !int.TryParse(arg[prefix.Length..], out var code)) return null;
        return code switch
        {
            0 or 1223 => null,
            Conflict => new(true, SetupProblem.Conflict),
            20001 => new(true, SetupProblem.Download),
            20002 => new(true, SetupProblem.Verification),
            20003 => new(true, SetupProblem.Timeout),
            20004 => new(true, SetupProblem.Installer),
            20005 => new(true, SetupProblem.Reboot),
            _ => FromTabletExit(code)
        };
    }

    public static DriverSetup FromTabletExit(int code) => new(false, code switch
    {
        3010 => SetupProblem.Reboot,
        12029 => SetupProblem.Download,
        12057 => SetupProblem.Verification,
        _ => SetupProblem.Installer
    }, code);

    public static DriverSetup FromException(bool pen, Exception error) => new(pen, error switch
    {
        OperationCanceledException or TimeoutException => SetupProblem.Timeout,
        HttpRequestException => SetupProblem.Download,
        InvalidDataException => SetupProblem.Verification,
        _ => SetupProblem.Installer
    });

    public string Advice => Problem switch
    {
        SetupProblem.Conflict => "已保留其他数位板驱动，无法准备虚拟笔。",
        SetupProblem.Download => "驱动包下载失败。请检查网络后重试。",
        SetupProblem.Timeout => "等待超时。若安装窗口仍在运行，请等它结束后重新打开应用。",
        SetupProblem.Verification => "安装包校验失败，已停止安装。请重试，若仍失败请提交问题。",
        SetupProblem.Reboot => "请保存工作并重启电脑，随后重新打开应用。",
        SetupProblem.Package => "找不到安装脚本。请完整解压发布包后重试。",
        SetupProblem.Unresponsive => "已安装，但驱动没有响应。请尝试修复驱动。",
        _ => "安装未完成。请重试，若仍失败请提交问题。"
    };

    public bool AppliesTo(DiagnosticFacts facts)
    {
        if (facts.EmergencyPaused || facts.DeviceRemoved || facts.EnumerationRan && facts.DevicesAccepted == 0
            || facts.RegistrationAttempted && !facts.RegistrationSucceeded || facts.TestListening
            || facts.OutputFailure != Input.OutputFault.None || !string.IsNullOrEmpty(facts.ReceiverStartupError)
            || !string.IsNullOrEmpty(facts.LastInputError))
            return false;
        return Pen
            ? facts.NeedsPen && facts.PenDriver != "ready" && !facts.OutputConnected
            : facts.NeedsTablet && (!facts.UsbIpClientFound || facts.UsbIpUnresponsive || Problem == SetupProblem.Reboot && !facts.OutputConnected);
    }

    public string IssueUrl(Version version, int build)
    {
        var driver = Pen ? "VMulti" : "USB-IP";
        var title = $"[Setup] {driver} / {Problem}";
        var body = $"操作与实际现象：\n\nT2T {version} | Windows build {build} | {driver} | {Problem}"
            + (Exit is int code ? $" | exit={code}" : "");
        return "https://github.com/ShakeCrane/Touchpad2Tablet/issues/new?title="
            + Uri.EscapeDataString(title) + "&body=" + Uri.EscapeDataString(body);
    }
}
