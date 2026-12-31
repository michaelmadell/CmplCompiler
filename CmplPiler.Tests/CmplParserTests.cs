using CmplPiler.Core;
using Xunit;

namespace CmplPiler.Tests;

public class CmplParserTests
{
    private const string ValidDirectYaml = """
        project_name: "demo"
        cmpl_version: "1.0"
        environment:
          BASE_FLAG: "-Wall"
          SHARED: "from-project"
        profiles:
          - name: "gcc-release"
            build_system: "direct"
            toolchain: "gcc"
            build_type: "Release"
            source_dir: "src"
            output_dir: "build/${project_name}"
            flags:
              - "${BASE_FLAG}"
              - "-DVALUE=${SHARED}"
        """;

    [Fact]
    public void ParseAndValidate_ValidDirectProject_Succeeds()
    {
        var project = CmplParser.Parse(ValidDirectYaml);
        CmplParser.Validate(project);

        Assert.Equal("demo", project.ProjectName);
        Assert.Single(project.Profiles);
        Assert.Equal("gcc-release", project.Profiles[0].Name);
        Assert.Equal("direct", project.Profiles[0].BuildSystem);
    }

    [Fact]
    public void Parse_EmptyDocument_ThrowsValidationException()
    {
        Assert.Throws<CmplValidationException>(() => CmplParser.Parse(""));
    }

    [Fact]
    public void Validate_MissingProjectName_Throws()
    {
        var project = CmplParser.Parse("""
            profiles:
              - name: "a"
                build_system: "dotnet"
                source_dir: "app.csproj"
            """);

        var ex = Assert.Throws<CmplValidationException>(() => CmplParser.Validate(project));
        Assert.Contains("project_name", ex.Message);
    }

    [Fact]
    public void Validate_EmptyProfiles_Throws()
    {
        var project = CmplParser.Parse("""
            project_name: "demo"
            profiles: []
            """);

        var ex = Assert.Throws<CmplValidationException>(() => CmplParser.Validate(project));
        Assert.Contains("profiles", ex.Message);
    }

    [Fact]
    public void Validate_DuplicateProfileNamesCaseInsensitive_Throws()
    {
        var project = CmplParser.Parse("""
            project_name: "demo"
            profiles:
              - name: "Release"
                build_system: "dotnet"
                source_dir: "app.csproj"
              - name: "release"
                build_system: "dotnet"
                source_dir: "app.csproj"
            """);

        var ex = Assert.Throws<CmplValidationException>(() => CmplParser.Validate(project));
        Assert.Contains("Duplicate profile name", ex.Message);
    }

    [Theory]
    [InlineData("bazel")]
    [InlineData("make")]
    public void Validate_UnknownBuildSystem_Throws(string badSystem)
    {
        var project = CmplParser.Parse($"""
            project_name: "demo"
            profiles:
              - name: "p1"
                build_system: "{badSystem}"
                source_dir: "src"
            """);

        var ex = Assert.Throws<CmplValidationException>(() => CmplParser.Validate(project));
        Assert.Contains("unknown build_system", ex.Message);
    }

    [Fact]
    public void Validate_InvalidArch_Throws()
    {
        var project = CmplParser.Parse("""
            project_name: "demo"
            profiles:
              - name: "win"
                build_system: "direct"
                toolchain: "msvc"
                arch: "riscv64"
                source_dir: "src"
                output_dir: "build"
            """);

        var ex = Assert.Throws<CmplValidationException>(() => CmplParser.Validate(project));
        Assert.Contains("unknown arch", ex.Message);
    }

    [Fact]
    public void Validate_InvalidBuildType_Throws()
    {
        var project = CmplParser.Parse("""
            project_name: "demo"
            profiles:
              - name: "app"
                build_system: "dotnet"
                build_type: "UltraFast"
                source_dir: "app.csproj"
            """);

        var ex = Assert.Throws<CmplValidationException>(() => CmplParser.Validate(project));
        Assert.Contains("unknown build_type", ex.Message);
    }

    [Fact]
    public void Validate_DirectMissingToolchainOrOutputDir_Throws()
    {
        var noToolchain = CmplParser.Parse("""
            project_name: "demo"
            profiles:
              - name: "p1"
                build_system: "direct"
                source_dir: "src"
                output_dir: "build"
            """);
        Assert.Throws<CmplValidationException>(() => CmplParser.Validate(noToolchain));

        var noOutput = CmplParser.Parse("""
            project_name: "demo"
            profiles:
              - name: "p1"
                build_system: "direct"
                toolchain: "gcc"
                source_dir: "src"
            """);
        Assert.Throws<CmplValidationException>(() => CmplParser.Validate(noOutput));
    }

    [Fact]
    public void Validate_CmakeMissingOutputDir_Throws()
    {
        var project = CmplParser.Parse("""
            project_name: "demo"
            profiles:
              - name: "cm"
                build_system: "cmake"
                source_dir: "."
            """);

        var ex = Assert.Throws<CmplValidationException>(() => CmplParser.Validate(project));
        Assert.Contains("output_dir", ex.Message);
    }

    [Fact]
    public void ExpandVariables_PrecedenceBuiltInsProfileProjectAndUnknownPreserved()
    {
        var project = CmplParser.Parse("""
            project_name: "hello"
            environment:
              SHARED: "project-val"
              ONLY_PROJECT: "proj-${project_name}"
            profiles:
              - name: "p1"
                build_system: "direct"
                toolchain: "gcc"
                source_dir: "src"
                output_dir: "${base_dir}/out/${project_name}"
                environment:
                  SHARED: "profile-val"
                  DERIVED: "${SHARED}-${ONLY_PROJECT}"
                flags:
                  - "-DSHARED=${SHARED}"
                  - "-DDERIVED=${DERIVED}"
                  - "-DKEEP=${UNSET_CMPL_TEST_TOKEN_999}"
            """);
        project.BaseDirectory = "/workspace/demo";

        CmplParser.ExpandVariables(project);
        var profile = project.Profiles[0];

        Assert.Equal("/workspace/demo/out/hello", profile.OutputDir);
        Assert.Equal("profile-val-proj-hello", profile.Environment!["DERIVED"]);
        Assert.Equal(
            ["-DSHARED=profile-val", "-DDERIVED=profile-val-proj-hello", "-DKEEP=${UNSET_CMPL_TEST_TOKEN_999}"],
            profile.Flags);
    }

    [Fact]
    public void LoadFile_ExpandsBuildTypeVariableBeforeValidation()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"cmpl-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string cmplPath = Path.Combine(tempDir, "test.cmpl");
            File.WriteAllText(cmplPath, """
                project_name: "demo"
                environment:
                  CFG: "Release"
                profiles:
                  - name: "p1"
                    build_system: "dotnet"
                    build_type: "${CFG}"
                    source_dir: "app.csproj"
                """);

            var project = CmplParser.LoadFile(cmplPath);
            Assert.Equal("Release", project.Profiles[0].BuildType);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void ResolveInheritance_MultiLevelOverridesListsAndEnvironment()
    {
        var project = CmplParser.Parse("""
            project_name: "demo"
            profiles:
              - name: "base"
                build_system: "direct"
                toolchain: "gcc"
                build_type: "Release"
                source_dir: "src"
                sources: ["a.cpp"]
                output_dir: "build/base"
                use_response_file: true
                include_dirs: ["inc/common"]
                defines: ["COMMON=1"]
                flags: ["-Wall"]
                environment:
                  A: "from-base"
                  B: "from-base"
              - name: "mid"
                extends: "base"
                flags: ["-O2"]
                environment:
                  B: "from-mid"
              - name: "leaf"
                extends: "mid"
                build_type: "Debug"
                output_dir: "build/leaf"
                output_name: "leaf-bin"
                use_response_file: false
                sources: ["leaf.cpp"]
                flags: ["-g"]
                defines: ["LEAF=1"]
                environment:
                  C: "from-leaf"
            """);

        CmplParser.ResolveInheritance(project);
        CmplParser.Validate(project);

        var leaf = project.Profiles.Single(p => p.Name == "leaf");
        Assert.Equal("direct", leaf.BuildSystem);
        Assert.Equal("gcc", leaf.Toolchain);
        Assert.Equal("Debug", leaf.BuildType);
        Assert.Equal("src", leaf.SourceDir);
        Assert.Equal("build/leaf", leaf.OutputDir);
        Assert.Equal("leaf-bin", leaf.OutputName);
        Assert.False(leaf.UseResponseFile);
        Assert.Equal(["leaf.cpp"], leaf.Sources);
        Assert.Equal(["inc/common"], leaf.IncludeDirs);
        Assert.Equal(["COMMON=1", "LEAF=1"], leaf.Defines);
        Assert.Equal(["-Wall", "-O2", "-g"], leaf.Flags);
        Assert.Equal("from-base", leaf.Environment!["A"]);
        Assert.Equal("from-mid", leaf.Environment!["B"]);
        Assert.Equal("from-leaf", leaf.Environment!["C"]);

        var mid = project.Profiles.Single(p => p.Name == "mid");
        Assert.True(mid.UseResponseFile);
        Assert.Equal(["a.cpp"], mid.Sources);
    }

    [Fact]
    public void ResolveInheritance_UnknownParent_ThrowsValidationException()
    {
        var project = CmplParser.Parse("""
            project_name: "demo"
            profiles:
              - name: "child"
                extends: "nonexistent"
                output_dir: "out"
            """);

        var ex = Assert.Throws<CmplValidationException>(() => CmplParser.ResolveInheritance(project));
        Assert.Contains("unknown profile 'nonexistent'", ex.Message);
    }

    [Fact]
    public void ResolveInheritance_CircularChain_ThrowsValidationException()
    {
        var project = CmplParser.Parse("""
            project_name: "demo"
            profiles:
              - name: "a"
                extends: "b"
              - name: "b"
                extends: "a"
            """);

        var ex = Assert.Throws<CmplValidationException>(() => CmplParser.ResolveInheritance(project));
        Assert.Contains("Circular profile inheritance", ex.Message);
    }

    [Fact]
    public void ResolveInheritance_SelfReference_ThrowsValidationException()
    {
        var project = CmplParser.Parse("""
            project_name: "demo"
            profiles:
              - name: "loop"
                extends: "loop"
            """);

        var ex = Assert.Throws<CmplValidationException>(() => CmplParser.ResolveInheritance(project));
        Assert.Contains("Circular profile inheritance", ex.Message);
    }

    [Fact]
    public void ResolveExecutionOrder_DiamondDependenciesDeduplicatedTopologically()
    {
        var project = CmplParser.Parse("""
            project_name: "dag"
            profiles:
              - name: "common"
                build_system: "dotnet"
                source_dir: "Common.csproj"
              - name: "lib-a"
                build_system: "dotnet"
                source_dir: "LibA.csproj"
                depends_on: ["common"]
              - name: "lib-b"
                build_system: "dotnet"
                source_dir: "LibB.csproj"
                depends_on: ["common"]
              - name: "app"
                build_system: "dotnet"
                source_dir: "App.csproj"
                depends_on: ["lib-a", "lib-b"]
            """);

        CmplParser.Validate(project);
        var app = project.Profiles.Single(p => p.Name == "app");
        var order = CmplParser.ResolveExecutionOrder(project, [app]).Select(p => p.Name).ToList();

        Assert.Equal(["common", "lib-a", "lib-b", "app"], order);
    }

    [Fact]
    public void Validate_UnknownOrCircularDependsOn_ThrowsValidationException()
    {
        var unknownDep = CmplParser.Parse("""
            project_name: "dag"
            profiles:
              - name: "app"
                build_system: "dotnet"
                source_dir: "App.csproj"
                depends_on: ["missing"]
            """);

        var ex1 = Assert.Throws<CmplValidationException>(() => CmplParser.Validate(unknownDep));
        Assert.Contains("depends_on unknown profile 'missing'", ex1.Message);

        var cyclicDep = CmplParser.Parse("""
            project_name: "dag"
            profiles:
              - name: "a"
                build_system: "dotnet"
                source_dir: "A.csproj"
                depends_on: ["b"]
              - name: "b"
                build_system: "dotnet"
                source_dir: "B.csproj"
                depends_on: ["a"]
            """);

        var ex2 = Assert.Throws<CmplValidationException>(() => CmplParser.Validate(cyclicDep));
        Assert.Contains("Circular profile dependency", ex2.Message);
    }
}
