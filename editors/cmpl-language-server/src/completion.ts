import {
  CompletionItemKind,
  InsertTextFormat,
  MarkupKind,
  type CompletionItem,
  type Position,
} from 'vscode-languageserver';
import {
  BUILTIN_VARS,
  PROFILE_FIELDS,
  PROFILE_FIELD_MAP,
  ROOT_FIELDS,
  formatEnumValueDoc,
  formatFieldDoc,
  type FieldDoc,
} from './docs.js';
import { rangeContains, type AnalyzedDocument, type ProfileEntry } from './model.js';

function keyCompletionItem(field: FieldDoc, snippets: boolean): CompletionItem {
  let insertText = `${field.name}: `;
  let format: InsertTextFormat = InsertTextFormat.PlainText;

  if (snippets) {
    format = InsertTextFormat.Snippet;
    if (field.type === 'string') {
      insertText = `${field.name}: "$1"`;
    } else if (field.type === 'boolean') {
      insertText = `${field.name}: \${1|true,false|}`;
    } else if (field.type === 'string[]') {
      insertText = `${field.name}:\n  - "$1"`;
    } else if (field.type === 'map') {
      insertText = `${field.name}:\n  \${1:KEY}: "\${2:value}"`;
    } else if (field.type === 'profiles') {
      insertText = `${field.name}:\n  - name: "\${1:default}"\n    build_system: "\${2|direct,cmake,dotnet,msbuild|}"\n    source_dir: "\${3:src}"`;
    }
  }

  return {
    label: field.name,
    kind: CompletionItemKind.Property,
    detail: field.summary,
    documentation: { kind: MarkupKind.Markdown, value: formatFieldDoc(field) },
    insertText,
    insertTextFormat: format,
  };
}

function profileAtPosition(doc: AnalyzedDocument, pos: Position): ProfileEntry | undefined {
  for (const profile of doc.profiles) {
    if (rangeContains(profile.range, pos)) return profile;
  }
  // If cursor is on an empty indented line immediately after the last profile under `profiles:`
  const profilesEntry = doc.rootFields.get('profiles');
  if (profilesEntry && pos.line > profilesEntry.keyRange.start.line) {
    let candidate: ProfileEntry | undefined;
    for (const profile of doc.profiles) {
      if (profile.range.start.line <= pos.line) candidate = profile;
    }
    return candidate;
  }
  return undefined;
}

function varCompletions(doc: AnalyzedDocument, profile: ProfileEntry | undefined): CompletionItem[] {
  const items: CompletionItem[] = [];
  const seen = new Set<string>();

  for (const builtin of BUILTIN_VARS) {
    seen.add(builtin.name);
    const curVal = builtin.name === 'project_name' ? doc.projectName?.value : doc.baseDir;
    items.push({
      label: builtin.name,
      kind: CompletionItemKind.Constant,
      detail: curVal ? `Built-in (${curVal})` : 'Built-in variable',
      documentation: { kind: MarkupKind.Markdown, value: `**\`\${${builtin.name}}\`**\n\n${builtin.doc}` },
      insertText: builtin.name,
    });
  }

  if (profile) {
    const resolved = doc.resolvedProfiles.get(profile.index);
    if (resolved) {
      for (const [k, v] of resolved.environment) {
        if (seen.has(k)) continue;
        seen.add(k);
        items.push({
          label: k,
          kind: CompletionItemKind.Variable,
          detail: `Environment (${v})`,
          documentation: {
            kind: MarkupKind.Markdown,
            value: `**\`\${${k}}\`**\n\nResolved value: \`${v}\``,
          },
          insertText: k,
        });
      }
    }
  }

  for (const [k, def] of doc.projectEnv) {
    if (seen.has(k)) continue;
    seen.add(k);
    items.push({
      label: k,
      kind: CompletionItemKind.Variable,
      detail: `Project env (${def.value})`,
      documentation: {
        kind: MarkupKind.Markdown,
        value: `**\`\${${k}}\`** *(project environment)*\n\nValue: \`${def.value}\``,
      },
      insertText: k,
    });
  }

  return items;
}

function profileRefCompletions(doc: AnalyzedDocument, selfProfile: ProfileEntry | undefined): CompletionItem[] {
  const selfName = selfProfile?.name?.value.toLowerCase();
  const items: CompletionItem[] = [];

  for (const p of doc.profiles) {
    if (!p.name) continue;
    if (selfName && p.name.value.toLowerCase() === selfName) continue;
    const resolved = doc.resolvedProfiles.get(p.index);
    const detail = resolved?.buildSystem ? `Profile [${resolved.buildSystem}]` : 'Profile';
    items.push({
      label: p.name.value,
      kind: CompletionItemKind.Reference,
      detail,
      documentation: {
        kind: MarkupKind.Markdown,
        value: `**Profile \`${p.name.value}\`**${resolved?.buildSystem ? `\n\nBuild system: \`${resolved.buildSystem}\`` : ''}${resolved?.outputDir ? `\n\nOutput dir: \`${resolved.outputDir}\`` : ''}`,
      },
    });
  }

  return items;
}

function valueCompletionsForField(
  doc: AnalyzedDocument,
  fieldName: string,
  profile: ProfileEntry | undefined,
): CompletionItem[] {
  if (fieldName === 'extends' || fieldName === 'depends_on') {
    return profileRefCompletions(doc, profile);
  }

  const field = PROFILE_FIELD_MAP.get(fieldName);
  if (!field) return [];

  if (field.type === 'boolean') {
    return [
      { label: 'true', kind: CompletionItemKind.Value },
      { label: 'false', kind: CompletionItemKind.Value },
    ];
  }

  if (field.values) {
    return field.values.map((val) => ({
      label: val.value,
      kind: CompletionItemKind.EnumMember,
      detail: val.summary,
      documentation: { kind: MarkupKind.Markdown, value: formatEnumValueDoc(field, val) },
    }));
  }

  return [];
}

export function provideCompletion(
  doc: AnalyzedDocument,
  pos: Position,
  snippets: boolean,
): CompletionItem[] {
  const lineText = doc.textDocument.getText({
    start: { line: pos.line, character: 0 },
    end: pos,
  });

  // Ignore inside comments
  const trimmed = lineText.trimStart();
  if (trimmed.startsWith('#')) return [];

  const profile = profileAtPosition(doc, pos);

  // 1. Inside `${...` variable interpolation anywhere on the line
  if (/\$\{[A-Za-z0-9_]*$/.test(lineText)) {
    return varCompletions(doc, profile);
  }

  // 2. Value position after `key: ...` on the same line
  const keyValMatch = /^\s*(?:-\s+)?([A-Za-z_][A-Za-z0-9_]*)\s*:\s*(.*)$/.exec(lineText);
  if (keyValMatch) {
    const fieldName = keyValMatch[1]!;
    const afterColon = keyValMatch[2]!;
    // Handle inline array values like `depends_on: ["...`
    if (fieldName === 'depends_on' || fieldName === 'extends' || PROFILE_FIELD_MAP.has(fieldName)) {
      if (afterColon.trim().length === 0 || /^["']?[A-Za-z0-9_./-]*$/.test(afterColon.trim()) || afterColon.includes('[')) {
        return valueCompletionsForField(doc, fieldName, profile);
      }
    }
    return [];
  }

  // 3. List item under `depends_on:` (e.g. `      - "`)
  if (/^\s*-\s*["']?[A-Za-z0-9_.-]*$/.test(lineText) && profile) {
    const dependsEntry = profile.fields.get('depends_on');
    if (dependsEntry && pos.line > dependsEntry.keyRange.start.line) {
      // Confirm no other profile key started between depends_on and current line
      const anyKeyBetween = profile.allFields.some(
        (f) => f.keyRange.start.line > dependsEntry.keyRange.start.line && f.keyRange.start.line <= pos.line,
      );
      if (!anyKeyBetween) {
        return profileRefCompletions(doc, profile);
      }
    }
  }

  // 4. Key position: determine root vs profile scope by indentation
  const indent = lineText.length - trimmed.length;
  const profilesEntry = doc.rootFields.get('profiles');
  const inProfilesSection =
    profilesEntry !== undefined && pos.line > profilesEntry.keyRange.start.line && (indent >= 2 || trimmed.startsWith('-'));

  if (inProfilesSection) {
    const existingKeys = new Set(profile?.fields.keys() ?? []);
    return PROFILE_FIELDS
      .filter((f) => !existingKeys.has(f.name))
      .map((f) => keyCompletionItem(f, snippets));
  }

  if (indent === 0) {
    const existingRoot = new Set(doc.rootFields.keys());
    return ROOT_FIELDS
      .filter((f) => !existingRoot.has(f.name))
      .map((f) => keyCompletionItem(f, snippets));
  }

  return [];
}
