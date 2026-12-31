using CmplPiler.Core;
using Xunit;

namespace CmplPiler.Tests;

public class CmplInitializerTests
{
    [Fact]
    public void Scaffold_DetectsDotnetProjectAndGeneratesValidCmpl()
    {
        string tempDir = CreateTempDir();
        try
        {
            File.WriteAllText(Path.Combine(tempDir, "Demo.csproj"), "<Project />");

            var result = CmplInitializer.Scaffold(tempDir);

            Assert.Equal(DetectedProjectKind.Dotnet, result.DetectedKind);
            Assert.True(File.Exists(result.FilePath));

            var loaded = CmplParser.LoadFile(result.FilePath);
            Assert.Equal(2, loaded.Profiles.Count);
            Assert.All(loaded.Profiles, p => Assert.Equal("dotnet", p.BuildSystem));
            Assert.All(loaded.Profiles, p => Assert.Equal("Demo.csproj", p.SourceDir));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void Scaffold_DetectsCmakeProjectAndGeneratesValidCmpl()
    {
        string tempDir = CreateTempDir();
        try
        {
            File.WriteAllText(Path.Combine(tempDir, "CMakeLists.txt"), "cmake_minimum_required(VERSION 3.20)");

            var result = CmplInitializer.Scaffold(tempDir);

            Assert.Equal(DetectedProjectKind.Cmake, result.DetectedKind);
            var loaded = CmplParser.LoadFile(result.FilePath);
            Assert.Equal(2, loaded.Profiles.Count);
            Assert.All(loaded.Profiles, p => Assert.Equal("cmake", p.BuildSystem));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void Scaffold_DetectsDirectCppAndDirectCAndGenericProjects()
    {
        string cppDir = CreateTempDir();
        string cDir = CreateTempDir();
        string emptyDir = CreateTempDir();
        try
        {
            Directory.CreateDirectory(Path.Combine(cppDir, "src"));
            File.WriteAllText(Path.Combine(cppDir, "src", "main.cpp"), "int main() {}");

            var cppResult = CmplInitializer.Scaffold(cppDir);
            Assert.Equal(DetectedProjectKind.DirectCpp, cppResult.DetectedKind);
            var cppLoaded = CmplParser.LoadFile(cppResult.FilePath);
            Assert.Equal(["*.cpp"], cppLoaded.Profiles[0].Sources);

            File.WriteAllText(Path.Combine(cDir, "app.c"), "int main(void) { return 0; }");
            var cResult = CmplInitializer.Scaffold(cDir);
            Assert.Equal(DetectedProjectKind.DirectC, cResult.DetectedKind);
            var cLoaded = CmplParser.LoadFile(cResult.FilePath);
            Assert.Equal(["*.c"], cLoaded.Profiles[0].Sources);
            Assert.Equal(".", cLoaded.Profiles[0].SourceDir);

            var genericResult = CmplInitializer.Scaffold(emptyDir);
            Assert.Equal(DetectedProjectKind.Generic, genericResult.DetectedKind);
            var genericLoaded = CmplParser.LoadFile(genericResult.FilePath);
            Assert.Equal(2, genericLoaded.Profiles.Count);
        }
        finally
        {
            Directory.Delete(cppDir, recursive: true);
            Directory.Delete(cDir, recursive: true);
            Directory.Delete(emptyDir, recursive: true);
        }
    }

    [Fact]
    public void Scaffold_RefusesOverwriteWithoutForce()
    {
        string tempDir = CreateTempDir();
        try
        {
            string outPath = Path.Combine(tempDir, "custom.cmpl");
            CmplInitializer.Scaffold(tempDir, outPath);

            Assert.Throws<CmplValidationException>(() => CmplInitializer.Scaffold(tempDir, outPath, force: false));

            var overwritten = CmplInitializer.Scaffold(tempDir, outPath, force: true);
            Assert.Equal(outPath, overwritten.FilePath);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    private static string CreateTempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"cmpl-init-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }
}
