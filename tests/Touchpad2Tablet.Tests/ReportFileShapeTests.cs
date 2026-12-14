using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// ReportServices.cs used to hold seven types: five data models and two services. One file, one job is easier to
/// navigate, and the split is only useful if the models do not creep back.
/// </summary>
public class ReportFileShapeTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    [Fact]
    public void TheModelsLiveInTheirOwnFile()
    {
        var models = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "ReportModels.cs"));

        Assert.Contains("record DiagnosticRuntime", models, StringComparison.Ordinal);
        Assert.Contains("record struct PublishedSample", models, StringComparison.Ordinal);
        Assert.Contains("RegistrationSnapshot", models, StringComparison.Ordinal);
        Assert.Contains("record DiscoverySnapshot", models, StringComparison.Ordinal);
        Assert.Contains("record DiagnosticDiagnoseSample", models, StringComparison.Ordinal);
    }

    [Fact]
    public void TheServicesFileHasNoModelsLeft()
    {
        var services = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "ReportServices.cs"));

        Assert.DoesNotContain("record DiagnosticRuntime", services);
        Assert.DoesNotContain("record struct PublishedSample", services);

        // the two services stay together: one writes the file, the other decides where it goes
        Assert.Contains("DiagnosticReportService", services, StringComparison.Ordinal);
        Assert.Contains("ReportSubmissionService", services, StringComparison.Ordinal);
    }

    [Fact]
    public void BothFilesStaySmallerThanTheFileTheyCameFrom()
    {
        var models = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "ReportModels.cs"));
        var services = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "ReportServices.cs"));

        // the old file was ~525 lines; neither half should approach that on its own
        Assert.True(models.Split('\n').Length < 200, "ReportModels.cs grew back");
        Assert.True(services.Split('\n').Length < 450, "ReportServices.cs grew back");
    }
}
