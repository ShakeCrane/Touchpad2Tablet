using Microsoft.Win32;
using Touchpad2Tablet.Core.Diagnostics;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;

namespace Touchpad2Tablet.App;

internal sealed record VMultiDriverStatus(
    bool IsReady,
    bool IsInstalled,
    bool HasServiceConflict,
    string? ExistingServiceDisplayName,
    string Title,
    string Detail);

internal sealed record VMultiDriverInstallResult(DriverSetup? Failure, string Message)
{
    public bool IsReady => Failure == null;
}

/// <summary>
/// Downloads and installs the signed VMulti driver package on explicit user request.
/// The third-party package is cached locally and is not bundled or silently installed.
/// </summary>
internal static class VMultiDriverManager
{
    private const string PackageUrl = "https://github.com/X9VoiD/vmulti-bin/releases/download/v1.0/VMulti.Driver.zip";
    private const string PackageSha256 = "CC34F74A6BEE7F3D1FDC3C10AAE27118A359F56A51DE2F5965B7D0D3E353D3A1";
    private const string HardwareId = "pentablet\\hid";
    private static readonly string[] CompatibleHardwareIds =
        { HardwareId, "huion\\tablethid" };
    private const string ExpectedMicrosoftSigner = "Microsoft Windows Hardware Compatibility Publisher";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(2) };

    private static string DriverRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Touchpad2Tablet", "Drivers", "VMulti", "v1.0");

    public static VMultiDriverStatus GetStatus()
    {
        if (VMultiOutputDevice.TryOpen(out var output, out var deviceDetail))
        {
            output?.Dispose();
            return new VMultiDriverStatus(true, true, false, null, L10n.T("兼容 VMulti 已就绪"), deviceDetail + GetSecurityNote());
        }

        var rootDevice = FindInstalledRootDevice();
        using var service = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\vmulti");
        var rawDisplayName = service?.GetValue("DisplayName") as string;
        var displayName = rawDisplayName?
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .LastOrDefault();

        var isStandardService = !string.IsNullOrWhiteSpace(displayName)
            && (displayName.Contains("VMulti HID", StringComparison.OrdinalIgnoreCase)
                || displayName.Contains("Pentablet HID", StringComparison.OrdinalIgnoreCase)
                || displayName.Contains("HUION HID", StringComparison.OrdinalIgnoreCase));
        var hasConflict = service is not null && !isStandardService;
        var isInstalled = rootDevice is not null || isStandardService;

        if (isInstalled)
        {
            return new VMultiDriverStatus(
                false,
                true,
                hasConflict,
                displayName,
                L10n.T("VMulti 驱动已安装，但虚拟设备尚未就绪"),
                L10n.F($"检测到兼容 VMulti 驱动或根设备（{rootDevice ?? displayName}），但 HID 控制通道当前不可用。请尝试刷新；如果刚安装过，可能需要重启 Windows。不会重复安装同一个根设备。") + GetSecurityNote());
        }

        if (hasConflict)
        {
            return new VMultiDriverStatus(
                false,
                false,
                true,
                displayName,
                L10n.T("检测到同名第三方驱动"),
                L10n.F($"系统已有 vmulti 服务：{displayName}。它不是标准 VMulti 虚拟笔设备。安装标准驱动可能替换该服务使用的 vmulti.sys，并影响对应厂商设备；已停止安装并保留原驱动。") + GetSecurityNote());
        }

        return new VMultiDriverStatus(
            false,
            false,
            false,
            displayName,
            L10n.T("尚未安装兼容 VMulti"),
            L10n.T("安装后才能向 Windows 输出绝对坐标笔输入。安装需要 Windows 管理员授权。") + GetSecurityNote());
    }

    private static string? FindInstalledRootDevice()
    {
        using var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\ROOT\HIDCLASS");
        if (root is null)
            return null;

        foreach (var instance in root.GetSubKeyNames())
        {
            using var device = root.OpenSubKey(instance);
            if (device?.GetValue("HardwareID") is not string[] hardwareIds)
                continue;

            if (CompatibleHardwareIds.Any(compatibleId => hardwareIds.Any(id =>
                    id.Equals(compatibleId, StringComparison.OrdinalIgnoreCase))))
                return @"ROOT\HIDCLASS\" + instance;
        }

        return null;
    }

    private static string GetSecurityNote()
    {
        using var hvci = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity");
        using var ci = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\CI\Config");
        var memoryIntegrity = Convert.ToInt32(hvci?.GetValue("Enabled") ?? 0) == 1;
        var blocklist = Convert.ToInt32(ci?.GetValue("VulnerableDriverBlocklistEnable") ?? 0) == 1;

        if (!memoryIntegrity && !blocklist)
            return string.Empty;

        var enabled = new List<string>();
        if (memoryIntegrity)
            enabled.Add(L10n.T("内存完整性"));
        if (blocklist)
            enabled.Add(L10n.T("易受攻击驱动阻止列表"));

        return L10n.T(" 当前 Windows 已启用") + string.Join(L10n.T("和"), enabled)
            + L10n.T("；驱动是否能加载由 Windows 安全策略决定，Touchpad2Tablet 不会要求关闭这些保护。");
    }

    public static async Task<VMultiDriverInstallResult> DownloadAndInstallAsync(
        bool allowServiceConflict,
        CancellationToken cancellationToken = default)
    {
        var status = GetStatus();
        if (status.IsReady)
            return new VMultiDriverInstallResult(null, L10n.T("标准 VMulti 已经就绪，无需重复安装。"));

        if (status.HasServiceConflict)
        {
            var reason = allowServiceConflict
                ? L10n.T("即使确认，当前版本也不会覆盖现有第三方 vmulti 服务，以免破坏数位板驱动。")
                : L10n.T("为保护现有数位板驱动，当前版本不会自动覆盖第三方 vmulti 服务。");
            throw new InvalidOperationException(status.Detail + " " + reason);
        }

        if (status.IsInstalled)
            return new VMultiDriverInstallResult(new(true, SetupProblem.Reboot), status.Detail);

        var (devconPath, infPath) = await PreparePackageAsync(DriverRoot, cancellationToken).ConfigureAwait(false);
        var extractPath = Path.GetDirectoryName(devconPath)!;

        var startInfo = new ProcessStartInfo
        {
            FileName = devconPath,
            Arguments = $"install \"{infPath}\" {HardwareId}",
            WorkingDirectory = extractPath,
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden
        };

        Process process;
        try
        {
            process = Process.Start(startInfo)
                ?? throw new InvalidOperationException(L10n.T("无法启动 VMulti 驱动安装程序。"));
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            throw new OperationCanceledException(L10n.T("你取消了 Windows 管理员授权，驱动没有安装。"), ex);
        }

        using (process)
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            if (DriverSetup.FromDevconExit(process.ExitCode) is { } outcome)
                return new VMultiDriverInstallResult(outcome, outcome.Advice);
        }

        await Task.Delay(1200, cancellationToken).ConfigureAwait(false);
        var after = GetStatus();
        var failure = DriverSetup.VerifyPen(after.IsReady, after.IsInstalled, after.HasServiceConflict);
        return new VMultiDriverInstallResult(failure,
            failure?.Advice ?? L10n.T("VMulti 驱动安装成功，虚拟 HID 控制通道已就绪。"));
    }

    // Verification on a clean runner stops here, before any device installation or elevation.
    internal static async Task<(string Devcon, string Inf)> PreparePackageAsync(string root, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(root);
        var archivePath = Path.Combine(root, "VMulti.Driver-v1.0.zip");
        var extractPath = Path.Combine(root, "package");

        if (!await HasExpectedHashAsync(archivePath, cancellationToken).ConfigureAwait(false))
        {
            if (File.Exists(archivePath))
                File.Delete(archivePath);

            await DownloadArchiveAsync(archivePath, cancellationToken).ConfigureAwait(false);
        }

        if (!await HasExpectedHashAsync(archivePath, cancellationToken).ConfigureAwait(false))
            throw new InvalidDataException(L10n.T("VMulti 安装包 SHA-256 校验失败，已拒绝安装。"));

        if (Directory.Exists(extractPath))
            Directory.Delete(extractPath, recursive: true);
        ZipFile.ExtractToDirectory(archivePath, extractPath);

        var infPath = Path.Combine(extractPath, "vmulti.inf");
        var catalogPath = Path.Combine(extractPath, "pentablethid.cat");
        var devconPath = Path.Combine(extractPath, "devcon.exe");

        if (!File.Exists(infPath) || !File.Exists(catalogPath) || !File.Exists(devconPath))
            throw new InvalidDataException(L10n.T("官方 VMulti 安装包缺少必要文件。"));

        var inf = await File.ReadAllTextAsync(infPath, cancellationToken).ConfigureAwait(false);
        if (!inf.Contains("CatalogFile=pentablethid.cat", StringComparison.OrdinalIgnoreCase)
            || !inf.Contains(HardwareId, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(L10n.T("VMulti INF 内容与预期不符，已拒绝安装。"));

        await VerifyMicrosoftSignatureAsync(catalogPath, cancellationToken).ConfigureAwait(false);
        await VerifyMicrosoftSignatureAsync(devconPath, cancellationToken).ConfigureAwait(false);

        return (devconPath, infPath);
    }

    private static async Task DownloadArchiveAsync(string archivePath, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Http.Timeout);
        cancellationToken = deadline.Token;
        using var response = await Http.GetAsync(
            PackageUrl,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var destination = new FileStream(
            archivePath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
            bufferSize: 81920, useAsync: true);
        await source.CopyToAsync(destination, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<bool> HasExpectedHashAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
            return false;

        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 81920, useAsync: true);
        var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
        return hash.Equals(PackageSha256, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task VerifyMicrosoftSignatureAsync(string signedFilePath, CancellationToken cancellationToken)
    {
        var escapedPath = signedFilePath.Replace("'", "''", StringComparison.Ordinal);
        var script = $"$s = Get-AuthenticodeSignature -LiteralPath '{escapedPath}'; " +
                     $"if ($s.Status -ne 'Valid' -or $s.SignerCertificate.Subject -notlike '*{ExpectedMicrosoftSigner}*') {{ exit 41 }}; exit 0";

        var startInfo = new ProcessStartInfo
        {
            FileName = GameDriverSetup.PowerShellPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = false
        };
        startInfo.Environment["PSModulePath"] = Path.Combine(Path.GetDirectoryName(GameDriverSetup.PowerShellPath)!, "Modules");
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-Command");
        startInfo.ArgumentList.Add(script);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException(L10n.T("无法启动 Windows 驱动签名验证。"));
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        if (process.ExitCode != 0)
            throw new InvalidDataException(L10n.T("驱动目录或 DevCon 安装工具的 Microsoft Authenticode 签名无效，已拒绝安装。"));
    }
}
