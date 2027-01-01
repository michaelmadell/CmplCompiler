import {
  DocumentHighlightKind,
  SymbolKind,
  type DocumentHighlight,
  type DocumentSymbol,
  type Location,
  type Position,
  type Range,
} from 'vscode-languageserver';
import { rangeContains, type AnalyzedDocument, type ProfileEntry } from './model.js';

type SymbolTarget =
  | { kind: 'profile'; lowerName: string }
  | { kind: 'envVar'; name: string; profileIndex?: number };

function findTargetAt(doc: AnalyzedDocument, pos: Position): SymbolTarget | null {
  // 1. ${VAR} token
  for (const token of doc.varTokens) {
    if (rangeContains(token.range, pos)) {
      return { kind: 'envVar', name: token.name, profileIndex: token.profileIndex };
    }
  }

  // 2. Profile name, extends, depends_on, or profile env key
  for (const profile of doc.profiles) {
    if (profile.name && rangeContains(profile.name.rawRange, pos)) {
      return { kind: 'profile', lowerName: profile.name.value.toLowerCase() };
    }
    if (profile.extendsRef && rangeContains(profile.extendsRef.rawRange, pos)) {
      return { kind: 'profile', lowerName: profile.extendsRef.value.toLowerCase() };
    }
    for (const dep of profile.dependsOn) {
      if (rangeContains(dep.rawRange, pos)) {
        return { kind: 'profile', lowerName: dep.value.toLowerCase() };
      }
    }
    for (const envDef of profile.envVars.values()) {
      if (rangeContains(envDef.keyRange, pos)) {
        return { kind: 'envVar', name: envDef.name, profileIndex: profile.index };
      }
    }
  }

  // 3. Project env key or project_name
  for (const envDef of doc.projectEnv.values()) {
    if (rangeContains(envDef.keyRange, pos)) {
      return { kind: 'envVar', name: envDef.name };
    }
  }

  return null;
}

function findEnvDefinitionRange(
  doc: AnalyzedDocument,
  varName: string,
  profileIndex?: number,
): Range | null {
  if (varName === 'project_name') {
    return doc.projectName?.range ?? null;
  }

  if (profileIndex !== undefined) {
    // Walk inheritance chain from child -> parent to find closest profile definition
    const visited = new Set<number>();
    let cur: ProfileEntry | undefined = doc.profiles[profileIndex];
    while (cur && !visited.has(cur.index)) {
      visited.add(cur.index);
      const localDef = cur.envVars.get(varName);
      if (localDef) return localDef.keyRange;
      const parentName = cur.extendsRef?.value;
      cur = parentName ? doc.profilesByLowerName.get(parentName.toLowerCase())?.[0] : undefined;
    }
  }

  return doc.projectEnv.get(varName)?.keyRange ?? null;
}

export function provideDefinition(doc: AnalyzedDocument, pos: Position): Location[] {
  const target = findTargetAt(doc, pos);
  if (!target) return [];

  const uri = doc.textDocument.uri;

  if (target.kind === 'profile') {
    const matches = doc.profilesByLowerName.get(target.lowerName) ?? [];
    return matches
      .filter((p) => p.name)
      .map((p) => ({ uri, range: p.name!.range }));
  }

  const defRange = findEnvDefinitionRange(doc, target.name, target.profileIndex);
  return defRange ? [{ uri, range: defRange }] : [];
}

function collectOccurrences(
  doc: AnalyzedDocument,
  target: SymbolTarget,
  includeDeclaration: boolean,
): Array<{ range: Range; isWrite: boolean }> {
  const out: Array<{ range: Range; isWrite: boolean }> = [];

  if (target.kind === 'profile') {
    for (const profile of doc.profiles) {
      if (includeDeclaration && profile.name && profile.name.value.toLowerCase() === target.lowerName) {
        out.push({ range: profile.name.range, isWrite: true });
      }
      if (profile.extendsRef && profile.extendsRef.value.toLowerCase() === target.lowerName) {
        out.push({ range: profile.extendsRef.range, isWrite: false });
      }
      for (const dep of profile.dependsOn) {
        if (dep.value.toLowerCase() === target.lowerName) {
          out.push({ range: dep.range, isWrite: false });
        }
      }
    }
    return out;
  }

  // Env var occurrences
  if (includeDeclaration) {
    if (target.name === 'project_name' && doc.projectName) {
      out.push({ range: doc.projectName.range, isWrite: true });
    }
    const projDef = doc.projectEnv.get(target.name);
    if (projDef) {
      out.push({ range: projDef.keyRange, isWrite: true });
    }
    for (const profile of doc.profiles) {
      const profDef = profile.envVars.get(target.name);
      if (profDef) {
        out.push({ range: profDef.keyRange, isWrite: true });
      }
    }
  }

  for (const token of doc.varTokens) {
    if (token.name === target.name) {
      out.push({ range: token.nameRange, isWrite: false });
    }
  }

  return out;
}

export function provideReferences(
  doc: AnalyzedDocument,
  pos: Position,
  includeDeclaration: boolean,
): Location[] {
  const target = findTargetAt(doc, pos);
  if (!target) return [];
  const uri = doc.textDocument.uri;
  return collectOccurrences(doc, target, includeDeclaration).map((occ) => ({ uri, range: occ.range }));
}

export function provideDocumentHighlights(doc: AnalyzedDocument, pos: Position): DocumentHighlight[] {
  const target = findTargetAt(doc, pos);
  if (!target) return [];
  return collectOccurrences(doc, target, true).map((occ) => ({
    range: occ.range,
    kind: occ.isWrite ? DocumentHighlightKind.Write : DocumentHighlightKind.Read,
  }));
}

export function provideDocumentSymbols(doc: AnalyzedDocument): DocumentSymbol[] {
  const symbols: DocumentSymbol[] = [];

  const projectNameEntry = doc.rootFields.get('project_name');
  if (projectNameEntry) {
    symbols.push({
      name: 'project_name',
      detail: doc.projectName?.value,
      kind: SymbolKind.String,
      range: projectNameEntry.pairRange,
      selectionRange: projectNameEntry.keyRange,
    });
  }

  const envEntry = doc.rootFields.get('environment');
  if (envEntry) {
    const children: DocumentSymbol[] = [...doc.projectEnv.values()].map((ev) => ({
      name: ev.name,
      detail: ev.value,
      kind: SymbolKind.Variable,
      range: ev.pairRange,
      selectionRange: ev.keyRange,
    }));
    symbols.push({
      name: 'environment',
      kind: SymbolKind.Namespace,
      range: envEntry.pairRange,
      selectionRange: envEntry.keyRange,
      children,
    });
  }

  const profilesEntry = doc.rootFields.get('profiles');
  if (profilesEntry) {
    const profileSymbols: DocumentSymbol[] = doc.profiles.map((profile) => {
      const resolved = doc.resolvedProfiles.get(profile.index);
      const detailParts: string[] = [];
      if (resolved?.buildSystem) detailParts.push(resolved.buildSystem);
      if (profile.extendsRef) detailParts.push(`extends ${profile.extendsRef.value}`);
      return {
        name: profile.name?.value ?? `<profile #${profile.index + 1}>`,
        detail: detailParts.join(' · ') || undefined,
        kind: SymbolKind.Class,
        range: profile.range,
        selectionRange: profile.name?.range ?? profile.range,
      };
    });

    symbols.push({
      name: 'profiles',
      detail: `${doc.profiles.length} profile(s)`,
      kind: SymbolKind.Array,
      range: profilesEntry.pairRange,
      selectionRange: profilesEntry.keyRange,
      children: profileSymbols,
    });
  }

  return symbols;
}
