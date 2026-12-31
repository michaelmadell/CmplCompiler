using System.Text.RegularExpressions;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace CmplPiler.Core
{
    public static class CmplParser
    {
        private static readonly Regex VariablePattern = new(@"\$\{([A-Za-z_][A-Za-z0-9_]*)\}", RegexOptions.Compiled);

        private static readonly string[] KnownBuildSystems = { "direct", "cmake", "dotnet", "msbuild" };
        private static readonly string[] KnownArchitectures = { "x86", "x64", "arm64" };
        private static readonly string[] KnownBuildTypes = { "Debug", "Release", "RelWithDebInfo", "MinSizeRel" };

        public static CmplProject LoadFile(string filePath)
        {
            if (!File.Exists(filePath)) throw new FileNotFoundException($"The file '{filePath}' was not found.");

            var project = Parse(File.ReadAllText(filePath));
            project.BaseDirectory = Path.GetDirectoryName(Path.GetFullPath(filePath));
            ResolveInheritance(project);
            ExpandVariables(project);
            Validate(project);
            return project;
        }

        /// <summary>
        /// Resolves <c>extends</c> chains across profiles in-place.
        /// Scalar fields and <c>sources</c>/<c>clean</c> inherit from the parent when omitted by the child;
        /// additive lists (<c>include_dirs</c>, <c>defines</c>, <c>flags</c>, <c>pre_build</c>, <c>post_build</c>)
        /// concatenate parent then child; <c>environment</c> maps merge with child keys taking precedence.
        /// </summary>
        public static void ResolveInheritance(CmplProject project)
        {
            if (project.Profiles == null || project.Profiles.Count == 0)
                return;

            var byName = new Dictionary<string, CmplProfile>(StringComparer.OrdinalIgnoreCase);
            foreach (var profile in project.Profiles)
            {
                if (string.IsNullOrWhiteSpace(profile.Name))
                    continue;
                if (!byName.TryAdd(profile.Name, profile))
                    throw new CmplValidationException($"Duplicate profile name '{profile.Name}'.");
            }

            var resolved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var visiting = new List<string>();

            void ResolveProfile(CmplProfile profile)
            {
                if (string.IsNullOrWhiteSpace(profile.Name))
                    return;
                if (resolved.Contains(profile.Name))
                    return;
                if (string.IsNullOrWhiteSpace(profile.Extends))
                {
                    resolved.Add(profile.Name);
                    return;
                }

                int cycleIndex = visiting.FindIndex(n => string.Equals(n, profile.Name, StringComparison.OrdinalIgnoreCase));
                if (cycleIndex >= 0)
                {
                    var chain = visiting.Skip(cycleIndex).Append(profile.Name);
                    throw new CmplValidationException(
                        $"Circular profile inheritance detected: {string.Join(" -> ", chain)}.");
                }

                if (!byName.TryGetValue(profile.Extends, out var parent))
                    throw new CmplValidationException(
                        $"Profile '{profile.Name}': extends unknown profile '{profile.Extends}'.");

                visiting.Add(profile.Name);
                try
                {
                    if (string.Equals(parent.Name, profile.Name, StringComparison.OrdinalIgnoreCase))
                        throw new CmplValidationException(
                            $"Circular profile inheritance detected: {profile.Name} -> {profile.Name}.");

                    ResolveProfile(parent);
                    MergeParentIntoChild(parent, profile);
                }
                finally
                {
                    visiting.RemoveAt(visiting.Count - 1);
                }

                resolved.Add(profile.Name);
            }

            foreach (var profile in project.Profiles)
                ResolveProfile(profile);
        }

        private static void MergeParentIntoChild(CmplProfile parent, CmplProfile child)
        {
            child.BuildSystem = string.IsNullOrWhiteSpace(child.BuildSystem) ? parent.BuildSystem : child.BuildSystem;
            child.DotnetPublish ??= parent.DotnetPublish;
            child.BuildType = string.IsNullOrWhiteSpace(child.BuildType) ? parent.BuildType : child.BuildType;
            child.Toolchain = string.IsNullOrWhiteSpace(child.Toolchain) ? parent.Toolchain : child.Toolchain;
            child.Arch = string.IsNullOrWhiteSpace(child.Arch) ? parent.Arch : child.Arch;
            child.SourceDir = string.IsNullOrWhiteSpace(child.SourceDir) ? parent.SourceDir : child.SourceDir;
            child.OutputDir = string.IsNullOrWhiteSpace(child.OutputDir) ? parent.OutputDir : child.OutputDir;
            child.OutputName = string.IsNullOrWhiteSpace(child.OutputName) ? parent.OutputName : child.OutputName;
            child.UseResponseFile ??= parent.UseResponseFile;

            // Replace-style lists: inherit parent's list unless the child specifies its own.
            child.Sources ??= parent.Sources?.ToList();
            child.Clean ??= parent.Clean?.ToList();

            // Additive lists: parent entries first, then child entries.
            child.DependsOn = ConcatDistinctLists(parent.DependsOn, child.DependsOn);
            child.IncludeDirs = ConcatLists(parent.IncludeDirs, child.IncludeDirs);
            child.Defines = ConcatLists(parent.Defines, child.Defines);
            child.Flags = ConcatLists(parent.Flags, child.Flags);
            child.PreBuild = ConcatLists(parent.PreBuild, child.PreBuild);
            child.PostBuild = ConcatLists(parent.PostBuild, child.PostBuild);

            // Environment map: parent keys merged with child keys (child wins on conflicts).
            if (parent.Environment != null || child.Environment != null)
            {
                var merged = new Dictionary<string, string>();
                if (parent.Environment != null)
                    foreach (var (k, v) in parent.Environment)
                        merged[k] = v;
                if (child.Environment != null)
                    foreach (var (k, v) in child.Environment)
                        merged[k] = v;
                child.Environment = merged;
            }
        }

        private static List<string>? ConcatLists(List<string>? parent, List<string>? child)
        {
            if (parent == null && child == null)
                return null;

            var result = new List<string>();
            if (parent != null)
                result.AddRange(parent);
            if (child != null)
                result.AddRange(child);
            return result;
        }

        private static List<string>? ConcatDistinctLists(List<string>? parent, List<string>? child)
        {
            if (parent == null && child == null)
                return null;

            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in (parent ?? Enumerable.Empty<string>()).Concat(child ?? Enumerable.Empty<string>()))
            {
                if (seen.Add(item))
                    result.Add(item);
            }

            return result;
        }

        /// <summary>
        /// Expands <paramref name="requestedProfiles"/> into a deduplicated topological
        /// build order where every profile's <c>depends_on</c> entries run before it.
        /// </summary>
        public static List<CmplProfile> ResolveExecutionOrder(CmplProject project, IEnumerable<CmplProfile> requestedProfiles)
        {
            var byName = project.Profiles
                .Where(p => !string.IsNullOrWhiteSpace(p.Name))
                .ToDictionary(p => p.Name!, StringComparer.OrdinalIgnoreCase);

            var order = new List<CmplProfile>();
            var completed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var visiting = new List<string>();

            void Visit(CmplProfile profile)
            {
                string name = profile.Name!;
                if (completed.Contains(name))
                    return;

                int cycleIndex = visiting.FindIndex(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
                if (cycleIndex >= 0)
                {
                    var chain = visiting.Skip(cycleIndex).Append(name);
                    throw new CmplValidationException(
                        $"Circular profile dependency detected: {string.Join(" -> ", chain)}.");
                }

                visiting.Add(name);
                try
                {
                    if (profile.DependsOn != null)
                    {
                        foreach (var depName in profile.DependsOn)
                        {
                            if (string.IsNullOrWhiteSpace(depName))
                                throw new CmplValidationException($"Profile '{name}': 'depends_on' contains an empty entry.");

                            if (!byName.TryGetValue(depName, out var depProfile))
                                throw new CmplValidationException(
                                    $"Profile '{name}': depends_on unknown profile '{depName}'.");

                            Visit(depProfile);
                        }
                    }
                }
                finally
                {
                    visiting.RemoveAt(visiting.Count - 1);
                }

                completed.Add(name);
                order.Add(profile);
            }

            foreach (var profile in requestedProfiles)
                Visit(profile);

            return order;
        }

        public static CmplProject Parse(string yamlContent)
        {
            // Ignore extra fields so newer .cmpl files still load on older builds
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(UnderscoredNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();

            var project = deserializer.Deserialize<CmplProject>(yamlContent);
            if (project == null)
                throw new CmplValidationException("The file is empty or not a valid .cmpl document.");
            return project;
        }

        public static void Validate(CmplProject project)
        {
            if (string.IsNullOrWhiteSpace(project.ProjectName))
                throw new CmplValidationException("'project_name' is required.");

            if (project.Profiles == null || project.Profiles.Count == 0)
                throw new CmplValidationException("At least one entry under 'profiles' is required.");

            var seenProfileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var profile in project.Profiles)
            {
                string label = string.IsNullOrWhiteSpace(profile.Name) ? "<unnamed>" : profile.Name;

                if (string.IsNullOrWhiteSpace(profile.Name))
                    throw new CmplValidationException("Every profile requires a 'name'.");

                if (!seenProfileNames.Add(profile.Name))
                    throw new CmplValidationException($"Duplicate profile name '{profile.Name}'.");

                if (string.IsNullOrWhiteSpace(profile.BuildSystem))
                    throw new CmplValidationException($"Profile '{label}': 'build_system' is required.");

                if (!KnownBuildSystems.Contains(profile.BuildSystem))
                    throw new CmplValidationException(
                        $"Profile '{label}': unknown build_system '{profile.BuildSystem}'. " +
                        $"Expected one of: {string.Join(", ", KnownBuildSystems)}.");

                if (!string.IsNullOrWhiteSpace(profile.Arch) && !KnownArchitectures.Contains(profile.Arch))
                    throw new CmplValidationException(
                        $"Profile '{label}': unknown arch '{profile.Arch}'. " +
                        $"Expected one of: {string.Join(", ", KnownArchitectures)}.");

                if (!string.IsNullOrWhiteSpace(profile.BuildType) && !KnownBuildTypes.Contains(profile.BuildType))
                    throw new CmplValidationException(
                        $"Profile '{label}': unknown build_type '{profile.BuildType}'. " +
                        $"Expected one of: {string.Join(", ", KnownBuildTypes)}.");

                if (string.IsNullOrWhiteSpace(profile.SourceDir))
                    throw new CmplValidationException($"Profile '{label}': 'source_dir' is required.");

                if (profile.BuildSystem == "direct")
                {
                    if (string.IsNullOrWhiteSpace(profile.Toolchain))
                        throw new CmplValidationException($"Profile '{label}': 'toolchain' is required for direct builds.");
                    if (string.IsNullOrWhiteSpace(profile.OutputDir))
                        throw new CmplValidationException($"Profile '{label}': 'output_dir' is required for direct builds.");
                }

                if (profile.BuildSystem == "cmake" && string.IsNullOrWhiteSpace(profile.OutputDir))
                    throw new CmplValidationException($"Profile '{label}': 'output_dir' is required for cmake builds (used as the binary dir).");
            }

            // Validate that all depends_on references exist and contain no cycles.
            ResolveExecutionOrder(project, project.Profiles);
        }

        /// <summary>
        /// Expands ${VAR} tokens in all profile strings. Lookup order:
        /// built-ins (project_name, base_dir), the profile's 'environment' map,
        /// the project's 'environment' map, then OS environment variables.
        /// Unknown tokens are left as-is.
        /// </summary>
        public static void ExpandVariables(CmplProject project)
        {
            string? ProjectLookup(string name) => name switch
            {
                "project_name" => project.ProjectName,
                "base_dir" => project.BaseDirectory,
                _ => (project.Environment != null && project.Environment.TryGetValue(name, out var v))
                        ? v
                        : Environment.GetEnvironmentVariable(name)
            };

            string? ExpandWith(string? value, Func<string, string?> lookup) =>
                value == null ? null : VariablePattern.Replace(value, m => lookup(m.Groups[1].Value) ?? m.Value);

            // Expand values within the project environment map
            if (project.Environment != null)
            {
                foreach (var key in project.Environment.Keys.ToList())
                {
                    project.Environment[key] = ExpandWith(project.Environment[key], ProjectLookup)!;
                }
            }

            if (project.Profiles == null)
                return;

            foreach (var profile in project.Profiles)
            {
                string? ProfileLookup(string name) => name switch
                {
                    "project_name" => project.ProjectName,
                    "base_dir" => project.BaseDirectory,
                    _ => (profile.Environment != null && profile.Environment.TryGetValue(name, out var pv))
                            ? pv
                            : (project.Environment != null && project.Environment.TryGetValue(name, out var v))
                                ? v
                                : Environment.GetEnvironmentVariable(name)
                };

                // Expand values within the profile environment map (allowing references to earlier profile vars)
                if (profile.Environment != null)
                {
                    foreach (var key in profile.Environment.Keys.ToList())
                    {
                        profile.Environment[key] = ExpandWith(profile.Environment[key], ProfileLookup)!;
                    }
                }

                string? Expand(string? value) => ExpandWith(value, ProfileLookup);
                List<string>? ExpandList(List<string>? values) => values?.Select(v => Expand(v)!).ToList();

                profile.Toolchain = Expand(profile.Toolchain);
                profile.Arch = Expand(profile.Arch);
                profile.BuildType = Expand(profile.BuildType);
                profile.SourceDir = Expand(profile.SourceDir);
                profile.Sources = ExpandList(profile.Sources);
                profile.OutputDir = Expand(profile.OutputDir);
                profile.OutputName = Expand(profile.OutputName);
                profile.IncludeDirs = ExpandList(profile.IncludeDirs);
                profile.Defines = ExpandList(profile.Defines);
                profile.Flags = ExpandList(profile.Flags);
                profile.PreBuild = ExpandList(profile.PreBuild);
                profile.PostBuild = ExpandList(profile.PostBuild);
                profile.Clean = ExpandList(profile.Clean);
            }
        }
    }
}