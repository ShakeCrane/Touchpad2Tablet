using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using Touchpad2Tablet.Core.Diagnostics;

namespace Touchpad2Tablet.App;

internal static class GameDriverSetup
{
    public static async Task<int> RunAsync(string[] args)
    {
        try
        {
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
                using var package = File.OpenRead(script);
                using var expected = typeof(GameDriverSetup).Assembly.GetManifestResourceStream("TabletSetupScript");
                if (expected == null || !System.Security.Cryptography.SHA256.HashData(package)
                        .SequenceEqual(System.Security.Cryptography.SHA256.HashData(expected))) return 12057;
                var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,
                    @"WindowsPowerShell\v1.0\powershell.exe"))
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
                return DriverSetup.FromException(true, ex).Problem switch
                {
                    SetupProblem.Download => 20001,
                    SetupProblem.Verification => 20002,
                    SetupProblem.Timeout => 20003,
                    _ => 20004
                };
            }
        }
        catch (Exception) { return 1; }
    }
}
