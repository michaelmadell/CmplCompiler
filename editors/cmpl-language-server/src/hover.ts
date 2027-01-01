import type { Hover, Position } from 'vscode-languageserver';
import {
  BUILTIN_VAR_MAP,
  PROFILE_FIELD_MAP,
  ROOT_FIELD_MAP,
  formatEnumValueDoc,
  formatFieldDoc,
} from './docs.js';
import { rangeContains, type AnalyzedDocument, type ProfileEntry, type ResolvedProfile } from './model.js';

function markdownHover(value: string, range?: Hover['range']): Hover {
  return {
    contents: { kind: 'markdown', value },
    ...(range ? { range } : {}),
  };
}

function formatProfileCard(profile: ProfileEntry, resolved: ResolvedProfile | undefined): string {
  const name = profile.name?.value ?? '<unnamed>';
  const lines: string[] = [`**Profile \`${name}\`**`];

  if (resolved && resolved.inheritanceChain.length > 1) {
    lines.push(`Inheritance: ${resolved.inheritanceChain.map((n) => `\`${n}\``).join(' → ')}`);
  }

  const summaryYaml: string[] = [];
  if (resolved?.buildSystem) summaryYaml.push(`build_system: "${resolved.buildSystem}"`);
  if (resolved?.toolchain) summaryYaml.push(`toolchain: "${resolved.toolchain}"`);
  if (resolved?.arch) summaryYaml.push(`arch: "${resolved.arch}"`);
  if (resolved?.buildType) summaryYaml.push(`build_type: "${resolved.buildType}"`);
  if (resolved?.dotnetPublish) summaryYaml.push(`dotnet_publish: true`);
  if (resolved?.sourceDir) summaryYaml.push(`source_dir: "${resolved.sourceDir}"`);
  if (resolved?.outputDir) summaryYaml.push(`output_dir: "${resolved.outputDir}"`);
  if (resolved?.outputName) summaryYaml.push(`output_name: "${resolved.outputName}"`);
  if (resolved && resolved.dependsOn.length > 0) {
    summaryYaml.push(`depends_on: [${resolved.dependsOn.map((d) => `"${d}"`).join(', ')}]`);
  }
  if (resolved && resolved.flags.length > 0) {
    summaryYaml.push(`flags: [${resolved.flags.map((f) => `"${f}"`).join(', ')}]`);
  }

  if (summaryYaml.length > 0) {
    lines.push(`\`\`\`yaml\n${summaryYaml.join('\n')}\n\`\`\``);
  }

  const lineNum = (profile.name?.range.start.line ?? profile.range.start.line) + 1;
  lines.push(`*Defined on line ${lineNum}.*`);

  return lines.join('\n\n');
}

function hoverVarToken(doc: AnalyzedDocument, pos: Position): Hover | null {
  for (const token of doc.varTokens) {
    if (!rangeContains(token.range, pos)) continue;

    const builtin = BUILTIN_VAR_MAP.get(token.name);
    if (builtin) {
      const resolvedValue =
        token.name === 'project_name'
          ? doc.projectName?.value
          : token.name === 'base_dir'
            ? doc.baseDir
            : undefined;
      const valueLine = resolvedValue !== undefined ? `Current value: \`${resolvedValue}\`` : undefined;
      const parts = [`**\`\${${token.name}}\`** *(built-in variable)*`, valueLine, builtin.doc].filter(Boolean);
      return markdownHover(parts.join('\n\n'), token.range);
    }

    const profile = token.profileIndex !== undefined ? doc.profiles[token.profileIndex] : undefined;
    const resolvedProfile = token.profileIndex !== undefined ? doc.resolvedProfiles.get(token.profileIndex) : undefined;
    const profileEnvDef = profile?.envVars.get(token.name);
    const projectEnvDef = doc.projectEnv.get(token.name);
    const resolvedValue = resolvedProfile?.environment.get(token.name) ?? projectEnvDef?.value;

    if (profileEnvDef) {
      const lineNum = profileEnvDef.keyRange.start.line + 1;
      const parts = [
        `**\`\${${token.name}}\`** *(profile environment variable)*`,
        resolvedValue !== undefined ? `Resolved value: \`${resolvedValue}\`` : undefined,
        projectEnvDef ? `Overrides project-level \`environment.${token.name}\` (\`${projectEnvDef.value}\`).` : undefined,
        `*Defined in profile \`${profile?.name?.value ?? '<unnamed>'}\` on line ${lineNum}.*`,
      ].filter(Boolean);
      return markdownHover(parts.join('\n\n'), token.range);
    }

    if (resolvedValue !== undefined && !projectEnvDef && resolvedProfile) {
      const parts = [
        `**\`\${${token.name}}\`** *(inherited profile environment variable)*`,
        `Resolved value: \`${resolvedValue}\``,
        `Inherited via \`extends\` chain (${resolvedProfile.inheritanceChain.map((n) => `\`${n}\``).join(' → ')}).`,
      ];
      return markdownHover(parts.join('\n\n'), token.range);
    }

    if (projectEnvDef) {
      const lineNum = projectEnvDef.keyRange.start.line + 1;
      const parts = [
        `**\`\${${token.name}}\`** *(project environment variable)*`,
        `Resolved value: \`${resolvedValue ?? projectEnvDef.value}\``,
        `*Defined in top-level \`environment\` on line ${lineNum}.*`,
      ];
      return markdownHover(parts.join('\n\n'), token.range);
    }

    return markdownHover(
      [
        `**\`\${${token.name}}\`** *(external / OS environment variable)*`,
        `Not defined in this file's \`environment\` maps. At build time \`cmpl\` looks up \`${token.name}\` from the OS environment; if unset, the literal token \`\${${token.name}}\` is left unchanged.`,
      ].join('\n\n'),
      token.range,
    );
  }
  return null;
}

export function provideHover(doc: AnalyzedDocument, pos: Position): Hover | null {
  // 1. Highest specificity: ${VAR} interpolation token inside any string
  const varHover = hoverVarToken(doc, pos);
  if (varHover) return varHover;

  // 2. Profile keys, values, extends/depends_on references, and profile environment keys
  for (const profile of doc.profiles) {
    if (!rangeContains(profile.range, pos)) continue;

    // 2a. Hovering `extends` target -> show referenced profile card
    if (profile.extendsRef && rangeContains(profile.extendsRef.rawRange, pos)) {
      const target = doc.profilesByLowerName.get(profile.extendsRef.value.toLowerCase())?.[0];
      if (target) {
        return markdownHover(
          formatProfileCard(target, doc.resolvedProfiles.get(target.index)),
          profile.extendsRef.range,
        );
      }
      return markdownHover(
        `**Unknown profile \`${profile.extendsRef.value}\`**\n\nNo profile with this name is defined in this file.`,
        profile.extendsRef.range,
      );
    }

    // 2b. Hovering `depends_on` target -> show referenced profile card
    for (const dep of profile.dependsOn) {
      if (rangeContains(dep.rawRange, pos)) {
        const target = doc.profilesByLowerName.get(dep.value.toLowerCase())?.[0];
        if (target) {
          return markdownHover(
            formatProfileCard(target, doc.resolvedProfiles.get(target.index)),
            dep.range,
          );
        }
        return markdownHover(
          `**Unknown profile \`${dep.value}\`**\n\nNo profile with this name is defined in this file.`,
          dep.range,
        );
      }
    }

    // 2c. Hovering profile's own `name` value -> show resolved effective profile summary
    if (profile.name && rangeContains(profile.name.rawRange, pos)) {
      return markdownHover(
        formatProfileCard(profile, doc.resolvedProfiles.get(profile.index)),
        profile.name.range,
      );
    }

    // 2d. Hovering profile environment variable key
    for (const envDef of profile.envVars.values()) {
      if (rangeContains(envDef.keyRange, pos)) {
        const resolvedVal = doc.resolvedProfiles.get(profile.index)?.environment.get(envDef.name) ?? envDef.value;
        const overrides = doc.projectEnv.has(envDef.name)
          ? `\n\nOverrides project-level \`environment.${envDef.name}\`.`
          : '';
        return markdownHover(
          `**\`${envDef.name}\`** *(profile environment variable)*\n\nValue: \`${resolvedVal}\`\n\nReference in profile strings as \`\${${envDef.name}}\`.${overrides}`,
          envDef.keyRange,
        );
      }
    }

    // 2e. Hovering profile field keys or enum/toolchain values
    for (const entry of profile.allFields) {
      const fieldDoc = PROFILE_FIELD_MAP.get(entry.key);
      if (!fieldDoc) continue;

      if (rangeContains(entry.keyRange, pos)) {
        return markdownHover(formatFieldDoc(fieldDoc), entry.keyRange);
      }

      if (fieldDoc.values && entry.valueNode && rangeContains(entry.valueRange, pos)) {
        const rawVal =
          entry.key === 'build_system'
            ? profile.buildSystem
            : entry.key === 'toolchain'
              ? profile.toolchain
              : entry.key === 'arch'
                ? profile.arch
                : entry.key === 'build_type'
                  ? profile.buildType
                  : undefined;

        if (rawVal) {
          const match = fieldDoc.values.find((v) => v.value === rawVal.value);
          if (match) {
            return markdownHover(formatEnumValueDoc(fieldDoc, match), rawVal.range);
          }
          if (fieldDoc.allowCustomValue) {
            return markdownHover(
              `**\`${rawVal.value}\`** *(custom ${fieldDoc.name})*\n\nInvoked directly as the compiler command for this \`direct\` build (quoted automatically if it contains spaces).`,
              rawVal.range,
            );
          }
        }
      }
    }
  }

  // 3. Top-level environment variable keys
  for (const envDef of doc.projectEnv.values()) {
    if (rangeContains(envDef.keyRange, pos)) {
      return markdownHover(
        `**\`${envDef.name}\`** *(project environment variable)*\n\nValue: \`${envDef.value}\`\n\nApplied to every profile and expandable as \`\${${envDef.name}}\`.`,
        envDef.keyRange,
      );
    }
  }

  // 4. Top-level keys
  for (const entry of doc.allRootFields) {
    if (rangeContains(entry.keyRange, pos)) {
      const fieldDoc = ROOT_FIELD_MAP.get(entry.key);
      if (fieldDoc) {
        return markdownHover(formatFieldDoc(fieldDoc), entry.keyRange);
      }
    }
  }

  return null;
}
