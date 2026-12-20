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

    public static DriverSetup? VerifyPen(bool ready, bool installed, bool conflict) =>
        ready ? null : new(true, conflict ? SetupProblem.Conflict :
            installed ? SetupProblem.Reboot : SetupProblem.Installer);

    // DevCon status is not a Win32 error. In particular 1 means a restart is needed.
    // https://learn.microsoft.com/windows-hardware/drivers/devtest/devcon-general-commands
    public static DriverSetup? FromDevconExit(int code) => code switch
    {
        0 => null,
        1 => new(true, SetupProblem.Reboot, code),
        _ => new(true, SetupProblem.Installer, code)
    };

    // Keep the documented DevCon statuses distinct across the setup / first launch boundary.
    public int PenResultCode => (Problem, Exit) switch
    {
        (SetupProblem.Conflict, _) => Conflict,
        (SetupProblem.Download, _) => 20001,
        (SetupProblem.Verification, _) => 20002,
        (SetupProblem.Timeout, _) => 20003,
        (SetupProblem.Reboot, 1) => 20006,
        (SetupProblem.Reboot, _) => 20005,
        (SetupProblem.Installer, 2) => 20007,
        (SetupProblem.Installer, 3) => 20008,
        _ => 20004
    };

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
            20006 or 20007 or 20008 => FromDevconExit(code - 20005),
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

    public bool CanRetryPen => Pen && Problem != SetupProblem.Reboot && !(Problem == SetupProblem.Installer && Exit == 3);

    public string Advice => Problem switch
    {
        SetupProblem.Installer when Pen && Exit == 3 => L10n.T("虚拟笔安装命令无效。请在首页提交问题，草稿已包含返回码。"),
        SetupProblem.Conflict => L10n.T("已保留其他数位板驱动，无法准备虚拟笔。"),
        SetupProblem.Download => L10n.T("驱动包下载失败。请检查网络后重试。"),
        SetupProblem.Timeout => L10n.T("等待超时。若安装窗口仍在运行，请等它结束后重新打开应用。"),
        SetupProblem.Verification => L10n.T("安装包校验失败，已停止安装。请重试，若仍失败请提交问题。"),
        SetupProblem.Reboot => L10n.T("请保存工作并重启电脑，随后重新打开应用。"),
        SetupProblem.Package => L10n.T("找不到安装脚本。请完整解压发布包后重试。"),
        SetupProblem.Unresponsive => L10n.T("已安装，但驱动没有响应。请尝试修复驱动。"),
        _ => L10n.T("安装未完成。请重试，若仍失败请提交问题。")
    };

    public bool AppliesTo(DiagnosticFacts facts)
    {
        if (facts.EmergencyPaused || facts.DeviceRemoved || facts.EnumerationRan && facts.DevicesAccepted == 0
            || facts.RegistrationAttempted && !facts.RegistrationSucceeded || facts.TestListening
            || facts.OutputFailure != Input.OutputFault.None || !string.IsNullOrEmpty(facts.ReceiverStartupError)
            || !string.IsNullOrEmpty(facts.LastInputError))
            return false;
        // The wizard explicitly directs users to file an invalid DevCon invocation.
        // Keep that evidence on the idle home screen even for a tablet-only game list.
        var invalidCommand = Problem == SetupProblem.Installer && Exit == 3
            && !facts.ServiceActive && !facts.Capturing;
        return Pen
            ? (facts.NeedsPen || invalidCommand) && facts.PenDriver != "ready" && !facts.OutputConnected
            : facts.NeedsTablet && (!facts.UsbIpClientFound || facts.UsbIpUnresponsive || Problem == SetupProblem.Reboot && !facts.OutputConnected);
    }

    public string IssueUrl(Version version, int build)
    {
        var driver = Pen ? "VMulti" : "USB-IP";
        var title = $"[Setup] {driver} / {Problem}";
        var body = L10n.F($"操作与实际现象：\n\nT2T {version} | Windows build {build} | {driver} | {Problem}")
            + (Exit is int code ? $" | exit={code}" : "");
        return "https://github.com/ShakeCrane/Touchpad2Tablet/issues/new?title="
            + Uri.EscapeDataString(title) + "&body=" + Uri.EscapeDataString(body);
    }
}

/// <summary>Each driver recovers independently. Prefer the latest relevant setup failure.</summary>
public sealed class DriverSetupState
{
    private bool lastWasPen;

    public DriverSetup? PenFailure
    {
        get;
        set { field = value; if (value != null) lastWasPen = true; }
    }

    public DriverSetup? TabletFailure
    {
        get;
        set { field = value; if (value != null) lastWasPen = false; }
    }

    public DriverSetup? ForDraft(DiagnosticFacts facts)
    {
        var latest = lastWasPen ? PenFailure : TabletFailure;
        var previous = lastWasPen ? TabletFailure : PenFailure;
        if (latest?.AppliesTo(facts) == true) return latest;
        return previous?.AppliesTo(facts) == true ? previous : null;
    }
}
