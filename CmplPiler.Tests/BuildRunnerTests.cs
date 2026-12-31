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

    [Fact]
    public async Task CleanAsync_RemovesOutputDirAndBlocksCleaningBaseDir()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"cmpl-clean-{Guid.NewGuid():N}");
        string outDir = Path.Combine(tempDir, "build", "release");
        Directory.CreateDirectory(outDir);
        File.WriteAllText(Path.Combine(outDir, "artifact.bin"), "data");
        try
        {
            var project = new CmplProject { ProjectName = "clean-test", BaseDirectory = tempDir };
            var profile = new CmplProfile
            {
                Name = "rel",
                BuildSystem = "dotnet",
                SourceDir = "App.csproj",
                OutputDir = "build/release"
            };

            var runner = new BuildRunner();
            int code = await runner.CleanAsync(project, profile);
            Assert.Equal(0, code);
            Assert.False(Directory.Exists(outDir));

            var unsafeProfile = new CmplProfile
            {
                Name = "unsafe",
                BuildSystem = "dotnet",
                SourceDir = "App.csproj",
                OutputDir = "."
            };
            await Assert.ThrowsAsync<CmplValidationException>(() => runner.CleanAsync(project, unsafeProfile));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task CleanAsync_RunsCustomCleanHooksWhenConfigured()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"cmpl-clean-hook-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var project = new CmplProject { ProjectName = "hook-clean", BaseDirectory = tempDir };
            var profile = new CmplProfile
            {
                Name = "custom",
                BuildSystem = "dotnet",
                SourceDir = "App.csproj",
                OutputDir = "out",
                Clean = ["echo custom-clean-ran"]
            };

            var lines = new List<string>();
            var runner = new BuildRunner();
            runner.OutputReceived += lines.Add;

            int code = await runner.CleanAsync(project, profile);
            Assert.Equal(0, code);
            Assert.Contains(lines, l => l.Trim() == "custom-clean-ran");
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
