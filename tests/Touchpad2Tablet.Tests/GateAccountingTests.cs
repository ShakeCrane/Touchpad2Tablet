using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// "gate-unexplained" fires when the mouse gate suppressed more messages than its named reasons account for. That
/// only stays true if every reason that can suppress has a counter of its own - so adding a suppression path
/// without one must break the build rather than quietly produce a false alarm (or a silent blind spot).
/// </summary>
public class GateAccountingTests
{
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    [Fact]
    public void EverySuppressingReasonHasItsOwnCounter()
    {
        var policy = File.ReadAllText(Path.Combine(RepositoryRoot(),
            "src", "Touchpad2Tablet.Core", "Input", "MouseGatePolicy.cs"));
        var gate = File.ReadAllText(Path.Combine(RepositoryRoot(),
            "src", "Touchpad2Tablet.Core", "Input", "NativeMouseGate.cs"));

        // reasons the policy can return together with "suppress": new(true, MouseGateReason.X)
        var suppressing = Regex.Matches(policy, @"new\(\s*true\s*,\s*MouseGateReason\.(\w+)")
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .ToList();

        Assert.NotEmpty(suppressing);

        var missing = suppressing
            .Where(reason => !Regex.IsMatch(gate, @"case\s+MouseGateReason\." + reason + @"\s*:"))
            .ToList();

        Assert.True(missing.Count == 0,
            "these suppression reasons have no counter of their own: " + string.Join(", ", missing));
    }

    [Fact]
    public void TheTotalSuppressedCounterIsIncrementedForEverySuppression()
    {
        var gate = File.ReadAllText(Path.Combine(RepositoryRoot(),
            "src", "Touchpad2Tablet.Core", "Input", "NativeMouseGate.cs"));

        // the total has to be incremented on the same path that returns "handled", otherwise the sum of the
        // named reasons can exceed it and "gate-unexplained" would never fire
        Assert.Contains("Interlocked.Increment(ref _suppressed);", gate, StringComparison.Ordinal);
        Assert.Contains("return new IntPtr(1);", gate, StringComparison.Ordinal);
    }
}
