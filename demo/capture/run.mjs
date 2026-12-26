// usage: node capture/run.mjs [s2 s6 ...]   (no arguments = every scene)
import fs from 'node:fs';
import path from 'node:path';
import { launch, signInPage, newContext, Rec, root, guard, until } from './lib.mjs';
import { scenes } from './scenes.mjs';

const want = process.argv.slice(2);
const ids = want.length ? want : Object.keys(scenes);
fs.mkdirSync(path.join(root, 'capture/out'), { recursive: true });
const browser = await launch();
for (const id of ids) {
  const sc = scenes[id];
  if (!sc) { console.log('unknown scene', id); continue; }
  const ctx = await newContext(browser);
  let page;
  try {
    page = sc.persona ? await signInPage(ctx, sc.persona) : await ctx.newPage();
    await sc.prep?.({ page, ctx });          // loads the page before recording starts, so no frames
    const rec = new Rec(page, id);
    await rec.start();
    await page.mouse.move(700, 420);          // forces a first frame
    await sc.run({ page, ctx, rec });
    await guard(page);
    await until(rec, sc.secs);
    const r = await rec.stop();
    fs.writeFileSync(path.join(root, 'capture/out', id + '.json'), JSON.stringify({ id, seconds: r.seconds, target: sc.secs }));
    console.log('OK  ', id, r.seconds + 's', '(target', sc.secs + 's)');
  } catch (e) {
    console.log('FAIL', id, String(e.message || e).split('\n')[0]);
    if (page) await page.screenshot({ path: path.join(root, 'capture/out', id + '.fail.png') }).catch(() => {});
    process.exitCode = 1;
  } finally {
    await ctx.close();
  }
}
await browser.close();
