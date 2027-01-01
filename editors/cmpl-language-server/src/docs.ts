export interface EnumValueDoc {
  readonly value: string;
  readonly summary: string;
  readonly doc: string;
}

export interface FieldDoc {
  readonly name: string;
  readonly scope: 'root' | 'profile';
  readonly required?: boolean | string;
  readonly type: 'string' | 'boolean' | 'string[]' | 'map' | 'profiles';
  readonly appliesTo?: string;
  readonly defaultValue?: string;
  readonly inheritance?: string;
  readonly summary: string;
  readonly doc: string;
  readonly example: string;
  readonly values?: readonly EnumValueDoc[];
  readonly allowCustomValue?: boolean;
}

export interface BuiltinVarDoc {
  readonly name: string;
  readonly summary: string;
  readonly doc: string;
}

const DOCS_URL = 'https://github.com/michaelmadell/cmplcompiler#the-cmpl-format';
const DOCS_LINK = `[CMPL documentation](${DOCS_URL})`;

export const BUILD_SYSTEM_VALUES: readonly EnumValueDoc[] = [
  {
    value: 'direct',
    summary: 'Invoke a C/C++ compiler directly (msvc, gcc, clang, or custom path).',
    doc: 'Invokes a C/C++ compiler directly (`msvc`, `gcc`, `clang`, or custom path).\n\nRequires `toolchain` and `output_dir`. Supports `sources`, `include_dirs`, `defines`, `output_name`, and `use_response_file`.',
  },
  {
    value: 'cmake',
    summary: 'Run CMake configure followed by `cmake --build`.',
    doc: 'Runs two steps: `cmake -B <output_dir> -S <source_dir>` then `cmake --build <output_dir>`.\n\nRequires `output_dir`. Maps `build_type` to `-DCMAKE_BUILD_TYPE` / `--config` and `defines` to `-D` cache entries.',
  },
  {
    value: 'dotnet',
    summary: 'Run `dotnet build` or `dotnet publish`.',
    doc: 'Runs `dotnet build` (or `dotnet publish` when `dotnet_publish: true`).\n\nMaps `build_type` to `-c` and `output_dir` to `-o`.',
  },
  {
    value: 'msbuild',
    summary: 'Run MSBuild (via VsDevCmd on Windows or `dotnet msbuild` on Unix).',
    doc: 'Runs `msbuild` (initializing Visual Studio tooling via `VsDevCmd.bat` on Windows, or `dotnet msbuild` on Linux/macOS).\n\nMaps `build_type` to `/p:Configuration` and `output_dir` to `/p:OutputPath`.',
  },
];

export const TOOLCHAIN_VALUES: readonly EnumValueDoc[] = [
  {
    value: 'msvc',
    summary: 'Microsoft Visual C++ compiler (`cl.exe`) via VsDevCmd.bat.',
    doc: 'Invokes Microsoft Visual C++ (`cl.exe`).\n\nAutomatically initializes a Visual Studio developer environment via `vswhere` + `VsDevCmd.bat` (using `arch` or the host OS architecture), emits `/I`, `/D`, `/Fo`, `/Fe:`, and places `.obj` files in `output_dir`.',
  },
  {
    value: 'gcc',
    summary: 'GNU C++ compiler (`g++`) using GCC-style switches.',
    doc: 'Invokes `g++` with GCC-style switches (`-I`, `-D`, `-o`).\n\nSupports automatic `@<name>.rsp` response files when `use_response_file: true` or when arguments exceed 2,048 characters.',
  },
  {
    value: 'clang',
    summary: 'LLVM Clang compiler (`clang++`) using GCC-style switches.',
    doc: 'Invokes `clang++` with GCC-style switches (`-I`, `-D`, `-o`).\n\nSupports automatic `@<name>.rsp` response files when `use_response_file: true` or when arguments exceed 2,048 characters.',
  },
];

export const ARCH_VALUES: readonly EnumValueDoc[] = [
  {
    value: 'x86',
    summary: '32-bit x86 MSVC toolset (`-arch=x86`).',
    doc: 'Initializes `VsDevCmd.bat` with `-arch=x86` for 32-bit Intel/AMD targets.',
  },
  {
    value: 'x64',
    summary: '64-bit x86-64 MSVC toolset (`-arch=x64`).',
    doc: 'Initializes `VsDevCmd.bat` with `-arch=x64` for 64-bit Intel/AMD targets.',
  },
  {
    value: 'arm64',
    summary: '64-bit ARM64 MSVC toolset (`-arch=arm64`).',
    doc: 'Initializes `VsDevCmd.bat` with `-arch=arm64` for 64-bit ARM targets.',
  },
];

export const BUILD_TYPE_VALUES: readonly EnumValueDoc[] = [
  {
    value: 'Debug',
    summary: 'Unoptimized build with full debug symbols.',
    doc: 'Unoptimized build with debug symbols for local development and debugging.',
  },
  {
    value: 'Release',
    summary: 'Fully optimized production build.',
    doc: 'Fully optimized production build.',
  },
  {
    value: 'RelWithDebInfo',
    summary: 'Optimized build retaining debug symbols.',
    doc: 'Optimized build that retains debug symbols for profiling and crash analysis.',
  },
  {
    value: 'MinSizeRel',
    summary: 'Size-optimized release build.',
    doc: 'Optimized for smallest output binary size.',
  },
];

export const ROOT_FIELDS: readonly FieldDoc[] = [
  {
    name: 'project_name',
    scope: 'root',
    required: true,
    type: 'string',
    summary: 'Human-readable name of the project.',
    doc: 'Human-readable name of the project.\n\n- Exposed as the built-in `${project_name}` variable across profile strings.\n- Used as the default output executable name for `direct` builds unless overridden by `output_name`.',
    example: 'project_name: "hello"',
  },
  {
    name: 'cmpl_version',
    scope: 'root',
    type: 'string',
    summary: 'Target format version of CmplCompiler.',
    doc: 'Target format version of CmplCompiler (for example `"1.0"`).',
    example: 'cmpl_version: "1.0"',
  },
  {
    name: 'environment',
    scope: 'root',
    type: 'map',
    summary: 'Project-wide environment variables applied to every build process.',
    doc: 'Key-value environment variables injected into every build, hook, and clean process, and expanded via `${NAME}` tokens in profile strings.\n\nLookup precedence: built-ins (`${project_name}`, `${base_dir}`) → profile `environment` → project `environment` → OS environment.',
    example: 'environment:\n  BUILD_ROOT: "${base_dir}/build"\n  MY_FLAG: "1"',
  },
  {
    name: 'profiles',
    scope: 'root',
    required: true,
    type: 'profiles',
    summary: 'List of named build profiles.',
    doc: 'List of named build configurations. Select one with `cmpl -p <name>` (defaults to the first profile) or run all with `cmpl --all`.',
    example: 'profiles:\n  - name: "gcc-release"\n    build_system: "direct"\n    toolchain: "gcc"\n    source_dir: "src"\n    output_dir: "build/release"',
  },
];

export const PROFILE_FIELDS: readonly FieldDoc[] = [
  {
    name: 'name',
    scope: 'profile',
    required: true,
    type: 'string',
    summary: 'Unique identifier for this build profile.',
    doc: 'Unique identifier for this profile (case-insensitive uniqueness enforced).\n\nUsed with `cmpl -p <name>`, `extends`, and `depends_on`.',
    example: 'name: "windows-release"',
  },
  {
    name: 'extends',
    scope: 'profile',
    type: 'string',
    summary: 'Inherit settings from another profile in this file.',
    doc: 'Name of another profile in this file to inherit from (supports multi-level chains; cycles are rejected).\n\n- **Overrides:** scalar fields, `dotnet_publish`, `use_response_file`, `sources`, `clean`\n- **Appends (parent → child):** `depends_on`, `include_dirs`, `defines`, `flags`, `pre_build`, `post_build`\n- **Merges (child wins):** `environment`',
    example: '- name: "cli-debug"\n  extends: "cli-release"\n  build_type: "Debug"\n  output_dir: "build/cli-debug"',
  },
  {
    name: 'depends_on',
    scope: 'profile',
    type: 'string[]',
    inheritance: 'Appends parent → child (deduplicated)',
    summary: 'Profiles that must build before this profile.',
    doc: 'Profile names in this file that must build before this profile. Dependencies are deduplicated and executed in topological order (cycles are rejected).',
    example: 'depends_on:\n  - "core-lib"\n  - "codegen"',
  },
  {
    name: 'build_system',
    scope: 'profile',
    required: 'required unless inherited via `extends`',
    type: 'string',
    summary: 'Build routing engine to use.',
    doc: 'Selects how `cmpl` generates build commands for this profile.',
    example: 'build_system: "direct"',
    values: BUILD_SYSTEM_VALUES,
  },
  {
    name: 'toolchain',
    scope: 'profile',
    required: 'required for `direct` builds',
    appliesTo: '`build_system: "direct"`',
    type: 'string',
    summary: 'Target compiler for `direct` builds (`msvc`, `gcc`, `clang`, or custom path).',
    doc: 'Selects the compiler for `direct` builds. Use a built-in (`msvc`, `gcc`, `clang`) or any custom compiler executable/path (paths containing spaces are quoted automatically).',
    example: 'toolchain: "gcc"',
    values: TOOLCHAIN_VALUES,
    allowCustomValue: true,
  },
  {
    name: 'arch',
    scope: 'profile',
    appliesTo: '`msvc` (`direct`) and `msbuild` on Windows',
    defaultValue: 'Host OS architecture',
    type: 'string',
    summary: 'Target architecture for MSVC / MSBuild tooling.',
    doc: 'Passed to `VsDevCmd.bat -arch=<arch> -host_arch=<host>` so MSVC tools target the requested architecture instead of defaulting to 32-bit x86.',
    example: 'arch: "x64"',
    values: ARCH_VALUES,
  },
  {
    name: 'build_type',
    scope: 'profile',
    type: 'string',
    summary: 'Build configuration mapped to the active build system.',
    doc: 'Maps automatically per build system:\n- `dotnet`: `-c <build_type>`\n- `cmake`: `-DCMAKE_BUILD_TYPE=<build_type>` and `--config <build_type>`\n- `msbuild`: `/p:Configuration=<build_type>`',
    example: 'build_type: "Release"',
    values: BUILD_TYPE_VALUES,
  },
  {
    name: 'dotnet_publish',
    scope: 'profile',
    appliesTo: '`build_system: "dotnet"`',
    defaultValue: '`false`',
    inheritance: 'Child overrides parent when specified',
    type: 'boolean',
    summary: 'Run `dotnet publish` instead of `dotnet build`.',
    doc: 'When `true`, runs `dotnet publish` instead of `dotnet build` (useful for self-contained or single-file outputs).',
    example: 'dotnet_publish: true\nflags:\n  - "-r win-x64"\n  - "--self-contained true"\n  - "-p:PublishSingleFile=true"',
  },
  {
    name: 'use_response_file',
    scope: 'profile',
    appliesTo: '`build_system: "direct"` (`msvc`, `gcc`, `clang`)',
    defaultValue: '`false` *(auto-enabled above 2,048 chars)*',
    inheritance: 'Child overrides parent when specified',
    type: 'boolean',
    summary: 'Write compiler arguments to a `@<name>.rsp` response file.',
    doc: 'Writes compiler arguments into `<output_dir>/<output_name>.rsp` and invokes the compiler with `@<path>` to avoid OS command-line length limits.',
    example: 'use_response_file: true',
  },
  {
    name: 'source_dir',
    scope: 'profile',
    required: 'required unless inherited via `extends`',
    type: 'string',
    summary: 'Path to source directory or solution/project file.',
    doc: 'Path to the source directory (`direct`, `cmake`) or `.csproj` / `.sln` / `.slnx` file (`dotnet`, `msbuild`).\n\nRelative paths always resolve against the directory containing this `.cmpl` file (`${base_dir}`).',
    example: 'source_dir: "src"',
  },
  {
    name: 'sources',
    scope: 'profile',
    appliesTo: '`build_system: "direct"`',
    defaultValue: '`["*.cpp"]`',
    inheritance: 'Child replaces parent when specified',
    type: 'string[]',
    summary: 'Source files or glob patterns relative to `source_dir`.',
    doc: 'Explicit source files or glob patterns (`*.cpp`, `*.c`, `**/*.cpp`) resolved relative to `source_dir`.',
    example: 'sources:\n  - "main.cpp"\n  - "core/**/*.cpp"',
  },
  {
    name: 'output_dir',
    scope: 'profile',
    required: 'required for `direct` and `cmake` builds',
    type: 'string',
    summary: 'Directory where build outputs are placed.',
    doc: 'Directory where build artifacts (or the CMake binary tree) are placed. Created automatically if missing; relative paths resolve against `${base_dir}`.\n\nAlso serves as the default target removed by `cmpl --clean` unless custom `clean` hooks are defined.',
    example: 'output_dir: "build/release"',
  },
  {
    name: 'output_name',
    scope: 'profile',
    appliesTo: '`build_system: "direct"`',
    defaultValue: '`${project_name}`',
    type: 'string',
    summary: 'Optional output executable filename (without extension).',
    doc: 'Overrides the output executable name (and `.rsp` filename) without extension — `.exe` is appended automatically on Windows. Useful for multi-binary projects.',
    example: 'output_name: "my-cli"',
  },
  {
    name: 'include_dirs',
    scope: 'profile',
    appliesTo: '`build_system: "direct"`',
    inheritance: 'Appends parent → child',
    type: 'string[]',
    summary: 'Header search paths (`-I` / `/I`).',
    doc: 'Header search directories resolved against `${base_dir}` and passed as `/I"..."` (MSVC) or `-I"..."` (GCC/Clang).',
    example: 'include_dirs:\n  - "include"\n  - "third_party/fmt/include"',
  },
  {
    name: 'defines',
    scope: 'profile',
    appliesTo: '`direct` (`/D` or `-D`) and `cmake` (`-D` cache entries)',
    inheritance: 'Appends parent → child',
    type: 'string[]',
    summary: 'Preprocessor definitions or CMake cache entries.',
    doc: 'Preprocessor macros for `direct` builds (`/D` for MSVC, `-D` for GCC/Clang) or `-D` cache entries for `cmake`.',
    example: 'defines:\n  - "ENABLE_LOGGING=1"\n  - "NDEBUG"',
  },
  {
    name: 'flags',
    scope: 'profile',
    inheritance: 'Appends parent → child',
    type: 'string[]',
    summary: 'Raw arguments forwarded to the compiler or build tool.',
    doc: 'Raw arguments forwarded verbatim to the underlying compiler or tool (supports `${VAR}` expansion).',
    example: 'flags:\n  - "-O2"\n  - "-Wall"\n  - "-std=c++20"',
  },
  {
    name: 'environment',
    scope: 'profile',
    inheritance: 'Merges parent + child (child keys win)',
    type: 'map',
    summary: 'Profile-scoped environment variables.',
    doc: 'Environment variables applied to this profile\'s build, hook, and clean processes. Overrides project-level `environment` both in child processes and during `${NAME}` expansion.',
    example: 'environment:\n  CCACHE_DIR: "${base_dir}/.ccache"',
  },
  {
    name: 'pre_build',
    scope: 'profile',
    inheritance: 'Appends parent → child',
    type: 'string[]',
    summary: 'Shell commands run before the build.',
    doc: 'Shell commands executed sequentially from `${base_dir}` before the main build step (`cmd.exe /c` on Windows, `/bin/sh -c` on Unix). A non-zero exit code aborts the build.',
    example: 'pre_build:\n  - "echo Building ${project_name}..."',
  },
  {
    name: 'post_build',
    scope: 'profile',
    inheritance: 'Appends parent → child',
    type: 'string[]',
    summary: 'Shell commands run after a successful build.',
    doc: 'Shell commands executed sequentially from `${base_dir}` only if the main build step succeeds (`cmd.exe /c` on Windows, `/bin/sh -c` on Unix).',
    example: 'post_build:\n  - "echo Build of ${project_name} finished."',
  },
  {
    name: 'clean',
    scope: 'profile',
    inheritance: 'Child replaces parent when specified',
    type: 'string[]',
    summary: 'Custom shell commands executed by `cmpl --clean`.',
    doc: 'Custom shell commands executed by `cmpl --clean` from `${base_dir}`. When omitted, `cmpl --clean` deletes `output_dir` (refusing to delete the project root or filesystem root).',
    example: 'clean:\n  - "dotnet clean ../CmplPiler/CmplPiler.csproj"',
  },
];

export const BUILTIN_VARS: readonly BuiltinVarDoc[] = [
  {
    name: 'project_name',
    summary: 'Built-in variable expanding to the root `project_name`.',
    doc: 'Built-in variable expanding to the file\'s top-level `project_name`. Takes precedence over `environment` and OS variables.',
  },
  {
    name: 'base_dir',
    summary: 'Built-in variable expanding to the directory containing this `.cmpl` file.',
    doc: 'Built-in variable expanding to the absolute directory path containing this `.cmpl` file. Takes precedence over `environment` and OS variables.',
  },
];

export const ROOT_FIELD_MAP = new Map<string, FieldDoc>(ROOT_FIELDS.map((f) => [f.name, f]));
export const PROFILE_FIELD_MAP = new Map<string, FieldDoc>(PROFILE_FIELDS.map((f) => [f.name, f]));
export const BUILTIN_VAR_MAP = new Map<string, BuiltinVarDoc>(BUILTIN_VARS.map((v) => [v.name, v]));

const join = (...parts: (string | undefined | false)[]): string => parts.filter(Boolean).join('\n\n');

export function formatFieldDoc(field: FieldDoc): string {
  const badge =
    field.required === true
      ? ' *(required)*'
      : typeof field.required === 'string'
        ? ` *(${field.required})*`
        : ' *(optional)*';

  const validValues = field.values
    ? `Valid values: ${field.values.map((v) => `\`${v.value}\``).join(' | ')}${field.allowCustomValue ? ' *(or custom string)*' : ''}`
    : undefined;

  return join(
    `**${field.name}**${badge}`,
    field.appliesTo && `Applies to: ${field.appliesTo}`,
    validValues,
    field.defaultValue && `Default: ${field.defaultValue}`,
    field.inheritance && `Inheritance: ${field.inheritance}`,
    field.doc,
    `\`\`\`yaml\n${field.example}\n\`\`\``,
    DOCS_LINK,
  );
}

export function formatEnumValueDoc(field: FieldDoc, value: EnumValueDoc): string {
  return join(
    `**\`${value.value}\`** *(${field.name})*`,
    value.doc,
    DOCS_LINK,
  );
}
