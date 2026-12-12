using Touchpad2Tablet.Core.Diagnostics;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Runs the report's own cross-check from the command line, so the maintenance script and the unit tests share one
/// rule table instead of drifting apart.
/// </summary>
internal static class VerifyVerdictProbe
{
    public static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            Console.WriteLine("usage: Touchpad2Tablet.Diagnostics.exe verify-verdict <report.json>");
            return 2;
        }

        var path = args[0];
        if (!File.Exists(path))
        {
            Console.WriteLine($"FAIL: no such report: {path}");
            return 2;
        }

        var problems = ReportSelfCheck.Verify(File.ReadAllText(path));
        if (problems.Count == 0)
        {
            Console.WriteLine("PASS: every verdict matches the data it claims");
            return 0;
        }

        foreach (var problem in problems)
        {
            Console.WriteLine($"FAIL: {problem.Code}: {problem.Detail}");
        }

        Console.WriteLine($"FAIL: {problems.Count} verdict(s) do not match their data");
        return 1;
    }
}
