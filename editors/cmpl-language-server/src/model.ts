import { fileURLToPath } from 'node:url';
import { dirname } from 'node:path';
import { isMap, isPair, isScalar, isSeq, parseDocument, type Document, type Node, type Pair, type YAMLMap, type YAMLSeq } from 'yaml';
import type { Position, Range } from 'vscode-languageserver';
import type { TextDocument } from 'vscode-languageserver-textdocument';

export interface Span<T = string> {
  readonly value: T;
  readonly range: Range;
  readonly rawRange: Range;
}

export interface KeyValueEntry {
  readonly key: string;
  readonly keyRange: Range;
  readonly valueNode: Node | null;
  readonly valueRange: Range;
  readonly pairRange: Range;
}

export interface EnvVarDef {
  readonly name: string;
  readonly keyRange: Range;
  readonly value: string;
  readonly valueRange: Range;
  readonly pairRange: Range;
  readonly scope: 'project' | 'profile';
  readonly profileName?: string;
}

export interface VarTokenSpan {
  readonly name: string;
  readonly range: Range;
  readonly nameRange: Range;
  readonly scope: 'project-env' | 'profile-env' | 'profile-field';
  readonly profileIndex?: number;
}

export interface ProfileEntry {
  readonly index: number;
  readonly node: YAMLMap;
  readonly range: Range;
  readonly fields: Map<string, KeyValueEntry>;
  readonly allFields: KeyValueEntry[];
  readonly name?: Span<string>;
  readonly extendsRef?: Span<string>;
  readonly dependsOn: Span<string>[];
  readonly envVars: Map<string, EnvVarDef>;
  readonly buildSystem?: Span<string>;
  readonly toolchain?: Span<string>;
  readonly arch?: Span<string>;
  readonly buildType?: Span<string>;
  readonly sourceDir?: Span<string>;
  readonly outputDir?: Span<string>;
  readonly outputName?: Span<string>;
  readonly dotnetPublish?: Span<boolean>;
  readonly useResponseFile?: Span<boolean>;
  readonly flags: Span<string>[];
  readonly defines: Span<string>[];
  readonly includeDirs: Span<string>[];
  readonly sources: Span<string>[];
  readonly preBuild: Span<string>[];
  readonly postBuild: Span<string>[];
  readonly clean: Span<string>[];
}

export interface ResolvedProfile {
  readonly name: string;
  readonly inheritanceChain: string[];
  readonly hasCircularExtends: boolean;
  readonly buildSystem?: string;
  readonly toolchain?: string;
  readonly arch?: string;
  readonly buildType?: string;
  readonly sourceDir?: string;
  readonly outputDir?: string;
  readonly outputName?: string;
  readonly dotnetPublish: boolean;
  readonly useResponseFile: boolean;
  readonly dependsOn: string[];
  readonly flags: string[];
  readonly defines: string[];
  readonly includeDirs: string[];
  readonly sources?: string[];
  readonly environment: Map<string, string>;
}

export interface ParseErrorInfo {
  readonly message: string;
  readonly range: Range;
}

export interface AnalyzedDocument {
  readonly textDocument: TextDocument;
  readonly yamlDoc: Document.Parsed;
  readonly baseDir?: string;
  readonly parseErrors: ParseErrorInfo[];
  readonly rootMap: YAMLMap | null;
  readonly rootFields: Map<string, KeyValueEntry>;
  readonly allRootFields: KeyValueEntry[];
  readonly projectName?: Span<string>;
  readonly cmplVersion?: Span<string>;
  readonly projectEnv: Map<string, EnvVarDef>;
  readonly profiles: ProfileEntry[];
  readonly profilesByLowerName: Map<string, ProfileEntry[]>;
  readonly varTokens: VarTokenSpan[];
  readonly resolvedProfiles: Map<number, ResolvedProfile>;
}

const VAR_REGEX = /\$\{([A-Za-z_][A-Za-z0-9_]*)\}/g;

export function rangeContains(range: Range, pos: Position): boolean {
  if (pos.line < range.start.line || pos.line > range.end.line) return false;
  if (pos.line === range.start.line && pos.character < range.start.character) return false;
  if (pos.line === range.end.line && pos.character > range.end.character) return false;
  return true;
}

function offsetRange(doc: TextDocument, start: number, end: number): Range {
  const safeStart = Math.max(0, Math.min(start, doc.getText().length));
  const safeEnd = Math.max(safeStart, Math.min(end, doc.getText().length));
  return {
    start: doc.positionAt(safeStart),
    end: doc.positionAt(safeEnd),
  };
}

function nodeRange(doc: TextDocument, node: Node | null | undefined): Range {
  if (!node || !node.range) return offsetRange(doc, 0, 0);
  // node.range is [start, valueEnd, nodeEnd]
  return offsetRange(doc, node.range[0], node.range[1]);
}

function scalarContentRange(doc: TextDocument, node: Node): Range {
  if (!node.range) return offsetRange(doc, 0, 0);
  const raw = doc.getText().slice(node.range[0], node.range[1]);
  if (
    (raw.startsWith('"') && raw.endsWith('"') && raw.length >= 2) ||
    (raw.startsWith("'") && raw.endsWith("'") && raw.length >= 2)
  ) {
    return offsetRange(doc, node.range[0] + 1, node.range[1] - 1);
  }
  return offsetRange(doc, node.range[0], node.range[1]);
}

function readStringSpan(doc: TextDocument, node: Node | null | undefined): Span<string> | undefined {
  if (!node || !isScalar(node) || typeof node.value !== 'string') return undefined;
  return {
    value: node.value,
    range: scalarContentRange(doc, node),
    rawRange: nodeRange(doc, node),
  };
}

function readBooleanSpan(doc: TextDocument, node: Node | null | undefined): Span<boolean> | undefined {
  if (!node || !isScalar(node) || typeof node.value !== 'boolean') return undefined;
  return {
    value: node.value,
    range: nodeRange(doc, node),
    rawRange: nodeRange(doc, node),
  };
}

function readStringSeq(doc: TextDocument, node: Node | null | undefined): Span<string>[] {
  if (!node || !isSeq(node)) return [];
  const out: Span<string>[] = [];
  for (const item of node.items) {
    const span = readStringSpan(doc, item as Node);
    if (span) out.push(span);
  }
  return out;
}

function extractPairEntry(doc: TextDocument, pair: Pair): KeyValueEntry | undefined {
  if (!isScalar(pair.key) || typeof pair.key.value !== 'string') return undefined;
  const key = pair.key.value;
  const keyRange = scalarContentRange(doc, pair.key);
  const valueNode = (pair.value as Node | null) ?? null;
  const valueRange = valueNode ? nodeRange(doc, valueNode) : keyRange;
  const start = pair.key.range ? pair.key.range[0] : 0;
  const end = valueNode?.range ? valueNode.range[1] : (pair.key.range ? pair.key.range[1] : start);
  return {
    key,
    keyRange,
    valueNode,
    valueRange,
    pairRange: offsetRange(doc, start, end),
  };
}

function collectVarTokensFromNode(
  doc: TextDocument,
  node: Node | null | undefined,
  scope: VarTokenSpan['scope'],
  out: VarTokenSpan[],
  profileIndex?: number,
): void {
  if (!node || !isScalar(node) || typeof node.value !== 'string' || !node.range) return;
  const raw = doc.getText().slice(node.range[0], node.range[1]);
  VAR_REGEX.lastIndex = 0;
  let match: RegExpExecArray | null;
  while ((match = VAR_REGEX.exec(raw)) !== null) {
    const tokenStart = node.range[0] + match.index;
    const tokenEnd = tokenStart + match[0].length;
    const name = match[1]!;
    out.push({
      name,
      range: offsetRange(doc, tokenStart, tokenEnd),
      nameRange: offsetRange(doc, tokenStart + 2, tokenEnd - 1),
      scope,
      profileIndex,
    });
  }
}

function collectEnvMap(
  doc: TextDocument,
  node: Node | null | undefined,
  scope: 'project' | 'profile',
  varTokens: VarTokenSpan[],
  profileIndex?: number,
  profileName?: string,
): Map<string, EnvVarDef> {
  const result = new Map<string, EnvVarDef>();
  if (!node || !isMap(node)) return result;

  for (const item of node.items) {
    if (!isPair(item)) continue;
    const entry = extractPairEntry(doc, item);
    if (!entry) continue;
    const valueStr =
      entry.valueNode && isScalar(entry.valueNode) && entry.valueNode.value != null
        ? String(entry.valueNode.value)
        : '';
    result.set(entry.key, {
      name: entry.key,
      keyRange: entry.keyRange,
      value: valueStr,
      valueRange: entry.valueNode ? scalarContentRange(doc, entry.valueNode) : entry.keyRange,
      pairRange: entry.pairRange,
      scope,
      profileName,
    });
    collectVarTokensFromNode(
      doc,
      entry.valueNode,
      scope === 'project' ? 'project-env' : 'profile-env',
      varTokens,
      profileIndex,
    );
  }
  return result;
}

function resolveBaseDir(uri: string): string | undefined {
  try {
    if (uri.startsWith('file://')) {
      return dirname(fileURLToPath(uri));
    }
  } catch {
    // Non-file URI (untitled, etc.)
  }
  return undefined;
}

export function analyzeDocument(textDocument: TextDocument): AnalyzedDocument {
  const text = textDocument.getText();
  const yamlDoc = parseDocument(text, { keepSourceTokens: true, prettyErrors: false });

  const parseErrors: ParseErrorInfo[] = yamlDoc.errors.map((err) => {
    const start = err.pos?.[0] ?? 0;
    const end = err.pos?.[1] ?? start + 1;
    return {
      message: err.message,
      range: offsetRange(textDocument, start, Math.max(end, start + 1)),
    };
  });

  const baseDir = resolveBaseDir(textDocument.uri);
  const rootMap = yamlDoc.contents && isMap(yamlDoc.contents) ? yamlDoc.contents : null;
  const rootFields = new Map<string, KeyValueEntry>();
  const allRootFields: KeyValueEntry[] = [];
  const varTokens: VarTokenSpan[] = [];

  if (rootMap) {
    for (const item of rootMap.items) {
      if (!isPair(item)) continue;
      const entry = extractPairEntry(textDocument, item);
      if (!entry) continue;
      allRootFields.push(entry);
      if (!rootFields.has(entry.key)) rootFields.set(entry.key, entry);
    }
  }

  const projectName = readStringSpan(textDocument, rootFields.get('project_name')?.valueNode);
  const cmplVersion = readStringSpan(textDocument, rootFields.get('cmpl_version')?.valueNode);
  const projectEnv = collectEnvMap(
    textDocument,
    rootFields.get('environment')?.valueNode,
    'project',
    varTokens,
  );

  const profiles: ProfileEntry[] = [];
  const profilesByLowerName = new Map<string, ProfileEntry[]>();

  const profilesNode = rootFields.get('profiles')?.valueNode;
  if (profilesNode && isSeq(profilesNode)) {
    const seq = profilesNode as YAMLSeq;
    seq.items.forEach((item, index) => {
      if (!isMap(item)) return;
      const fields = new Map<string, KeyValueEntry>();
      const allFields: KeyValueEntry[] = [];
      for (const pair of item.items) {
        if (!isPair(pair)) continue;
        const entry = extractPairEntry(textDocument, pair);
        if (!entry) continue;
        allFields.push(entry);
        if (!fields.has(entry.key)) fields.set(entry.key, entry);
      }

      const name = readStringSpan(textDocument, fields.get('name')?.valueNode);
      const envVars = collectEnvMap(
        textDocument,
        fields.get('environment')?.valueNode,
        'profile',
        varTokens,
        index,
        name?.value,
      );

      // Collect ${VAR} tokens across all expandable profile fields
      for (const fieldName of ['toolchain', 'arch', 'build_type', 'source_dir', 'output_dir', 'output_name']) {
        collectVarTokensFromNode(textDocument, fields.get(fieldName)?.valueNode, 'profile-field', varTokens, index);
      }
      for (const listField of ['sources', 'include_dirs', 'defines', 'flags', 'pre_build', 'post_build', 'clean']) {
        const listNode = fields.get(listField)?.valueNode;
        if (listNode && isSeq(listNode)) {
          for (const el of listNode.items) {
            collectVarTokensFromNode(textDocument, el as Node, 'profile-field', varTokens, index);
          }
        }
      }

      const profile: ProfileEntry = {
        index,
        node: item,
        range: nodeRange(textDocument, item),
        fields,
        allFields,
        name,
        extendsRef: readStringSpan(textDocument, fields.get('extends')?.valueNode),
        dependsOn: readStringSeq(textDocument, fields.get('depends_on')?.valueNode),
        envVars,
        buildSystem: readStringSpan(textDocument, fields.get('build_system')?.valueNode),
        toolchain: readStringSpan(textDocument, fields.get('toolchain')?.valueNode),
        arch: readStringSpan(textDocument, fields.get('arch')?.valueNode),
        buildType: readStringSpan(textDocument, fields.get('build_type')?.valueNode),
        sourceDir: readStringSpan(textDocument, fields.get('source_dir')?.valueNode),
        outputDir: readStringSpan(textDocument, fields.get('output_dir')?.valueNode),
        outputName: readStringSpan(textDocument, fields.get('output_name')?.valueNode),
        dotnetPublish: readBooleanSpan(textDocument, fields.get('dotnet_publish')?.valueNode),
        useResponseFile: readBooleanSpan(textDocument, fields.get('use_response_file')?.valueNode),
        flags: readStringSeq(textDocument, fields.get('flags')?.valueNode),
        defines: readStringSeq(textDocument, fields.get('defines')?.valueNode),
        includeDirs: readStringSeq(textDocument, fields.get('include_dirs')?.valueNode),
        sources: readStringSeq(textDocument, fields.get('sources')?.valueNode),
        preBuild: readStringSeq(textDocument, fields.get('pre_build')?.valueNode),
        postBuild: readStringSeq(textDocument, fields.get('post_build')?.valueNode),
        clean: readStringSeq(textDocument, fields.get('clean')?.valueNode),
      };

      profiles.push(profile);
      if (name) {
        const key = name.value.toLowerCase();
        const existing = profilesByLowerName.get(key) ?? [];
        existing.push(profile);
        profilesByLowerName.set(key, existing);
      }
    });
  }

  // Resolve inheritance chains + expanded env for each profile
  const resolvedProfiles = computeResolvedProfiles(profiles, profilesByLowerName, projectName?.value, baseDir, projectEnv);

  return {
    textDocument,
    yamlDoc,
    baseDir,
    parseErrors,
    rootMap,
    rootFields,
    allRootFields,
    projectName,
    cmplVersion,
    projectEnv,
    profiles,
    profilesByLowerName,
    varTokens,
    resolvedProfiles,
  };
}

function expandString(
  raw: string | undefined,
  lookup: (name: string) => string | undefined,
): string | undefined {
  if (raw === undefined) return undefined;
  return raw.replace(VAR_REGEX, (full, name: string) => lookup(name) ?? full);
}

function computeResolvedProfiles(
  profiles: ProfileEntry[],
  byLower: Map<string, ProfileEntry[]>,
  projectName: string | undefined,
  baseDir: string | undefined,
  projectEnv: Map<string, EnvVarDef>,
): Map<number, ResolvedProfile> {
  const result = new Map<number, ResolvedProfile>();

  // Expand project environment first
  const expandedProjectEnv = new Map<string, string>();
  const projectLookup = (name: string): string | undefined => {
    if (name === 'project_name') return projectName;
    if (name === 'base_dir') return baseDir;
    return expandedProjectEnv.get(name) ?? projectEnv.get(name)?.value;
  };
  for (const [k, def] of projectEnv) {
    expandedProjectEnv.set(k, expandString(def.value, projectLookup) ?? def.value);
  }

  for (const profile of profiles) {
    const chain: ProfileEntry[] = [];
    const visited = new Set<number>();
    let hasCycle = false;
    let cur: ProfileEntry | undefined = profile;

    while (cur) {
      if (visited.has(cur.index)) {
        hasCycle = true;
        break;
      }
      visited.add(cur.index);
      chain.push(cur);
      const parentName: string | undefined = cur.extendsRef?.value;
      cur = parentName ? byLower.get(parentName.toLowerCase())?.[0] : undefined;
    }

    // Apply from root ancestor -> leaf child
    const ordered = [...chain].reverse();
    let buildSystem: string | undefined;
    let toolchain: string | undefined;
    let arch: string | undefined;
    let buildType: string | undefined;
    let sourceDir: string | undefined;
    let outputDir: string | undefined;
    let outputName: string | undefined;
    let dotnetPublish = false;
    let useResponseFile = false;
    let sources: string[] | undefined;
    const dependsOn: string[] = [];
    const seenDeps = new Set<string>();
    const flags: string[] = [];
    const defines: string[] = [];
    const includeDirs: string[] = [];
    const mergedRawEnv = new Map<string, string>();

    for (const p of ordered) {
      if (p.buildSystem?.value) buildSystem = p.buildSystem.value;
      if (p.toolchain?.value) toolchain = p.toolchain.value;
      if (p.arch?.value) arch = p.arch.value;
      if (p.buildType?.value) buildType = p.buildType.value;
      if (p.sourceDir?.value) sourceDir = p.sourceDir.value;
      if (p.outputDir?.value) outputDir = p.outputDir.value;
      if (p.outputName?.value) outputName = p.outputName.value;
      if (p.dotnetPublish !== undefined) dotnetPublish = p.dotnetPublish.value;
      if (p.useResponseFile !== undefined) useResponseFile = p.useResponseFile.value;
      if (p.fields.has('sources')) sources = p.sources.map((s) => s.value);

      for (const dep of p.dependsOn) {
        const lower = dep.value.toLowerCase();
        if (!seenDeps.has(lower)) {
          seenDeps.add(lower);
          dependsOn.push(dep.value);
        }
      }
      flags.push(...p.flags.map((s) => s.value));
      defines.push(...p.defines.map((s) => s.value));
      includeDirs.push(...p.includeDirs.map((s) => s.value));
      for (const [k, def] of p.envVars) {
        mergedRawEnv.set(k, def.value);
      }
    }

    const expandedProfileEnv = new Map<string, string>();
    const profileLookup = (name: string): string | undefined => {
      if (name === 'project_name') return projectName;
      if (name === 'base_dir') return baseDir;
      return (
        expandedProfileEnv.get(name) ??
        mergedRawEnv.get(name) ??
        expandedProjectEnv.get(name)
      );
    };

    for (const [k, v] of mergedRawEnv) {
      expandedProfileEnv.set(k, expandString(v, profileLookup) ?? v);
    }

    const fullEnv = new Map<string, string>(expandedProjectEnv);
    for (const [k, v] of expandedProfileEnv) {
      fullEnv.set(k, v);
    }

    result.set(profile.index, {
      name: profile.name?.value ?? '<unnamed>',
      inheritanceChain: chain.map((p) => p.name?.value ?? '<unnamed>'),
      hasCircularExtends: hasCycle,
      buildSystem,
      toolchain: expandString(toolchain, profileLookup),
      arch: expandString(arch, profileLookup),
      buildType: expandString(buildType, profileLookup),
      sourceDir: expandString(sourceDir, profileLookup),
      outputDir: expandString(outputDir, profileLookup),
      outputName: expandString(outputName, profileLookup),
      dotnetPublish,
      useResponseFile,
      dependsOn,
      flags: flags.map((f) => expandString(f, profileLookup) ?? f),
      defines: defines.map((d) => expandString(d, profileLookup) ?? d),
      includeDirs: includeDirs.map((d) => expandString(d, profileLookup) ?? d),
      sources: sources?.map((s) => expandString(s, profileLookup) ?? s),
      environment: fullEnv,
    });
  }

  return result;
}
