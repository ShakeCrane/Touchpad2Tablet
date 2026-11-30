using Microsoft.Win32;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;

namespace Touchpad2Tablet.App;

internal sealed record VMultiDriverStatus(
    bool IsReady,
    bool HasServiceConflict,
    string? ExistingServiceDisplayName,
    string Title,
    string Detail);

internal sealed record VMultiDriverInstallResult(bool IsReady, bool RequiresReboot, string Message);

/// <summary>
/// Downloads and installs the signed VMulti driver package on explicit user request.
/// The third-party package is cached locally and is not bundled or silently installed.
/// </summary>
internal static class VMultiDriverManager
{
    private const string PackageUrl = "https://github.com/X9VoiD/vmulti-bin/releases/download/v1.0/VMulti.Driver.zip";
    private const string PackageSha256 = "CC34F74A6BEE7F3D1FDC3C10AAE27118A359F56A51DE2F5965B7D0D3E353D3A1";
    private const string HardwareId = "pentablet\\hid";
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
            return new VMultiDriverStatus(true, false, null, "标准 VMulti 已就绪", deviceDetail);
        }

        using var service = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\vmulti");
        var rawDisplayName = service?.GetValue("DisplayName") as string;
        var displayName = rawDisplayName?
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .LastOrDefault();

        var hasConflict = service is not null
            && !string.IsNullOrWhiteSpace(displayName)
            && !displayName.Contains("VMulti HID", StringComparison.OrdinalIgnoreCase);

        if (hasConflict)
        {
            return new VMultiDriverStatus(
                false,
                true,
                displayName,
                "检测到同名第三方驱动",
                $"系统已有 vmulti 服务：{displayName}。它不是标准 VMulti 虚拟笔设备。安装标准驱动可能替换该服务使用的 vmulti.sys，并影响对应厂商设备；需要先确认是否继续。");
        }

        return new VMultiDriverStatus(
            false,
            false,
            displayName,
            "尚未安装标准 VMulti",
            "安装后才能向 Windows 输出绝对坐标笔输入。驱动只在你点击安装并通过 Windows 管理员授权后安装。");
    }

    public static async Task<VMultiDriverInstallResult> DownloadAndInstallAsync(
        bool allowServiceConflict,
        CancellationToken cancellationToken = default)
    {
        var status = GetStatus();
        if (status.IsReady)
            return new VMultiDriverInstallResult(true, false, "标准 VMulti 已经就绪，无需重复安装。");

        if (status.HasServiceConflict && !allowServiceConflict)
            throw new InvalidOperationException(status.Detail);

        Directory.CreateDirectory(DriverRoot);
        var archivePath = Path.Combine(DriverRoot, "VMulti.Driver-v1.0.zip");
        var extractPath = Path.Combine(DriverRoot, "package");

        if (!await HasExpectedHashAsync(archivePath, cancellationToken).ConfigureAwait(false))
        {
            if (File.Exists(archivePath))
                File.Delete(archivePath);

            await DownloadArchiveAsync(archivePath, cancellationToken).ConfigureAwait(false);
        }

        if (!await HasExpectedHashAsync(archivePath, cancellationToken).ConfigureAwait(false))
            throw new InvalidDataException("VMulti 安装包 SHA-256 校验失败，已拒绝安装。");

        if (Directory.Exists(extractPath))
            Directory.Delete(extractPath, recursive: true);
        ZipFile.ExtractToDirectory(archivePath, extractPath);

        var infPath = Path.Combine(extractPath, "vmulti.inf");
        var catalogPath = Path.Combine(extractPath, "pentablethid.cat");
        var devconPath = Path.Combine(extractPath, "devcon.exe");

        if (!File.Exists(infPath) || !File.Exists(catalogPath) || !File.Exists(devconPath))
            throw new InvalidDataException("官方 VMulti 安装包缺少必要文件。");

        var inf = await File.ReadAllTextAsync(infPath, cancellationToken).ConfigureAwait(false);
        if (!inf.Contains("CatalogFile=pentablethid.cat", StringComparison.OrdinalIgnoreCase)
            || !inf.Contains(HardwareId, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("VMulti INF 内容与预期不符，已拒绝安装。");

        await VerifyMicrosoftSignatureAsync(catalogPath, cancellationToken).ConfigureAwait(false);
        await VerifyMicrosoftSignatureAsync(devconPath, cancellationToken).ConfigureAwait(false);

        var startInfo = new ProcessStartInfo
        {
            FileName = devconPath,
            Arguments = $"install \"{infPath}\" {HardwareId}",
            WorkingDirectory = extractPath,
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Normal
        };

        Process process;
        try
        {
            process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("无法启动 VMulti 驱动安装程序。");
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            throw new OperationCanceledException("你取消了 Windows 管理员授权，驱动没有安装。", ex);
        }

        using (process)
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            if (process.ExitCode != 0)
                throw new InvalidOperationException($"VMulti 驱动安装程序退出，代码：{process.ExitCode}。");
        }

        await Task.Delay(1200, cancellationToken).ConfigureAwait(false);
        var ready = VMultiOutputDevice.TryOpen(out var output, out var detail);
        output?.Dispose();
        return ready
            ? new VMultiDriverInstallResult(true, false, "VMulti 驱动安装成功，虚拟 HID 控制通道已就绪。")
            : new VMultiDriverInstallResult(false, true, "安装程序已完成，但 Windows 尚未提供可打开的 VMulti 控制通道。可能需要重启 Windows 后再刷新驱动状态。 " + detail);
    }

    private static async Task DownloadArchiveAsync(string archivePath, CancellationToken cancellationToken)
    {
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
            FileName = "powershell.exe",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-Command");
        startInfo.ArgumentList.Add(script);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("无法启动 Windows 驱动签名验证。");
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        if (process.ExitCode != 0)
            throw new InvalidDataException("驱动目录或 DevCon 安装工具的 Microsoft Authenticode 签名无效，已拒绝安装。");
    }
}
