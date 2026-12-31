using CmplPiler.Core;
using Xunit;

namespace CmplPiler.Tests;

public class BuildRunnerTests
{
    [Fact]
    public async Task RunAsync_StreamsAllOutputAndMergesProfileOverProjectEnv()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"cmpl-runner-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string echoCmd = OperatingSystem.IsWindows()
                ? "echo %CMPL_TEST_VAR%"
                : "echo $CMPL_TEST_VAR";
            string failExitCmd = OperatingSystem.IsWindows()
                ? "exit /b 42"
                : "exit 42";

            var project = new CmplProject
            {
                ProjectName = "runner-test",
                BaseDirectory = tempDir,
                Environment = new Dictionary<string, string>
                {
                    ["CMPL_TEST_VAR"] = "from-project"
                }
            };

            var profile = new CmplProfile
            {
                Name = "env-override",
                BuildSystem = "dotnet",
                SourceDir = "does-not-run.csproj",
                OutputDir = "out",
                Environment = new Dictionary<string, string>
                {
                    ["CMPL_TEST_VAR"] = "from-profile"
                },
                PreBuild = [echoCmd, failExitCmd],
                PostBuild = ["echo should-not-run"]
            };

            var lines = new List<string>();
            var runner = new BuildRunner();
            runner.OutputReceived += line => lines.Add(line);

            int exitCode = await runner.RunAsync(project, profile);

            Assert.Equal(42, exitCode);
            Assert.Contains(lines, l => l.Trim() == "from-profile");
            Assert.DoesNotContain(lines, l => l.Contains("should-not-run"));
            Assert.True(Directory.Exists(Path.Combine(tempDir, "out")));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
