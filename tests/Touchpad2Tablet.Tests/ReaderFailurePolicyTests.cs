using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Losing the hotkey or the optional hook must cost that feature only; losing the window or the Raw Input
/// registration must fail loudly. This guard keeps a new <c>throw</c> from quietly landing in the wrong column,
/// which is exactly how "another program owns Ctrl+Alt+F12" once became "no pen at all".
/// </summary>
public class ReaderFailurePolicyTests
{
    private static readonly string[] FatalThrows =
    {
        "RegisterClass",
        "CreateWindowEx",
        "RegisterRawInputDevices",
        "GetMessage"
    };

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string RunBody()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryRoot(),
            "src", "Touchpad2Tablet.TouchpadInput", "TouchpadNative.cs"));

        var start = source.IndexOf("void Run()", StringComparison.Ordinal);
        Assert.True(start > 0, "Run() was not found");

        // the body ends at the matching closing brace of the method; take a generous slice and cut at "catch"
        var slice = source.Substring(start, Math.Min(4000, source.Length - start));
        var catchIndex = slice.IndexOf("catch (Exception ex)", StringComparison.Ordinal);
        return catchIndex > 0 ? slice[..catchIndex] : slice;
    }

    [Fact]
    public void EveryThrowInTheReaderIsADeclaredFatalCase()
    {
        var body = RunBody();

        var thrown = Regex.Matches(body, "throw new (\\w+)")
            .Select(match => match.Groups[1].Value)
            .ToList();

        Assert.NotEmpty(thrown);

        // each throw has to sit next to one of the fatal calls; check the surrounding text
        var statements = body.Split("throw new", StringSplitOptions.RemoveEmptyEntries);
        var undeclared = new List<string>();

        for (var i = 1; i < statements.Length; i++)
        {
            var context = statements[i - 1];
            var tail = context.Length > 600 ? context[^600..] : context;
            if (!FatalThrows.Any(fatal => tail.Contains(fatal, StringComparison.Ordinal)))
                undeclared.Add(tail.Replace("\r", " ").Replace("\n", " ").Trim());
        }

        Assert.True(undeclared.Count == 0,
            "these throws are not next to a declared fatal call (decide whether they should be fatal): "
            + string.Join(" | ", undeclared));
    }

    [Fact]
    public void TheSurvivableFailuresDoNotThrow()
    {
        var body = RunBody();

        // the hotkey and the optional hook must record instead of throw
        Assert.Contains("HotkeyRegistered = false", body, StringComparison.Ordinal);
        Assert.Contains("HookInstalled = false", body, StringComparison.Ordinal);
    }
}
