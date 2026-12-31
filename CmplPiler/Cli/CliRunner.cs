using CmplPiler.Core;
using System.Text;

namespace CmplPiler.Cli
{
    internal static class CliRunner
    {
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
│  │    cmpl <file.cmpl> [options]                                                │  │
│  │                                                                              │  │
│  ╰──────────────────────────────────────────────────────────────────────────────╯  │
│                                                                                    │
│  ╭─ Options: ───────────────────────────────────────────────────────────────────╮  │
│  │                                                                              │  │
│  │    -p, --profile <name>   Build the named profile (default: first profile)   │  │
│  │    -l, --list             List the profiles in the file and exit             │  │
│  │    -n, --dry-run          Print the commands without running them            │  │
│  │        --gui              Open the graphical interface (Windows builds only) │  │
│  │    -h, --help             Show this help                                     │  │
│  │                                                                              │  │
│  ╰──────────────────────────────────────────────────────────────────────────────╯  │
│                                                                                    │
╰─────────────────────────────────────────────────────────────────── Michael Madell ─╯
""";

        public static async Task<int> RunAsync(string[] args)
        {
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
            }
            catch (IOException)
            {
                // Ignore when stdout is not attached to a console handle.
            }

            string? file = null;
            string? profileName = null;
            bool list = false;
            bool dryRun = false;

            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "-h" or "--help":
                        Console.WriteLine(Usage);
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

            if (file == null)
            {
                Console.WriteLine(Usage);
                return 1;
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
                    Console.WriteLine($"  {p.Name}  [{p.BuildSystem}]");
                return 0;
            }

            CmplProfile? profile = profileName == null
                ? project.Profiles.FirstOrDefault()
                : project.Profiles.FirstOrDefault(p => p.Name == profileName);

            if (profile == null)
                return Fail(profileName == null
                    ? "The file contains no profiles."
                    : $"Profile '{profileName}' not found. Use --list to see available profiles.");

            if (dryRun)
            {
                foreach (var task in CommandGenerator.GenerateTasks(project, profile))
                    Console.WriteLine(task);
                return 0;
            }

            Console.WriteLine($"--- Building {project.ProjectName} [{profile.Name}] ---");

            var runner = new BuildRunner();
            runner.OutputReceived += Console.WriteLine;
            runner.ErrorReceived += Console.Error.WriteLine;

            using var cts = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

            try
            {
                int exitCode = await runner.RunAsync(project, profile, cts.Token);
                bool useColor = ShouldUseColor();
                Console.WriteLine(exitCode == 0
                    ? BuildSucceeded(useColor)
                    : BuildFailed(exitCode, useColor));
                return exitCode;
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
        }

        internal static bool ShouldUseColor(bool? isOutputRedirected = null, string? noColorEnv = null)
        {
            bool redirected = isOutputRedirected ?? Console.IsOutputRedirected;
            if (redirected)
                return false;

            string? noColor = noColorEnv ?? Environment.GetEnvironmentVariable("NO_COLOR");
            return string.IsNullOrEmpty(noColor);
        }

        internal static string BuildSucceeded(bool useColor = true)
        {
            string bld = useColor ? Bld : "";
            string b = useColor ? B : "";
            string g = useColor ? G : "";
            string rst = useColor ? Rst : "";

            return $"""
                ╭────────────────────────────────── BUILD RESULT ────────────────────────────────────╮
                │                                                                                    │
                │                             {bld}{b}!!!{rst} {bld}{g}BUILD SUCCEEDED{rst} {bld}{b}!!!{rst}                                │
                │                                                                                    │
                ╰────────────────────────────────────────────────────────────────────────────────────╯
                """;
        }

        internal static string BuildFailed(int exitCode, bool useColor = true)
        {
            const int innerWidth = 84; // width between the two border characters

            string bld = useColor ? Bld : "";
            string b = useColor ? B : "";
            string r = useColor ? R : "";
            string rst = useColor ? Rst : "";

            string exitCodeText = exitCode.ToString();
            string centeredExitCode = exitCodeText
                .PadLeft((innerWidth + exitCodeText.Length) / 2)
                .PadRight(innerWidth);

            return $"""
        ╭────────────────────────────────── BUILD RESULT ────────────────────────────────────╮
        │                                                                                    │
        │                               {bld}{b}!!!{rst} {bld}{r}BUILD FAILED{rst} {bld}{b}!!!{rst}                                 │
        │                                                                                    │
        │                                    EXIT CODE:                                      │
        │{centeredExitCode}│
        │                                                                                    │
        ╰────────────────────────────────────────────────────────────────────────────────────╯
        """;
        }

        private static int Fail(string message)
        {
            Console.Error.WriteLine($"cmpl: {message}");
            return 1;
        }
    }
}