using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The evidence probes are only worth something if they compile the code that ships. One of them was quietly
/// building the upstream decoder instead of the patched one, so its results described a program nobody runs.
/// </summary>
public class ProbeReferenceTests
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
    public void NoProbeCompilesSourcesFromOutsideSrc()
    {
        var tools = Path.Combine(RepositoryRoot(), "tools");
        var offenders = new List<string>();

        foreach (var project in Directory.GetFiles(tools, "*.csproj", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(project);

            foreach (Match match in Regex.Matches(text, "<Compile Include=\"([^\"]+)\""))
            {
                var include = match.Groups[1].Value.Replace('\\', '/');
                var fromSource = include.Contains("/src/");

                // test fixtures and generated files inside tools/ are fine; sources from the real projects are not
                if (!fromSource)
                    offenders.Add($"{Path.GetFileName(project)}: {include}");
            }
        }

        Assert.True(offenders.Count == 0,
            "these probes compile sources that are not the shipped ones: " + string.Join(", ", offenders));
    }

    [Fact]
    public void TheDiagnosticsProbeReferencesTheTouchpadInputProject()
    {
        var project = File.ReadAllText(Path.Combine(RepositoryRoot(),
            "tools", "Touchpad2Tablet.Diagnostics", "Touchpad2Tablet.Diagnostics.csproj"));

        Assert.Contains("Touchpad2Tablet.TouchpadInput.csproj", project, StringComparison.Ordinal);
    }
}
