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
}
