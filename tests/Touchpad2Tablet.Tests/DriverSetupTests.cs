using System;
using System.IO;
using System.Net.Http;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class DriverSetupTests
{
    [Theory]
    [InlineData(false, false, 20004, SetupProblem.Installer)]
    [InlineData(true, false, 20005, SetupProblem.Reboot)]
    [InlineData(false, true, 13, SetupProblem.Conflict)]
    public void RecheckAfterSuccessfulDevconPreservesTheActualPenState(
        bool installed, bool conflict, int code, SetupProblem problem)
    {
        Assert.Null(DriverSetup.VerifyPen(true, true, false));
        var failure = DriverSetup.VerifyPen(false, installed, conflict);
        Assert.Equal(code, failure!.PenResultCode);
        var restored = DriverSetup.FromArguments([$"--setup-result={code}"]);
        Assert.Equal(problem, restored!.Problem);
        if (!conflict) Assert.Equal(!installed, restored.CanRetryPen);
    }

    [Theory]
    [InlineData(12029, SetupProblem.Download)]
    [InlineData(12057, SetupProblem.Verification)]
    [InlineData(3010, SetupProblem.Reboot)]
    [InlineData(2, SetupProblem.Installer)]
    public void TabletFailureCarriesOnlyStageAndExitCode(int exit, SetupProblem problem)
    {
        var failure = DriverSetup.FromTabletExit(exit);
        Assert.Equal(problem, failure.Problem);
        var url = Uri.UnescapeDataString(failure.IssueUrl(new Version(1,2), 26100));
        Assert.EndsWith($"T2T 1.2 | Windows build 26100 | USB-IP | {problem} | exit={exit}", url);
    }

    [Theory]
    [InlineData(true, true, true, false, 0)]
    [InlineData(false, false, false, false, 12)]
    [InlineData(false, true, true, false, 10)]
    [InlineData(true, false, false, false, 11)]
    [InlineData(false, false, false, true, 10)]
    [InlineData(true, false, false, true, 13)]
    [InlineData(true, false, true, false, 20005)]
    public void OnlyPrepareMissingDrivers(bool tablet, bool pen, bool installed, bool conflict, int expected)
        => Assert.Equal(expected, DriverSetup.Plan(tablet, pen, installed, conflict));

    [Theory]
    [InlineData(1, SetupProblem.Reboot, 20006)]
    [InlineData(2, SetupProblem.Installer, 20007)]
    [InlineData(3, SetupProblem.Installer, 20008)]
    public void DevconStatusSurvivesFirstLaunchAndIssueDraft(int exit, SetupProblem problem, int code)
    {
        var result = DriverSetup.FromDevconExit(exit);
        Assert.Equal(new DriverSetup(true, problem, exit), result);
        Assert.Equal(code, result!.PenResultCode);
        var restored = DriverSetup.FromArguments([$"--setup-result={code}"]);
        Assert.Equal(result, restored);
        Assert.Equal(exit == 2, restored!.CanRetryPen);
        var draft = Uri.UnescapeDataString(restored!.IssueUrl(new Version(1, 2), 26100));
        Assert.EndsWith($"VMulti | {problem} | exit={exit}", draft);
        Assert.DoesNotContain("USB-IP", draft);
    }

    [Fact]
    public void OnlyDevconOneRequestsRestart()
    {
        Assert.Null(DriverSetup.FromDevconExit(0));
        Assert.Equal(SetupProblem.Installer, DriverSetup.FromDevconExit(-1)!.Problem);
        Assert.Equal(SetupProblem.Installer, DriverSetup.FromTabletExit(1).Problem);
        Assert.Equal(20005, new DriverSetup(true, SetupProblem.Reboot).PenResultCode);
    }

    [Fact]
    public void NoRetryOnDeclinedElevation()
    {
        Assert.Null(DriverSetup.FromArguments(["--setup-result=1223"]));
        Assert.Equal(new DriverSetup(true, SetupProblem.Download), DriverSetup.FromArguments(["--setup-result=20001"]));
    }

    [Theory]
    [InlineData(20005, "VMulti | Reboot")]
    [InlineData(13, "VMulti | Conflict")]
    [InlineData(3010, "USB-IP | Reboot")]
    public void SetupDraftStaysMinimalWhenNoInstallActionIsAvailable(int code, string status)
    {
        var failure = DriverSetup.FromArguments([$"--setup-result={code}"]);
        Assert.NotNull(failure);
        var url = Uri.UnescapeDataString(failure.IssueUrl(new Version(1,2), 26100));
        Assert.Contains(status, url);
        Assert.DoesNotContain("PTP", url);
        Assert.DoesNotContain("osu", url);
        Assert.DoesNotContain("Whitelist", url);
    }

    [Fact]
    public void PenFailureNeverIncludesExceptionText()
    {
        const string secret = @"C:\Users\Private\driver.zip";
        foreach (var (error, problem) in new (Exception, SetupProblem)[]
        {
            (new HttpRequestException(secret), SetupProblem.Download),
            (new OperationCanceledException(secret), SetupProblem.Timeout),
            (new InvalidDataException(secret), SetupProblem.Verification),
            (new Exception(secret), SetupProblem.Installer)
        })
        {
            var failure = DriverSetup.FromException(true, error);
            Assert.Equal(problem, failure.Problem);
            var url = Uri.UnescapeDataString(failure.IssueUrl(new Version(1,2), 26100));
            Assert.DoesNotContain("Private", url + failure.Advice);
            Assert.EndsWith($"T2T 1.2 | Windows build 26100 | VMulti | {problem}", url);
        }
    }
}
