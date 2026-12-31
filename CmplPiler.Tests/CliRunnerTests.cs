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
