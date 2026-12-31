using System.Diagnostics;

namespace CmplPiler.Core
{
    public static class ToolLocator
    {
        /// <summary>
        /// Locates VsDevCmd.bat for the newest Visual Studio install via
        /// vswhere. Returns null on non-Windows hosts or when VS is absent.
        /// </summary>
        public static string? GetVsDevCmdPath()
        {
            if (!OperatingSystem.IsWindows())
                return null;

            string vswherePath = Environment.ExpandEnvironmentVariables(
                @"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe");

            if (!File.Exists(vswherePath))
                return null;

            // Prefer an installation (IDE or standalone Build Tools) that actually
            // includes the C++ compiler toolset; fall back to any latest product.
            string vsPath = RunVsWhere(
                vswherePath,
                "-latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath");

            if (string.IsNullOrEmpty(vsPath))
                vsPath = RunVsWhere(vswherePath, "-latest -products * -property installationPath");

            if (string.IsNullOrEmpty(vsPath))
                return null;

            string devCmdPath = Path.Combine(vsPath, @"Common7\Tools\VsDevCmd.bat");
            return File.Exists(devCmdPath) ? devCmdPath : null;
        }

        private static string RunVsWhere(string vswherePath, string arguments)
        {
            ProcessStartInfo startInfo = new()
            {
                FileName = vswherePath,
                Arguments = arguments,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using Process? process = Process.Start(startInfo);
            if (process == null)
                return string.Empty;

            string output = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();
            return output;
        }
    }
}