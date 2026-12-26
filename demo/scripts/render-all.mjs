// node scripts/render-all.mjs [Cut ...]  -> prepare, render each cut, poster. A cut with audio is named "-voiced", otherwise "-silent".
import fs from 'node:fs'; import path from 'node:path'; import { spawnSync } from 'node:child_process'; import { fileURLToPath } from 'node:url';
const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const win = process.platform === 'win32';
const run = (a) => { const r = spawnSync(a[0], a.slice(1), { cwd: root, stdio: 'inherit', shell: win }); if (r.status) process.exit(r.status); };
run(['node', 'scripts/prepare.mjs']);
const props = JSON.parse(fs.readFileSync(path.join(root, 'remotion/props.json'), 'utf8'));
const cuts = process.argv.slice(2).length ? process.argv.slice(2) : Object.keys(props);
for (const c of cuts) {
  if (!props[c]) { console.log('unknown cut', c); continue; }
  const voiced = props[c].scenes.some((s) => s.audio);
  const out = `out/timesheets-demo-${c.toLowerCase()}${voiced ? '-voiced' : '-silent'}.mp4`;
  run(['npx', 'remotion', 'render', 'remotion/index.ts', c, out, '--crf=18', '--concurrency=2']);
}
const first = props.Walkthrough || Object.values(props)[0];
run(['npx', 'remotion', 'still', 'remotion/index.ts', props.Walkthrough ? 'Walkthrough' : Object.keys(props)[0], 'out/timesheets-demo-poster.png', '--frame=' + Math.max(first.scenes[0].frames - 5, 0)]);
