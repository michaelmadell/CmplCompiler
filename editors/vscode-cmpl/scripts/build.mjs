// Bundles the VS Code extension client (src/extension.ts -> dist/extension.js)
// and copies the shared cmpl-language-server bundle into dist/server/server.cjs.
import { build } from 'esbuild';
import { copyFileSync, existsSync, mkdirSync, statSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const root = resolve(here, '..');
const distDir = join(root, 'dist');
const serverDestDir = join(distDir, 'server');
const serverSource = resolve(root, '../cmpl-language-server/dist/server.cjs');

if (!existsSync(serverSource)) {
  throw new Error(
    `Shared language server bundle missing at ${serverSource}. Run "npm run build" in editors/cmpl-language-server first.`,
  );
}

mkdirSync(serverDestDir, { recursive: true });

await build({
  entryPoints: [join(root, 'src/extension.ts')],
  outfile: join(distDir, 'extension.js'),
  bundle: true,
  minify: true,
  platform: 'node',
  format: 'cjs',
  target: 'node20',
  external: ['vscode'],
  logLevel: 'warning',
});

const extSizeKb = (statSync(join(distDir, 'extension.js')).size / 1024).toFixed(1);
console.log(`Built dist/extension.js (${extSizeKb} KB)`);

const serverDest = join(serverDestDir, 'server.cjs');
copyFileSync(serverSource, serverDest);
console.log(`Copied ${serverSource} -> ${serverDest}`);
