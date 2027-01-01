import { DiagnosticSeverity, type Diagnostic, type Range } from 'vscode-languageserver';
import { isMap, isScalar, isSeq } from 'yaml';
import {
  ARCH_VALUES,
  BUILD_SYSTEM_VALUES,
  BUILD_TYPE_VALUES,
  PROFILE_FIELD_MAP,
  ROOT_FIELD_MAP,
} from './docs.js';
import type { AnalyzedDocument, ProfileEntry } from './model.js';

const KNOWN_BUILD_SYSTEMS = new Set(BUILD_SYSTEM_VALUES.map((v) => v.value));
const KNOWN_ARCHS = new Set(ARCH_VALUES.map((v) => v.value));
const KNOWN_BUILD_TYPES = new Set(BUILD_TYPE_VALUES.map((v) => v.value));
const UNEXPANDED_VAR = /\$\{[A-Za-z_][A-Za-z0-9_]*\}/;

const SOURCE = 'cmpl';

function diag(range: Range, message: string, severity: DiagnosticSeverity = DiagnosticSeverity.Error): Diagnostic {
  return { range, message, severity, source: SOURCE };
}

export function provideDiagnostics(doc: AnalyzedDocument): Diagnostic[] {
  const diagnostics: Diagnostic[] = [];

  // 1. YAML syntax errors
  for (const err of doc.parseErrors) {
    diagnostics.push(diag(err.range, err.message, DiagnosticSeverity.Error));
  }

  const fileStart: Range = {
    start: { line: 0, character: 0 },
    end: { line: 0, character: Math.min(doc.textDocument.getText().indexOf('\n') >>> 0, 20) },
  };

  if (!doc.rootMap) {
    if (doc.parseErrors.length === 0) {
      diagnostics.push(diag(fileStart, "The file is empty or not a valid .cmpl mapping."));
    }
    return diagnostics;
  }

  // 2. Root-level required keys & unknown key warnings
  if (!doc.projectName || doc.projectName.value.trim().length === 0) {
    const existing = doc.rootFields.get('project_name');
    diagnostics.push(
      diag(existing?.valueRange ?? fileStart, "'project_name' is required and must be a non-empty string."),
    );
  }

  const profilesEntry = doc.rootFields.get('profiles');
  if (!profilesEntry) {
    diagnostics.push(diag(fileStart, "At least one entry under 'profiles' is required."));
  } else if (!profilesEntry.valueNode || !isSeq(profilesEntry.valueNode) || doc.profiles.length === 0) {
    diagnostics.push(diag(profilesEntry.keyRange, "At least one entry under 'profiles' is required."));
  }

  for (const entry of doc.allRootFields) {
    if (!ROOT_FIELD_MAP.has(entry.key)) {
      diagnostics.push(
        diag(
          entry.keyRange,
          `Unknown top-level key '${entry.key}'. Expected one of: ${[...ROOT_FIELD_MAP.keys()].join(', ')}.`,
          DiagnosticSeverity.Warning,
        ),
      );
    }
  }

  const envEntry = doc.rootFields.get('environment');
  if (envEntry?.valueNode && !isMap(envEntry.valueNode)) {
    diagnostics.push(diag(envEntry.valueRange, "'environment' must be a key-value map of strings."));
  }

  // 3. Profile-level checks
  const seenNames = new Map<string, ProfileEntry>();
  for (const profile of doc.profiles) {
    const label = profile.name?.value || `<profile #${profile.index + 1}>`;

    if (!profile.name || profile.name.value.trim().length === 0) {
      diagnostics.push(diag(profile.range, "Every profile requires a non-empty 'name'."));
    } else {
      const lower = profile.name.value.toLowerCase();
      if (seenNames.has(lower)) {
        diagnostics.push(diag(profile.name.range, `Duplicate profile name '${profile.name.value}'.`));
      } else {
        seenNames.set(lower, profile);
      }
    }

    // Unknown keys & type checks
    for (const entry of profile.allFields) {
      const fieldDoc = PROFILE_FIELD_MAP.get(entry.key);
      if (!fieldDoc) {
        diagnostics.push(
          diag(
            entry.keyRange,
            `Profile '${label}': unknown key '${entry.key}'.`,
            DiagnosticSeverity.Warning,
          ),
        );
        continue;
      }

      if (!entry.valueNode) continue;

      if (fieldDoc.type === 'boolean' && (!isScalar(entry.valueNode) || typeof entry.valueNode.value !== 'boolean')) {
        diagnostics.push(diag(entry.valueRange, `Profile '${label}': '${entry.key}' must be a boolean (true or false).`));
      } else if (fieldDoc.type === 'string[]' && !isSeq(entry.valueNode)) {
        diagnostics.push(diag(entry.valueRange, `Profile '${label}': '${entry.key}' must be a list of strings.`));
      } else if (fieldDoc.type === 'map' && !isMap(entry.valueNode)) {
        diagnostics.push(diag(entry.valueRange, `Profile '${label}': '${entry.key}' must be a key-value map.`));
      } else if (fieldDoc.type === 'string' && (!isScalar(entry.valueNode) || typeof entry.valueNode.value !== 'string')) {
        diagnostics.push(diag(entry.valueRange, `Profile '${label}': '${entry.key}' must be a string.`));
      }
    }

    // `extends` validation
    if (profile.extendsRef) {
      const parentName = profile.extendsRef.value;
      const parent = doc.profilesByLowerName.get(parentName.toLowerCase())?.[0];
      if (!parent) {
        diagnostics.push(
          diag(profile.extendsRef.range, `Profile '${label}': extends unknown profile '${parentName}'.`),
        );
      } else if (doc.resolvedProfiles.get(profile.index)?.hasCircularExtends) {
        const chain = doc.resolvedProfiles.get(profile.index)!.inheritanceChain;
        diagnostics.push(
          diag(
            profile.extendsRef.range,
            `Circular profile inheritance detected: ${[...chain, chain[0]].join(' -> ')}.`,
          ),
        );
      }
    }

    // `depends_on` validation
    for (const dep of profile.dependsOn) {
      const target = doc.profilesByLowerName.get(dep.value.toLowerCase())?.[0];
      if (!target) {
        diagnostics.push(diag(dep.range, `Profile '${label}': depends_on unknown profile '${dep.value}'.`));
      }
    }

    // Resolved (post-inheritance) required fields & enum validation
    const resolved = doc.resolvedProfiles.get(profile.index);
    const anchor = profile.name?.range ?? profile.range;

    if (!resolved?.buildSystem) {
      diagnostics.push(diag(anchor, `Profile '${label}': 'build_system' is required (directly or via 'extends').`));
    } else if (!KNOWN_BUILD_SYSTEMS.has(resolved.buildSystem)) {
      const range = profile.buildSystem?.range ?? anchor;
      diagnostics.push(
        diag(
          range,
          `Profile '${label}': unknown build_system '${resolved.buildSystem}'. Expected one of: ${[...KNOWN_BUILD_SYSTEMS].join(', ')}.`,
        ),
      );
    }

    if (resolved?.arch && !UNEXPANDED_VAR.test(resolved.arch) && !KNOWN_ARCHS.has(resolved.arch)) {
      const range = profile.arch?.range ?? anchor;
      diagnostics.push(
        diag(
          range,
          `Profile '${label}': unknown arch '${resolved.arch}'. Expected one of: ${[...KNOWN_ARCHS].join(', ')}.`,
        ),
      );
    }

    if (resolved?.buildType && !UNEXPANDED_VAR.test(resolved.buildType) && !KNOWN_BUILD_TYPES.has(resolved.buildType)) {
      const range = profile.buildType?.range ?? anchor;
      diagnostics.push(
        diag(
          range,
          `Profile '${label}': unknown build_type '${resolved.buildType}'. Expected one of: ${[...KNOWN_BUILD_TYPES].join(', ')}.`,
        ),
      );
    }

    if (!resolved?.sourceDir) {
      diagnostics.push(diag(anchor, `Profile '${label}': 'source_dir' is required (directly or via 'extends').`));
    }

    if (resolved?.buildSystem === 'direct') {
      if (!resolved.toolchain) {
        diagnostics.push(diag(anchor, `Profile '${label}': 'toolchain' is required for direct builds.`));
      }
      if (!resolved.outputDir) {
        diagnostics.push(diag(anchor, `Profile '${label}': 'output_dir' is required for direct builds.`));
      }
    }

    if (resolved?.buildSystem === 'cmake' && !resolved.outputDir) {
      diagnostics.push(
        diag(anchor, `Profile '${label}': 'output_dir' is required for cmake builds (used as the binary dir).`),
      );
    }
  }

  // 4. Circular `depends_on` cycle detection
  const visiting = new Set<number>();
  const visited = new Set<number>();

  const checkDepCycle = (profile: ProfileEntry, path: string[]): void => {
    if (visited.has(profile.index)) return;
    visiting.add(profile.index);
    const resolved = doc.resolvedProfiles.get(profile.index);
    for (const depName of resolved?.dependsOn ?? []) {
      const depProfile = doc.profilesByLowerName.get(depName.toLowerCase())?.[0];
      if (!depProfile) continue;
      if (visiting.has(depProfile.index)) {
        const depSpan = profile.dependsOn.find((d) => d.value.toLowerCase() === depName.toLowerCase());
        const cycleRange = depSpan?.range ?? profile.name?.range ?? profile.range;
        diagnostics.push(
          diag(cycleRange, `Circular profile dependency detected: ${[...path, depName].join(' -> ')}.`),
        );
      } else if (!visited.has(depProfile.index)) {
        checkDepCycle(depProfile, [...path, depProfile.name?.value ?? depName]);
      }
    }
    visiting.delete(profile.index);
    visited.add(profile.index);
  };

  for (const profile of doc.profiles) {
    if (!visited.has(profile.index)) {
      checkDepCycle(profile, [profile.name?.value ?? `<profile #${profile.index + 1}>`]);
    }
  }

  return diagnostics;
}
