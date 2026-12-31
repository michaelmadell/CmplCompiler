using CmplPiler.Core;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace CmplPiler.Cli
{
    internal static class CliRunner
    {
        private const int BannerInnerWidth = 84;
        private const string E = "\u001b";
        private const string G = $"{E}[32m";
        private const string R = $"{E}[31m";
        private const string Bld = $"{E}[1m";
        private const string Rst = $"{E}[0m";
        private const string B = $"{E}[5m";
        private const string Usage = $"""

╭─ cmpl - build orchestrator for .cmpl project files ────────────────────────────────╮
│                                                                                    │
│  ╭─ Usage: ─────────────────────────────────────────────────────────────────────╮  │
│  │                                                                              │  │
│  │    cmpl [file.cmpl] [options]                                                │  │
│  │    cmpl init [output.cmpl] [--force]                                         │  │
│  │    cmpl validate [file.cmpl]                                                 │  │
│  │                                                                              │  │
│  │    If [file.cmpl] is omitted, cmpl auto-discovers a single *.cmpl file       │  │
│  │    in the current working directory.                                         │  │
│  │                                                                              │  │
│  ╰──────────────────────────────────────────────────────────────────────────────╯  │
│                                                                                    │
│  ╭─ Options: ───────────────────────────────────────────────────────────────────╮  │
│  │                                                                              │  │
│  │    -p, --profile <name>   Build the named profile (default: first profile)   │  │
│  │    -a, --all              Run all profiles in order                          │  │
│  │        --clean            Remove output_dir (or run profile clean hooks)     │  │
│  │    -l, --list             List the profiles in the file and exit             │  │
│  │    -n, --dry-run          Print the commands without running them            │  │
│  │        --gui              Open the graphical interface (Windows builds only) │  │
│  │    -v, --version          Print version information and exit                 │  │
│  │    -h, --help             Show this help                                     │  │
│  │                                                                              │  │
│  ╰──────────────────────────────────────────────────────────────────────────────╯  │
│                                                                                    │
╰─────────────────────────────────────────────────────────────────── Michael Madell ─╯
""";

        public static async Task<int> RunAsync(string[] args, string? workingDirectory = null)
        {
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
            }
            catch (IOException)
            {
                // Ignore when stdout is not attached to a console handle.
            }

            if (args.Length > 0)
            {
                if (args[0] == "init")
                    return RunInit(args[1..], workingDirectory ?? Environment.CurrentDirectory);
                if (args[0] == "validate")
                    return RunValidate(args[1..], workingDirectory ?? Environment.CurrentDirectory);
            }

            string? file = null;
            string? profileName = null;
            bool allProfiles = false;
            bool clean = false;
            bool list = false;
            bool dryRun = false;

            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "-h" or "--help":
                        Console.WriteLine(Usage);
                        return 0;
                    case "-v" or "--version":
                        Console.WriteLine($"cmpl {GetVersion()}");
                        return 0;
                    case "--gui":
                        // Reaching here means the GUI branch in Program.Main
                        // didn't run, i.e. this is not a Windows GUI build.
                        return Fail("the GUI is only available in Windows builds of cmpl.");
                    case "-l" or "--list":
                        list = true;
                        break;
                    case "-n" or "--dry-run":
                        dryRun = true;
                        break;
                    case "-a" or "--all":
                        allProfiles = true;
                        break;
                    case "--clean":
                        clean = true;
                        break;
                    case "-p" or "--profile":
                        if (++i >= args.Length)
                            return Fail("--profile requires a value.");
                        profileName = args[i];
                        break;
                    default:
                        if (args[i].StartsWith('-'))
                            return Fail($"Unknown option '{args[i]}'.");
                        if (file != null)
                            return Fail("Only one .cmpl file may be given.");
                        file = args[i];
                        break;
                }
            }

            if (allProfiles && profileName != null)
                return Fail("Cannot combine --all with --profile.");

            if (file == null)
            {
                string searchDir = workingDirectory ?? Environment.CurrentDirectory;
                var (discoveredFile, discoveryError) = DiscoverProjectFile(searchDir);
                if (discoveredFile == null)
                {
                    if (args.Length == 0)
                    {
                        Console.WriteLine(Usage);
                        return 1;
                    }
                    return Fail(discoveryError!);
                }
                file = discoveredFile;
            }

            CmplProject project;
            try
            {
                project = CmplParser.LoadFile(file);
            }
            catch (Exception ex) when (ex is CmplValidationException or FileNotFoundException or YamlDotNet.Core.YamlException)
            {
                return Fail(ex.Message);
            }

            if (list)
            {
                Console.WriteLine($"{project.ProjectName} ({file})");
                foreach (var p in project.Profiles)
                {
                    string extendsNote = string.IsNullOrWhiteSpace(p.Extends) ? "" : $" (extends {p.Extends})";
                    string dependsNote = (p.DependsOn != null && p.DependsOn.Count > 0)
                        ? $" [depends_on: {string.Join(", ", p.DependsOn)}]"
                        : "";
                    Console.WriteLine($"  {p.Name}  [{p.BuildSystem}]{extendsNote}{dependsNote}");
                }
                return 0;
            }

            List<CmplProfile> targetProfiles;
            if (allProfiles)
            {
                targetProfiles = project.Profiles;
            }
            else
            {
                CmplProfile? profile = profileName == null
                    ? project.Profiles.FirstOrDefault()
                    : project.Profiles.FirstOrDefault(p => p.Name == profileName);

                if (profile == null)
                    return Fail(profileName == null
                        ? "The file contains no profiles."
                        : $"Profile '{profileName}' not found. Use --list to see available profiles.");

                targetProfiles = [profile];
            }

            if (!clean)
            {
                try
                {
                    targetProfiles = CmplParser.ResolveExecutionOrder(project, targetProfiles);
                }
                catch (CmplValidationException ex)
                {
                    return Fail(ex.Message);
                }
            }

            if (dryRun)
            {
                foreach (var profile in targetProfiles)
                {
                    if (targetProfiles.Count > 1)
                        Console.WriteLine($"--- {project.ProjectName} [{profile.Name}] ---");

                    if (clean)
                    {
                        if (profile.Clean != null && profile.Clean.Count > 0)
                        {
                            foreach (var cmd in profile.Clean)
                                Console.WriteLine(CommandGenerator.ShellTask(cmd, project.BaseDirectory));
                        }
                        else
                        {
                            string? outputDir = BuildRunner.ResolveOutputDirectory(project, profile);
                            Console.WriteLine(string.IsNullOrEmpty(outputDir)
                                ? $"# Profile '{profile.Name}' has no output_dir or clean hooks."
                                : $"rm -rf \"{outputDir}\"");
                        }
                    }
                    else
                    {
                        foreach (var task in CommandGenerator.GenerateTasks(project, profile))
                            Console.WriteLine(task);
                    }
                }
                return 0;
            }

            var runner = new BuildRunner();
            runner.OutputReceived += Console.WriteLine;
            runner.ErrorReceived += Console.Error.WriteLine;

            using var cts = new CancellationTokenSource();
            ConsoleCancelEventHandler cancelHandler = (_, e) => { e.Cancel = true; cts.Cancel(); };
            Console.CancelKeyPress += cancelHandler;

            var totalStopwatch = Stopwatch.StartNew();
            bool useColor = ShouldUseColor();

            try
            {
                foreach (var profile in targetProfiles)
                {
                    string action = clean ? "Cleaning" : "Building";
                    Console.WriteLine($"--- {action} {project.ProjectName} [{profile.Name}] ---");

                    int exitCode = clean
                        ? await runner.CleanAsync(project, profile, cts.Token)
                        : await runner.RunAsync(project, profile, cts.Token);

                    if (exitCode != 0)
                    {
                        totalStopwatch.Stop();
                        Console.WriteLine(BuildFailed(exitCode, useColor, totalStopwatch.Elapsed));
                        return exitCode;
                    }
                }

                totalStopwatch.Stop();
                Console.WriteLine(BuildSucceeded(useColor, totalStopwatch.Elapsed));
                return 0;
            }
            catch (OperationCanceledException)
            {
                Console.Error.WriteLine("Build cancelled.");
                return 130;
            }
            catch (CmplValidationException ex)
            {
                return Fail(ex.Message);
            }
            finally
            {
                Console.CancelKeyPress -= cancelHandler;
            }
        }

        internal static string GetVersion()
        {
            var assembly = typeof(CliRunner).Assembly;
            string? infoVersion = assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion;

            if (!string.IsNullOrWhiteSpace(infoVersion))
            {
                int plusIndex = infoVersion.IndexOf('+');
                return plusIndex >= 0 ? infoVersion[..plusIndex] : infoVersion;
            }

            return assembly.GetName().Version?.ToString() ?? "0.0.0";
        }

        internal static (string? FilePath, string? ErrorMessage) DiscoverProjectFile(string directory)
        {
            if (!Directory.Exists(directory))
                return (null, $"Directory '{directory}' does not exist.");

            string[] matches = Directory.GetFiles(directory, "*.cmpl", SearchOption.TopDirectoryOnly)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            return matches.Length switch
            {
                0 => (null, "No .cmpl file found in the current directory. Pass a file path explicitly."),
                1 => (matches[0], null),
                _ => (null, $"Multiple .cmpl files found ({string.Join(", ", matches.Select(Path.GetFileName))}). Specify one explicitly.")
            };
        }

        internal static bool ShouldUseColor(bool? isOutputRedirected = null, string? noColorEnv = null)
        {
            bool redirected = isOutputRedirected ?? Console.IsOutputRedirected;
            if (redirected)
                return false;

            string? noColor = noColorEnv ?? Environment.GetEnvironmentVariable("NO_COLOR");
            return string.IsNullOrEmpty(noColor);
        }

        internal static string FormatElapsed(TimeSpan elapsed)
        {
            if (elapsed.TotalMinutes >= 1.0)
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}m {1:0.0}s",
                    (int)elapsed.TotalMinutes,
                    elapsed.Seconds + elapsed.Milliseconds / 1000.0);

            return string.Format(CultureInfo.InvariantCulture, "{0:0.00}s", elapsed.TotalSeconds);
        }

        internal static string BuildSucceeded(bool useColor = true, TimeSpan? elapsed = null)
        {
            string bld = useColor ? Bld : "";
            string b = useColor ? B : "";
            string g = useColor ? G : "";
            string rst = useColor ? Rst : "";

            string elapsedSection = elapsed.HasValue
                ? $"\n│{CenterLine($"ELAPSED: {FormatElapsed(elapsed.Value)}")}│"
                : "";

            return $"""
                ╭────────────────────────────────── BUILD RESULT ────────────────────────────────────╮
                │                                                                                    │
                │                             {bld}{b}!!!{rst} {bld}{g}BUILD SUCCEEDED{rst} {bld}{b}!!!{rst}                                │{elapsedSection}
                │                                                                                    │
                ╰────────────────────────────────────────────────────────────────────────────────────╯
                """;
        }

        internal static string BuildFailed(int exitCode, bool useColor = true, TimeSpan? elapsed = null)
        {
            string bld = useColor ? Bld : "";
            string b = useColor ? B : "";
            string r = useColor ? R : "";
            string rst = useColor ? Rst : "";

            string centeredExitCode = CenterLine(exitCode.ToString(CultureInfo.InvariantCulture));
            string elapsedSection = elapsed.HasValue
                ? $"\n│{CenterLine($"ELAPSED: {FormatElapsed(elapsed.Value)}")}│"
                : "";

            return $"""
        ╭────────────────────────────────── BUILD RESULT ────────────────────────────────────╮
        │                                                                                    │
        │                               {bld}{b}!!!{rst} {bld}{r}BUILD FAILED{rst} {bld}{b}!!!{rst}                                 │
        │                                                                                    │
        │                                    EXIT CODE:                                      │
        │{centeredExitCode}│{elapsedSection}
        │                                                                                    │
        ╰────────────────────────────────────────────────────────────────────────────────────╯
        """;
        }

        private static string CenterLine(string text) =>
            text.PadLeft((BannerInnerWidth + text.Length) / 2).PadRight(BannerInnerWidth);

        private static int RunInit(string[] args, string workingDirectory)
        {
            string? outputPath = null;
            bool force = false;

            foreach (var arg in args)
            {
                switch (arg)
                {
                    case "-h" or "--help":
                        Console.WriteLine("Usage: cmpl init [output.cmpl] [--force]");
                        return 0;
                    case "-f" or "--force":
                        force = true;
                        break;
                    default:
                        if (arg.StartsWith('-'))
                            return Fail($"Unknown option '{arg}' for 'init'.");
                        if (outputPath != null)
                            return Fail("Only one output file path may be given to 'init'.");
                        outputPath = arg;
                        break;
                }
            }

            try
            {
                var result = CmplInitializer.Scaffold(workingDirectory, outputPath, force);
                Console.WriteLine($"Created {result.FilePath} ({result.DetectedKind} template for '{result.ProjectName}').");
                return 0;
            }
            catch (Exception ex) when (ex is CmplValidationException or DirectoryNotFoundException or IOException)
            {
                return Fail(ex.Message);
            }
        }

        private static int RunValidate(string[] args, string workingDirectory)
        {
            string? file = null;

            foreach (var arg in args)
            {
                switch (arg)
                {
                    case "-h" or "--help":
                        Console.WriteLine("Usage: cmpl validate [file.cmpl]");
                        return 0;
                    default:
                        if (arg.StartsWith('-'))
                            return Fail($"Unknown option '{arg}' for 'validate'.");
                        if (file != null)
                            return Fail("Only one .cmpl file may be given to 'validate'.");
                        file = arg;
                        break;
                }
            }

            if (file == null)
            {
                var (discoveredFile, discoveryError) = DiscoverProjectFile(workingDirectory);
                if (discoveredFile == null)
                    return Fail(discoveryError!);
                file = discoveredFile;
            }

            try
            {
                var project = CmplParser.LoadFile(file);
                foreach (var profile in project.Profiles)
                    CommandGenerator.GenerateTasks(project, profile);

                Console.WriteLine($"Valid: {project.ProjectName} ({project.Profiles.Count} profile(s)) — {file}");
                return 0;
            }
            catch (Exception ex) when (ex is CmplValidationException or FileNotFoundException or YamlDotNet.Core.YamlException)
            {
                return Fail(ex.Message);
            }
        }

        private static int Fail(string message)
        {
            Console.Error.WriteLine($"cmpl: {message}");
            return 1;
        }
    }
}
