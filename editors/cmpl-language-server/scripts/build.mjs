// Bundles cmpl-language-server into a single self-contained CommonJS file
// (dist/server.js) and syncs it into editors/zed-cmpl/server/server.js so both
// the Zed and VS Code extensions share the exact same language server.
import { build } from 'esbuild';
import { copyFileSync, mkdirSync, readFileSync, statSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const root = resolve(here, '..');
const distDir = join(root, 'dist');
const outFile = join(distDir, 'server.cjs');
const { version } = JSON.parse(readFileSync(join(root, 'package.json'), 'utf8'));

mkdirSync(distDir, { recursive: true });

await build({
  entryPoints: [join(root, 'src/server.ts')],
  outfile: outFile,
  bundle: true,
  minify: true,
  platform: 'node',
  format: 'cjs',
  target: 'node20',
  define: {
    'process.env.SERVER_VERSION': JSON.stringify(version),
  },
  logLevel: 'warning',
});

const sizeKb = (statSync(outFile).size / 1024).toFixed(1);
console.log(`Built ${outFile} (${sizeKb} KB)`);

// Sync into Zed extension so include_str! bundles it cleanly
const zedServerDir = resolve(root, '../zed-cmpl/server');
mkdirSync(zedServerDir, { recursive: true });
const zedServerFile = join(zedServerDir, 'server.cjs');
copyFileSync(outFile, zedServerFile);
console.log(`Synced ${zedServerFile}`);
