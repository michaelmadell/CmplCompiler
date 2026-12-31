using CmplPiler.Core;
using Xunit;

namespace CmplPiler.Tests;

public class CommandGeneratorTests
{
    [Fact]
    public void GenerateTasks_DotnetBuildAndPublish_FormatsExpectedArguments()
    {
        string baseDir = Path.Combine(Path.GetTempPath(), "cmpl-gen-dotnet");
        var project = new CmplProject { ProjectName = "app", BaseDirectory = baseDir };

        var buildProfile = new CmplProfile
        {
            Name = "dbg",
            BuildSystem = "dotnet",
            BuildType = "Debug",
            SourceDir = "App/App.csproj",
            OutputDir = "out/dbg",
            Flags = ["--no-restore"]
        };

        var buildTasks = CommandGenerator.GenerateTasks(project, buildProfile);
        Assert.Single(buildTasks);
        Assert.Equal("dotnet", buildTasks[0].Command);
        Assert.StartsWith("build ", buildTasks[0].Arguments);
        Assert.Contains("-c Debug", buildTasks[0].Arguments);
        Assert.Contains("-o \"", buildTasks[0].Arguments);
        Assert.Contains("--no-restore", buildTasks[0].Arguments);

        var publishProfile = new CmplProfile
        {
            Name = "pub",
            BuildSystem = "dotnet",
            DotnetPublish = true,
            BuildType = "Release",
            SourceDir = "App/App.csproj"
        };

        var publishTasks = CommandGenerator.GenerateTasks(project, publishProfile);
        Assert.Single(publishTasks);
        Assert.StartsWith("publish ", publishTasks[0].Arguments);
        Assert.Contains("-c Release", publishTasks[0].Arguments);
    }

    [Fact]
    public void GenerateTasks_Cmake_GeneratesConfigureAndBuildSteps()
    {
        string baseDir = Path.Combine(Path.GetTempPath(), "cmpl-gen-cmake");
        var project = new CmplProject { ProjectName = "native", BaseDirectory = baseDir };
        var profile = new CmplProfile
        {
            Name = "cm",
            BuildSystem = "cmake",
            BuildType = "RelWithDebInfo",
            SourceDir = ".",
            OutputDir = "build/cm",
            Defines = ["BUILD_TESTS=ON"],
            Flags = ["-G Ninja"]
        };

        var tasks = CommandGenerator.GenerateTasks(project, profile);
        Assert.Equal(2, tasks.Count);
        Assert.Equal("cmake", tasks[0].Command);
        Assert.Contains("-DCMAKE_BUILD_TYPE=RelWithDebInfo", tasks[0].Arguments);
        Assert.Contains("-DBUILD_TESTS=ON", tasks[0].Arguments);
        Assert.Contains("-G Ninja", tasks[0].Arguments);

        Assert.Equal("cmake", tasks[1].Command);
        Assert.Contains("--build \"", tasks[1].Arguments);
        Assert.Contains("--config RelWithDebInfo", tasks[1].Arguments);
    }

    [Fact]
    public void GenerateTasks_PreAndPostBuildWrapMainTask()
    {
        string baseDir = Path.Combine(Path.GetTempPath(), "cmpl-gen-hooks");
        var project = new CmplProject { ProjectName = "hooks", BaseDirectory = baseDir };
        var profile = new CmplProfile
        {
            Name = "p1",
            BuildSystem = "dotnet",
            SourceDir = "App.csproj",
            PreBuild = ["echo before"],
            PostBuild = ["echo after1", "echo after2"]
        };

        var tasks = CommandGenerator.GenerateTasks(project, profile);
        Assert.Equal(4, tasks.Count);
        Assert.Contains("echo before", tasks[0].ToString());
        Assert.Equal("dotnet", tasks[1].Command);
        Assert.Contains("echo after1", tasks[2].ToString());
        Assert.Contains("echo after2", tasks[3].ToString());
    }

    [Fact]
    public void GenerateTasks_DirectCustomCompilerWithSpaces_QuotesExecutablePath()
    {
        string baseDir = Path.Combine(Path.GetTempPath(), "cmpl-gen-custom");
        var project = new CmplProject { ProjectName = "hello", BaseDirectory = baseDir };
        var profile = new CmplProfile
        {
            Name = "custom",
            BuildSystem = "direct",
            Toolchain = @"C:\Program Files\My Compiler\bin\g++.exe",
            SourceDir = "src",
            OutputDir = "out",
            Sources = ["main.cpp"]
        };

        var tasks = CommandGenerator.GenerateTasks(project, profile);
        Assert.Single(tasks);
        Assert.Contains("\"C:\\Program Files\\My Compiler\\bin\\g++.exe\"", tasks[0].ToString());
    }

    [Fact]
    public void GenerateTasks_DirectUseResponseFile_CreatesRspMetadata()
    {
        string baseDir = Path.Combine(Path.GetTempPath(), "cmpl-gen-rsp");
        var project = new CmplProject { ProjectName = "hello", BaseDirectory = baseDir };
        var profile = new CmplProfile
        {
            Name = "gcc-rsp",
            BuildSystem = "direct",
            Toolchain = "gcc",
            SourceDir = "src",
            OutputDir = "out",
            Sources = ["main.cpp"],
            Defines = ["FOO=1"],
            Flags = ["-O2"],
            UseResponseFile = true
        };

        var tasks = CommandGenerator.GenerateTasks(project, profile);
        var task = Assert.Single(tasks);
        Assert.NotNull(task.ResponseFilePath);
        Assert.EndsWith("hello.rsp", task.ResponseFilePath);
        Assert.NotNull(task.ResponseFileContent);
        Assert.Contains("-O2", task.ResponseFileContent);
        Assert.Contains("-DFOO=1", task.ResponseFileContent);
        Assert.Contains($"@\"{task.ResponseFilePath}\"", task.ToString());
    }

    [Fact]
    public void GenerateTasks_DirectRecursiveGlob_ResolvesMatchingFiles()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"cmpl-glob-{Guid.NewGuid():N}");
        string srcSub = Path.Combine(tempDir, "src", "nested");
        Directory.CreateDirectory(srcSub);
        try
        {
            string f1 = Path.Combine(tempDir, "src", "a.cpp");
            string f2 = Path.Combine(srcSub, "b.cpp");
            string ignored = Path.Combine(srcSub, "c.txt");
            File.WriteAllText(f1, "");
            File.WriteAllText(f2, "");
            File.WriteAllText(ignored, "");

            var project = new CmplProject { ProjectName = "globtest", BaseDirectory = tempDir };
            var profile = new CmplProfile
            {
                Name = "gcc",
                BuildSystem = "direct",
                Toolchain = "gcc",
                SourceDir = "src",
                OutputDir = "build",
                Sources = ["**/*.cpp"]
            };

            var task = Assert.Single(CommandGenerator.GenerateTasks(project, profile));
            string cmd = task.ToString();
            Assert.Contains(f1, cmd);
            Assert.Contains(f2, cmd);
            Assert.DoesNotContain(ignored, cmd);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void GenerateTasks_DirectOutputName_OverridesProjectNameForBinaryAndRsp()
    {
        string baseDir = Path.Combine(Path.GetTempPath(), "cmpl-gen-outname");
        var project = new CmplProject { ProjectName = "suite", BaseDirectory = baseDir };
        var profile = new CmplProfile
        {
            Name = "tool",
            BuildSystem = "direct",
            Toolchain = "gcc",
            SourceDir = "src",
            OutputDir = "out",
            OutputName = "custom-tool",
            Sources = ["tool.cpp"],
            UseResponseFile = true
        };

        var task = Assert.Single(CommandGenerator.GenerateTasks(project, profile));
        Assert.EndsWith("custom-tool.rsp", task.ResponseFilePath);
        Assert.Contains("custom-tool", task.ResponseFileContent);
        Assert.DoesNotContain("suite.exe", task.ResponseFileContent);
    }
}
