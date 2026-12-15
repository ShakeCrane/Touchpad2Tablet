using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using Touchpad2Tablet.Core.Diagnostics;

namespace Touchpad2Tablet.App;

internal static class GameDriverSetup
{
    internal static string PowerShellPath => Path.Combine(Environment.SystemDirectory,
        @"WindowsPowerShell\v1.0\powershell.exe");

    // Keep this handle open until the elevated child exits.
    internal static FileStream OpenReviewedScript(string path)
    {
        var file = File.OpenRead(path);
        try
        {
            using var expected = typeof(GameDriverSetup).Assembly.GetManifestResourceStream("TabletSetupScript");
            if (expected == null || !System.Security.Cryptography.SHA256.HashData(file)
                    .SequenceEqual(System.Security.Cryptography.SHA256.HashData(expected)))
                throw new InvalidDataException("安装脚本校验失败，请重新下载完整安装包。");
            return file;
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    private static async Task<int> VerifyPackagesAsync()
    {
        var script = Path.Combine(AppContext.BaseDirectory, "tools", "install-virtual-tablet.ps1");
        using var package = OpenReviewedScript(script);
        var scratch = Directory.CreateTempSubdirectory("T2T-verify-");
        try
        {
            var info = new ProcessStartInfo(PowerShellPath)
            {
                UseShellExecute = false, CreateNoWindow = true,
                ArgumentList = { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
                    "-File", script, "-VerifyOnly" }
            };
            info.Environment["TEMP"] = scratch.FullName;
            info.Environment["TMP"] = scratch.FullName;
            using var process = Process.Start(info);
            if (process is null) return 1;
            await process.WaitForExitAsync();
            if (process.ExitCode != 0) return process.ExitCode;
            try
            {
                await VMultiDriverManager.PreparePackageAsync(scratch.FullName, CancellationToken.None);
                return 0;
            }
            catch (Exception ex) { return PenError(ex); }
        }
        finally { scratch.Delete(recursive: true); }
    }

    private static int PenError(Exception error) => DriverSetup.FromException(true, error).Problem switch
    {
        SetupProblem.Download => 20001,
        SetupProblem.Verification => 20002,
        SetupProblem.Timeout => 20003,
        _ => 20004
    };

    public static async Task<int> RunAsync(string[] args)
    {
        try
        {
            if (args is ["--verify-driver-packages"]) return await VerifyPackagesAsync();
            if (args is ["--check-game-drivers"])
            {
                var status = VMultiDriverManager.GetStatus();
                return DriverSetup.Plan(VirtualTabletBackend.TryCheckDriver(out _),
                    status.IsReady, status.IsInstalled, status.HasServiceConflict);
            }

            using var user = WindowsIdentity.GetCurrent();
            if (!new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator)
                || !int.TryParse(args[1], out var plan)
                || plan is not (DriverSetup.Tablet or DriverSetup.PenOnly or DriverSetup.Both))
                return 5;

            // Do not run a user-configured USB/IP client elevated. The wizard probes
            // the live endpoint from the original account before and after this step.
            var tablet = 0;
            if (plan != DriverSetup.PenOnly)
            {
                var script = Path.Combine(AppContext.BaseDirectory, "tools", "install-virtual-tablet.ps1");
                // Hold the reviewed file read-only until PowerShell has finished.
                using var package = OpenReviewedScript(script);
                var info = new ProcessStartInfo(PowerShellPath)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    ArgumentList = { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File",
                        script, "-Repair" }
                };
                using var process = Process.Start(info);
                if (process is null) return 1;
                await process.WaitForExitAsync();
                tablet = process.ExitCode;
                if (tablet == 1223) return tablet;
            }

            if (plan == DriverSetup.Tablet) return tablet;
            try
            {
                var result = await VMultiDriverManager.DownloadAndInstallAsync(allowServiceConflict: false);
                return tablet != 0 ? tablet : result.IsReady ? 0 : 20005;
            }
            catch (Exception ex)
            {
                if (tablet != 0) return tablet;
                return PenError(ex);
            }
        }
        catch (InvalidDataException) { return 12057; }
        catch (Exception) { return 1; }
    }
}
