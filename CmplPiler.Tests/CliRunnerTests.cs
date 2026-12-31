using CmplPiler.Cli;
using Xunit;

namespace CmplPiler.Tests;

public class CliRunnerTests
{
    [Fact]
    public void ShouldUseColor_RespectsRedirectionAndNoColor()
    {
        Assert.False(CliRunner.ShouldUseColor(isOutputRedirected: true, noColorEnv: ""));
        Assert.False(CliRunner.ShouldUseColor(isOutputRedirected: false, noColorEnv: "1"));
        Assert.True(CliRunner.ShouldUseColor(isOutputRedirected: false, noColorEnv: ""));
    }

    [Fact]
    public void BuildBanners_OmitAnsiEscapesWhenColorDisabled()
    {
        string okPlain = CliRunner.BuildSucceeded(useColor: false);
        string failPlain = CliRunner.BuildFailed(7, useColor: false);

        Assert.DoesNotContain("\u001b", okPlain, StringComparison.Ordinal);
        Assert.DoesNotContain("\u001b", failPlain, StringComparison.Ordinal);
        Assert.Contains("BUILD SUCCEEDED", okPlain, StringComparison.Ordinal);
        Assert.Contains("BUILD FAILED", failPlain, StringComparison.Ordinal);
        Assert.Contains("7", failPlain, StringComparison.Ordinal);

        string okColor = CliRunner.BuildSucceeded(useColor: true);
        Assert.Contains("\u001b", okColor, StringComparison.Ordinal);

        string timedOk = CliRunner.BuildSucceeded(useColor: false, elapsed: TimeSpan.FromSeconds(1.25));
        Assert.Contains("ELAPSED: 1.25s", timedOk, StringComparison.Ordinal);

        string timedFail = CliRunner.BuildFailed(2, useColor: false, elapsed: TimeSpan.FromSeconds(75.5));
        Assert.Contains("ELAPSED: 1m 15.5s", timedFail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_VersionReturnsZero()
    {
        Assert.Equal(0, await CliRunner.RunAsync(["--version"]));
        Assert.Equal(0, await CliRunner.RunAsync(["-v"]));
    }

    [Fact]
    public void DiscoverProjectFile_HandlesNoneSingleAndMultiple()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"cmpl-discover-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var (nonePath, noneErr) = CliRunner.DiscoverProjectFile(tempDir);
            Assert.Null(nonePath);
            Assert.Contains("No .cmpl file", noneErr);

            string first = Path.Combine(tempDir, "alpha.cmpl");
            File.WriteAllText(first, "");
            var (onePath, oneErr) = CliRunner.DiscoverProjectFile(tempDir);
            Assert.Equal(first, onePath);
            Assert.Null(oneErr);

            File.WriteAllText(Path.Combine(tempDir, "beta.cmpl"), "");
            var (multiPath, multiErr) = CliRunner.DiscoverProjectFile(tempDir);
            Assert.Null(multiPath);
            Assert.Contains("Multiple .cmpl files", multiErr);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_AutoDiscoversSingleCmplAndSupportsAllAndCleanDryRun()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"cmpl-autodiscover-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            File.WriteAllText(Path.Combine(tempDir, "app.cmpl"), """
                project_name: "app"
                profiles:
                  - name: "first"
                    build_system: "dotnet"
                    source_dir: "App.csproj"
                    output_dir: "out/first"
                  - name: "second"
                    extends: "first"
                    output_dir: "out/second"
                """);

            Assert.Equal(0, await CliRunner.RunAsync(["--list"], tempDir));
            Assert.Equal(0, await CliRunner.RunAsync(["--all", "--dry-run"], tempDir));
            Assert.Equal(0, await CliRunner.RunAsync(["--all", "--clean", "--dry-run"], tempDir));
            Assert.Equal(1, await CliRunner.RunAsync(["--all", "-p", "first"], tempDir));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_HelpReturnsZero()
    {
        int code = await CliRunner.RunAsync(["--help"]);
        Assert.Equal(0, code);
    }

    [Fact]
    public async Task RunAsync_UnknownFlagReturnsOne()
    {
        int code = await CliRunner.RunAsync(["--not-a-real-flag"]);
        Assert.Equal(1, code);
    }

    [Fact]
    public async Task RunAsync_ListAndDryRunOnTempFile_ReturnsZero()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"cmpl-cli-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string cmplPath = Path.Combine(tempDir, "sample.cmpl");
            File.WriteAllText(cmplPath, """
                project_name: "sample"
                profiles:
                  - name: "p1"
                    build_system: "dotnet"
                    source_dir: "Sample.csproj"
                """);

            Assert.Equal(0, await CliRunner.RunAsync([cmplPath, "--list"]));
            Assert.Equal(0, await CliRunner.RunAsync([cmplPath, "-p", "p1", "--dry-run"]));
            Assert.Equal(1, await CliRunner.RunAsync([cmplPath, "-p", "missing"]));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
