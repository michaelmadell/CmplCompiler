using System.Diagnostics;

namespace CmplPiler.Core
{
    /// <summary>
    /// Executes the task pipeline for a profile, streaming output through
    /// events so both the CLI and the GUI can share one implementation.
    /// </summary>
    public sealed class BuildRunner
    {
        public event Action<string>? OutputReceived;
        public event Action<string>? ErrorReceived;

        /// <summary>Runs all tasks for the profile. Returns the first non-zero exit code, or 0.</summary>
        public async Task<int> RunAsync(CmplProject project, CmplProfile profile, CancellationToken cancellationToken = default)
        {
            var tasks = CommandGenerator.GenerateTasks(project, profile);

            EnsureOutputDirectory(project, profile);

            var mergedEnv = BuildMergedEnvironment(project, profile);

            foreach (var task in tasks)
            {
                OutputReceived?.Invoke($"> {task}");

                int exitCode = await RunProcessAsync(mergedEnv, task, cancellationToken);
                if (exitCode != 0)
                    return exitCode;
            }

            return 0;
        }

        /// <summary>
        /// Cleans build outputs for the profile. Executes custom <c>clean</c>
        /// shell commands if defined; otherwise removes <c>output_dir</c>.
        /// </summary>
        public async Task<int> CleanAsync(CmplProject project, CmplProfile profile, CancellationToken cancellationToken = default)
        {
            if (profile.Clean != null && profile.Clean.Count > 0)
            {
                var mergedEnv = BuildMergedEnvironment(project, profile);
                foreach (var cmd in profile.Clean)
                {
                    var task = CommandGenerator.ShellTask(cmd, project.BaseDirectory);
                    OutputReceived?.Invoke($"> {task}");

                    int exitCode = await RunProcessAsync(mergedEnv, task, cancellationToken);
                    if (exitCode != 0)
                        return exitCode;
                }

                return 0;
            }

            string? outputDir = ResolveOutputDirectory(project, profile);
            if (string.IsNullOrEmpty(outputDir))
            {
                OutputReceived?.Invoke($"Profile '{profile.Name}' has no output_dir or clean hooks; nothing to clean.");
                return 0;
            }

            EnsureSafeCleanTarget(outputDir, project.BaseDirectory, profile.Name);

            if (!Directory.Exists(outputDir))
            {
                OutputReceived?.Invoke($"Nothing to clean (directory does not exist): {outputDir}");
                return 0;
            }

            Directory.Delete(outputDir, recursive: true);
            OutputReceived?.Invoke($"Removed {outputDir}");
            return 0;
        }

        internal static string? ResolveOutputDirectory(CmplProject project, CmplProfile profile)
        {
            if (string.IsNullOrEmpty(profile.OutputDir))
                return null;

            string dir = profile.OutputDir;
            if (project.BaseDirectory != null && !Path.IsPathRooted(dir))
                dir = Path.Combine(project.BaseDirectory, dir);

            return Path.GetFullPath(dir);
        }

        internal static void EnsureSafeCleanTarget(string fullTargetDir, string? baseDirectory, string? profileName)
        {
            string normalizedTarget = TrimTrailingSeparators(Path.GetFullPath(fullTargetDir));
            string? root = Path.GetPathRoot(normalizedTarget);
            if (root != null && string.Equals(normalizedTarget, TrimTrailingSeparators(root), PathComparison))
                throw new CmplValidationException(
                    $"Profile '{profileName}': refusing to clean filesystem root '{fullTargetDir}'.");

            if (!string.IsNullOrEmpty(baseDirectory))
            {
                string normalizedBase = TrimTrailingSeparators(Path.GetFullPath(baseDirectory));
                if (string.Equals(normalizedTarget, normalizedBase, PathComparison))
                    throw new CmplValidationException(
                        $"Profile '{profileName}': refusing to clean project base directory '{fullTargetDir}'.");
            }
        }

        private static StringComparison PathComparison =>
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        private static string TrimTrailingSeparators(string path) =>
            path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        private static Dictionary<string, string> BuildMergedEnvironment(CmplProject project, CmplProfile profile)
        {
            Dictionary<string, string> mergedEnv = new();
            if (project.Environment != null)
            {
                foreach (var (k, v) in project.Environment)
                    mergedEnv[k] = v;
            }
            if (profile.Environment != null)
            {
                foreach (var (k, v) in profile.Environment)
                    mergedEnv[k] = v;
            }
            return mergedEnv;
        }

        private static void EnsureOutputDirectory(CmplProject project, CmplProfile profile)
        {
            string? dir = ResolveOutputDirectory(project, profile);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
        }

        private async Task<int> RunProcessAsync(IReadOnlyDictionary<string, string> environment, BuildTask task, CancellationToken cancellationToken)
        {
            if (!string.IsNullOrEmpty(task.ResponseFilePath) && task.ResponseFileContent != null)
            {
                string? rspDir = Path.GetDirectoryName(task.ResponseFilePath);
                if (!string.IsNullOrEmpty(rspDir))
                    Directory.CreateDirectory(rspDir);

                await File.WriteAllTextAsync(task.ResponseFilePath, task.ResponseFileContent, cancellationToken);
            }

            ProcessStartInfo startInfo = new()
            {
                FileName = task.Command,
                UseShellExecute = false,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
            };

            if (task.ArgumentList != null)
                foreach (var arg in task.ArgumentList)
                    startInfo.ArgumentList.Add(arg);
            else
                startInfo.Arguments = task.Arguments;

            if (!string.IsNullOrEmpty(task.WorkingDirectory))
                startInfo.WorkingDirectory = task.WorkingDirectory;

            if (environment.Count > 0)
                foreach (var (key, value) in environment)
                    startInfo.Environment[key] = value;

            using Process process = new() { StartInfo = startInfo };

            var stdoutComplete = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var stderrComplete = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            // stderr is streamed as-is: compilers send banners and progress
            // there, so failure is judged by exit code, not by stream.
            process.OutputDataReceived += (_, ev) =>
            {
                if (ev.Data != null)
                    OutputReceived?.Invoke(ev.Data);
                else
                    stdoutComplete.TrySetResult();
            };
            process.ErrorDataReceived += (_, ev) =>
            {
                if (ev.Data != null)
                    ErrorReceived?.Invoke(ev.Data);
                else
                    stderrComplete.TrySetResult();
            };

            try
            {
                process.Start();
            }
            catch (Exception ex)
            {
                ErrorReceived?.Invoke($"ERROR: Could not start '{task.Command}': {ex.Message}");
                return -1;
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            try
            {
                await process.WaitForExitAsync(cancellationToken);
                // Ensure all buffered stdout/stderr lines have been delivered before returning.
                await Task.WhenAll(stdoutComplete.Task, stderrComplete.Task).WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { /* already exited */ }
                throw;
            }

            return process.ExitCode;
        }
    }
}