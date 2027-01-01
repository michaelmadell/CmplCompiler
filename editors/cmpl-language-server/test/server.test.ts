import { spawn } from 'node:child_process';
import { existsSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import { DiagnosticSeverity } from 'vscode-languageserver';
import { TextDocument } from 'vscode-languageserver-textdocument';
import { provideCompletion } from '../src/completion.js';
import { provideDiagnostics } from '../src/diagnostics.js';
import { provideHover } from '../src/hover.js';
import { analyzeDocument } from '../src/model.js';
import {
  provideDefinition,
  provideDocumentHighlights,
  provideDocumentSymbols,
  provideReferences,
} from '../src/navigation.js';

const here = dirname(fileURLToPath(import.meta.url));
const distServer = resolve(here, '../dist/server.cjs');

const SAMPLE = `project_name: "demo"
cmpl_version: "1.0"

environment:
  OUT_ROOT: "\${base_dir}/dist"
  SHARED: "from-project"

profiles:
  - name: "core"
    build_system: "direct"
    toolchain: "msvc"
    arch: "x64"
    build_type: "Release"
    source_dir: "src/core"
    output_dir: "\${OUT_ROOT}/core"
    flags: ["-O2"]

  - name: "app"
    extends: "core"
    depends_on:
      - "core"
    output_dir: "\${OUT_ROOT}/\${project_name}"
    environment:
      SHARED: "from-app"
    post_build:
      - "echo \${SHARED}"
`;

function makeDoc(text: string, uri = 'file:///workspace/project/demo.cmpl') {
  return analyzeDocument(TextDocument.create(uri, 'cmpl', 1, text));
}

function posOf(text: string, needle: string, offset = 0) {
  const idx = text.indexOf(needle);
  if (idx < 0) throw new Error(`Needle not found: ${needle}`);
  const td = TextDocument.create('file:///test.cmpl', 'cmpl', 1, text);
  return td.positionAt(idx + offset);
}

describe('cmpl-language-server analysis & features', () => {
  it('provides rich Markdown hover on keys, enums, toolchains, ${VAR}, and profile refs', () => {
    const doc = makeDoc(SAMPLE);

    const buildSysKeyHover = provideHover(doc, posOf(SAMPLE, 'build_system', 2));
    expect(buildSysKeyHover?.contents).toMatchObject({ kind: 'markdown' });
    expect((buildSysKeyHover!.contents as { value: string }).value).toContain('**build_system**');
    expect((buildSysKeyHover!.contents as { value: string }).value).toContain('```yaml');

    const directValHover = provideHover(doc, posOf(SAMPLE, '"direct"', 2));
    expect((directValHover!.contents as { value: string }).value).toContain('**`direct`**');

    const msvcHover = provideHover(doc, posOf(SAMPLE, '"msvc"', 2));
    expect((msvcHover!.contents as { value: string }).value).toContain('VsDevCmd.bat');

    const projectNameVarHover = provideHover(doc, posOf(SAMPLE, '${project_name}', 3));
    expect((projectNameVarHover!.contents as { value: string }).value).toContain('Current value: `demo`');

    const overrideVarHover = provideHover(doc, posOf(SAMPLE, '${SHARED}', 3));
    expect((overrideVarHover!.contents as { value: string }).value).toContain('Resolved value: `from-app`');
    expect((overrideVarHover!.contents as { value: string }).value).toContain('Overrides project-level');

    const extendsHover = provideHover(doc, posOf(SAMPLE, 'extends: "core"', 10));
    expect((extendsHover!.contents as { value: string }).value).toContain('**Profile `core`**');
    expect((extendsHover!.contents as { value: string }).value).toContain('build_system: "direct"');
    expect((extendsHover!.contents as { value: string }).value).toContain('toolchain: "msvc"');
  });

  it('supports go-to-definition, references, highlights, and document symbols', () => {
    const doc = makeDoc(SAMPLE);

    // Go to definition on extends: "core"
    const defExtends = provideDefinition(doc, posOf(SAMPLE, 'extends: "core"', 10));
    expect(defExtends).toHaveLength(1);
    expect(defExtends[0]!.range.start.line).toBe(8);

    // Go to definition on ${SHARED} jumps to profile-level SHARED override
    const defVar = provideDefinition(doc, posOf(SAMPLE, '${SHARED}', 3));
    expect(defVar).toHaveLength(1);
    expect(defVar[0]!.range.start.line).toBe(23);

    // References to "core" find name + extends + depends_on
    const refs = provideReferences(doc, posOf(SAMPLE, 'name: "core"', 8), true);
    expect(refs).toHaveLength(3);

    const highlights = provideDocumentHighlights(doc, posOf(SAMPLE, 'name: "core"', 8));
    expect(highlights).toHaveLength(3);

    // Document symbols include project_name, environment, and profiles with children
    const symbols = provideDocumentSymbols(doc);
    const profilesSym = symbols.find((s) => s.name === 'profiles');
    expect(profilesSym?.children).toHaveLength(2);
    expect(profilesSym?.children?.[1]?.detail).toContain('extends core');
  });

  it('provides context-aware completions for keys, enums, profile refs, and ${VAR}', () => {
    const doc = makeDoc(SAMPLE);

    // Profile name completions inside extends: (should exclude self "app")
    const extendsItems = provideCompletion(doc, posOf(SAMPLE, 'extends: "core"', 10), false);
    expect(extendsItems.map((i) => i.label)).toContain('core');
    expect(extendsItems.map((i) => i.label)).not.toContain('app');

    // Variable completions when typing ${
    const varText = SAMPLE.replace('echo ${SHARED}', 'echo ${');
    const varDoc = makeDoc(varText);
    const varItems = provideCompletion(varDoc, posOf(varText, 'echo ${', 7), false);
    expect(varItems.map((i) => i.label)).toEqual(
      expect.arrayContaining(['project_name', 'base_dir', 'OUT_ROOT', 'SHARED']),
    );
  });

  it('reports accurate inheritance-aware diagnostics and zero errors on valid files', () => {
    expect(provideDiagnostics(makeDoc(SAMPLE))).toEqual([]);

    const broken = `project_name: "broken"
extra_typo: "hi"
profiles:
  - name: "a"
    extends: "b"
    depends_on: ["missing"]
  - name: "b"
    extends: "a"
    build_system: "bazel"
    arch: "riscv64"
    source_dir: "src"
`;
    const diags = provideDiagnostics(makeDoc(broken));
    const messages = diags.map((d) => d.message);

    expect(diags.some((d) => d.severity === DiagnosticSeverity.Warning && d.message.includes('extra_typo'))).toBe(true);
    expect(messages.some((m) => m.includes('Circular profile inheritance'))).toBe(true);
    expect(messages.some((m) => m.includes("depends_on unknown profile 'missing'"))).toBe(true);
    expect(messages.some((m) => m.includes("unknown build_system 'bazel'"))).toBe(true);
    expect(messages.some((m) => m.includes("unknown arch 'riscv64'"))).toBe(true);
  });
});

describe('bundled dist/server.js stdio LSP protocol', () => {
  it('handles initialize, didOpen, hover, and shutdown over stdio', async () => {
    expect(existsSync(distServer)).toBe(true);

    const child = spawn(process.execPath, [distServer, '--stdio'], {
      stdio: ['pipe', 'pipe', 'pipe'],
    });

    let buffer = Buffer.alloc(0);
    const responses = new Map<number, (msg: Record<string, unknown>) => void>();

    child.stdout.on('data', (chunk: Buffer) => {
      buffer = Buffer.concat([buffer, chunk]);
      while (true) {
        const headerEnd = buffer.indexOf('\r\n\r\n');
        if (headerEnd < 0) break;
        const header = buffer.subarray(0, headerEnd).toString('ascii');
        const match = /Content-Length:\s*(\d+)/i.exec(header);
        if (!match) break;
        const length = Number(match[1]);
        const bodyStart = headerEnd + 4;
        if (buffer.length < bodyStart + length) break;
        const body = buffer.subarray(bodyStart, bodyStart + length).toString('utf8');
        buffer = buffer.subarray(bodyStart + length);
        const parsed = JSON.parse(body) as Record<string, unknown>;
        if (typeof parsed['id'] === 'number' && responses.has(parsed['id'])) {
          responses.get(parsed['id'])!(parsed);
          responses.delete(parsed['id']);
        }
      }
    });

    const send = (payload: Record<string, unknown>) => {
      const json = JSON.stringify({ jsonrpc: '2.0', ...payload });
      const msg = `Content-Length: ${Buffer.byteLength(json, 'utf8')}\r\n\r\n${json}`;
      child.stdin.write(msg);
    };

    const request = (id: number, method: string, params: unknown) =>
      new Promise<Record<string, unknown>>((resolvePromise) => {
        responses.set(id, resolvePromise);
        send({ id, method, params });
      });

    try {
      const init = await request(1, 'initialize', {
        processId: null,
        rootUri: null,
        capabilities: {},
      });
      expect((init['result'] as Record<string, unknown>)['serverInfo']).toMatchObject({
        name: 'cmpl-language-server',
      });

      send({ method: 'initialized', params: {} });
      send({
        method: 'textDocument/didOpen',
        params: {
          textDocument: {
            uri: 'file:///workspace/demo.cmpl',
            languageId: 'cmpl',
            version: 1,
            text: SAMPLE,
          },
        },
      });

      const hoverRes = await request(2, 'textDocument/hover', {
        textDocument: { uri: 'file:///workspace/demo.cmpl' },
        position: posOf(SAMPLE, 'extends: "core"', 10),
      });
      const hoverResult = hoverRes['result'] as { contents: { value: string } };
      expect(hoverResult.contents.value).toContain('**Profile `core`**');

      await request(3, 'shutdown', null);
      send({ method: 'exit', params: null });
    } finally {
      child.kill();
    }
  });
});
