using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Every verdict can name an action. If the window has no label for that action, the hint silently loses its
/// button - the player reads "点下面的按钮" and there is no button. This keeps the two lists equal.
/// </summary>
public class VerdictActionCoverageTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string[] DefinedActions()
    {
        var source = Directory.GetFiles(Path.Combine(Root(), "src", "Touchpad2Tablet.Core"), "*.cs",
            SearchOption.AllDirectories)
            .Select(File.ReadAllText)
            .FirstOrDefault(text => text.Contains("public static class Actions", StringComparison.Ordinal));

        Assert.NotNull(source);

        // only the Actions class: the analyser defines its own severity constants in the same file
        var start = source!.IndexOf("public static class Actions", StringComparison.Ordinal);
        var end = source.IndexOf("public static class", start + 10, StringComparison.Ordinal);
        Assert.True(end > start, "the Actions class does not end");

        return Regex.Matches(source[start..end], "public const string \\w+ = \"([^\"]+)\";")
            .Select(match => match.Groups[1].Value)
            .ToArray();
    }

    [Fact]
    public void EveryDefinedActionHasALabelInTheWindow()
    {
        var window = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));

        var coreFactory = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.Core", "Diagnostics",
            "DiagnosticAnalyzer.cs"));
        var combined = window + coreFactory;

        var missing = DefinedActions()
            .Where(action => !combined.Contains(ActionConstantFor(action), StringComparison.Ordinal))
            .ToList();

        Assert.True(missing.Count == 0,
            "these action ids have no label in UpdateLiveHint, so their verdict shows no button: "
            + string.Join(", ", missing));
    }

    [Fact]
    public void EveryActionIsAlsoHandledWhenClicked()
    {
        // the click handler switches on the same ids; a label without a handler is a dead button
        var window = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));

        var handlerStart = window.IndexOf("private void LiveHintAction_Click(", StringComparison.Ordinal);
        Assert.True(handlerStart > 0, "LiveHintAction_Click was not found");

        var end = window.IndexOf("\n    private ", handlerStart + 1, StringComparison.Ordinal);
        Assert.True(end > handlerStart);
        var body = window[handlerStart..end];

        var missing = DefinedActions()
            .Where(action => !body.Contains(ActionConstantFor(action), StringComparison.Ordinal))
            .ToList();

        Assert.True(missing.Count == 0,
            "these action ids have a label but no click handler: " + string.Join(", ", missing));
    }

    /// <summary>"resume-input" is <c>ResumeInput</c> in code.</summary>
    private static string ActionConstantFor(string id) =>
        string.Concat(id.Split('-').Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
}
