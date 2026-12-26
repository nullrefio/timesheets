// Capture helpers: persona sign-in, a pausable CDP screencast recorder, an in-page cursor, guards.
import { chromium } from 'playwright-core';
import fs from 'node:fs';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
export const root = path.resolve(here, '..');
export const cfg = JSON.parse(fs.readFileSync(path.join(root, 'scenes.json'), 'utf8'));
export const BASE = (process.env.DEMO_BASE_URL || cfg.baseUrl).replace(/\/$/, '');
// CHROME_PATH points at a Chrome/Chromium to use; without it Playwright's own Chromium is used (npm run browser installs it).
const CHROME = process.env.CHROME_PATH || undefined;

// The page text is checked for the demo password and "localhost", so a take that shows either fails. A local site is allowed on purpose.
export const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

export async function launch() {
  return chromium.launch({
    executablePath: CHROME,
    args: ['--no-sandbox', '--hide-scrollbars', '--force-device-scale-factor=' + cfg.viewport.deviceScaleFactor],
  });
}

// Cursor + click ripple drawn inside the page, so they land in the screencast.
const CURSOR_INIT = `(() => {
  if (window.__demoCursor) return; window.__demoCursor = true;
  const mk = () => {
    const c = document.createElement('div');
    c.id = '__dc';
    c.style.cssText = 'position:fixed;left:0;top:0;width:26px;height:26px;z-index:2147483647;pointer-events:none;transform:translate(-100px,-100px);filter:drop-shadow(0 2px 3px rgba(0,0,0,.35))';
    c.innerHTML = '<svg width="26" height="26" viewBox="0 0 24 24"><path d="M3 2l7.5 19 2.6-7.9L21 10.5z" fill="#fff" stroke="#111" stroke-width="1.6" stroke-linejoin="round"/></svg>';
    document.documentElement.appendChild(c);
    addEventListener('mousemove', e => { c.style.transform = 'translate(' + e.clientX + 'px,' + e.clientY + 'px)'; }, true);
    addEventListener('mousedown', e => {
      const r = document.createElement('div');
      r.style.cssText = 'position:fixed;z-index:2147483646;pointer-events:none;border-radius:50%;border:3px solid #F5B73D;width:12px;height:12px;left:' + (e.clientX - 6) + 'px;top:' + (e.clientY - 6) + 'px;opacity:.9;transition:all .5s ease-out';
      document.documentElement.appendChild(r);
      requestAnimationFrame(() => { r.style.width = '56px'; r.style.height = '56px'; r.style.left = (e.clientX - 28) + 'px'; r.style.top = (e.clientY - 28) + 'px'; r.style.opacity = '0'; });
      setTimeout(() => r.remove(), 600);
    }, true);
  };
  if (document.documentElement) mk(); else addEventListener('DOMContentLoaded', mk);
})();`;

// Light theme every time, whatever the machine prefers.
const INIT = `try { localStorage.setItem('theme', 'light'); localStorage.setItem('timesheets:theme', 'light'); } catch {}`;

export async function newContext(browser) {
  const v = cfg.viewport;
  const ctx = await browser.newContext({
    viewport: { width: v.width, height: v.height },
    deviceScaleFactor: v.deviceScaleFactor,
    reducedMotion: 'no-preference',
    timezoneId: 'America/Los_Angeles',
    locale: 'en-US',
    colorScheme: 'light',
  });
  await ctx.addInitScript(INIT);
  await ctx.addInitScript(CURSOR_INIT);
  return ctx;
}

// Sign in on the sign-in page before recording starts. The app keeps its token in sessionStorage, which belongs to the tab,
// so the same page is used for the scene. The password is typed here, off camera, and never shown (guard() checks).
export async function signInPage(ctx, key) {
  const p = cfg.personas[key];
  if (!p) throw new Error('unknown persona ' + key);
  const page = await ctx.newPage();
  await page.goto(BASE + '/login', { waitUntil: 'networkidle' });
  await page.getByLabel('Email').fill(p.email);
  await page.getByLabel('Password').fill(cfg.demoPassword);
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await page.waitForURL((u) => !u.pathname.startsWith('/login'), { timeout: 20000 });
  await page.waitForLoadState('networkidle').catch(() => {});
  return page;
}

// Pausable CDP screencast -> frames -> mp4 (variable frame timing through the ffmpeg concat demuxer).
export class Rec {
  constructor(page, name) {
    this.page = page; this.name = name; this.frames = []; this.paused = false;
    this.dir = path.join(root, 'capture/out', name + '.frames');
    this.shift = 0; this.lastRaw = null; this.lastOut = 0; this.resumeFlag = false;
  }
  async start() {
    fs.rmSync(this.dir, { recursive: true, force: true }); fs.mkdirSync(this.dir, { recursive: true });
    this.cdp = await this.page.context().newCDPSession(this.page);
    this.cdp.on('Page.screencastFrame', async (f) => {
      if (this.base == null) this.base = f.metadata.timestamp;
      const raw = f.metadata.timestamp - this.base;
      this.cdp.send('Page.screencastFrameAck', { sessionId: f.sessionId }).catch(() => {});
      if (this.paused) { this.lastRaw = raw; return; }
      if (this.resumeFlag) { this.shift += raw - (this.lastRaw ?? raw) - 0.04; this.resumeFlag = false; }
      const t = Math.max(raw - this.shift, this.lastOut + 0.001);
      this.lastRaw = raw; this.lastOut = t;
      const file = path.join(this.dir, String(this.frames.length).padStart(6, '0') + '.jpg');
      fs.writeFileSync(file, Buffer.from(f.data, 'base64'));
      this.frames.push({ file, t });
    });
    const v = cfg.viewport;
    await this.cdp.send('Page.startScreencast', { format: 'jpeg', quality: 92, maxWidth: Math.round(v.width * v.deviceScaleFactor), maxHeight: Math.round(v.height * v.deviceScaleFactor), everyNthFrame: 1 });
    this.t0 = Date.now();
    return this;
  }
  pause() { this.paused = true; this.pAt = Date.now(); }
  resume() { this.paused = false; this.resumeFlag = true; this.pausedMs = (this.pausedMs || 0) + (Date.now() - this.pAt); }
  elapsed() { return (Date.now() - this.t0 - (this.pausedMs || 0) - (this.paused ? Date.now() - this.pAt : 0)) / 1000; }
  // Run fn with recording paused (page loads, spinners).
  async hidden(fn) { this.pause(); try { return await fn(); } finally { await sleep(250); this.resume(); } }
  async stop(tailSeconds = cfg.tailHoldSeconds) {
    await sleep(400);
    await this.cdp.send('Page.stopScreencast').catch(() => {});
    if (!this.frames.length) throw new Error('no frames recorded for ' + this.name);
    const list = [];
    const last = this.frames[this.frames.length - 1];
    tailSeconds = Math.max(tailSeconds, this.elapsed() - last.t + tailSeconds);
    const q = (f) => f.replace(/\\/g, '/').replace(/'/g, "'\\''");
    this.frames.forEach((f, i) => {
      const next = this.frames[i + 1];
      const d = next ? next.t - f.t : tailSeconds;
      list.push(`file '${q(f.file)}'`, `duration ${Math.max(d, 0.001).toFixed(4)}`);
    });
    list.push(`file '${q(last.file)}'`);
    const listFile = path.join(this.dir, 'list.txt'); fs.writeFileSync(listFile, list.join('\n'));
    const out = path.join(root, 'capture/out', this.name + '.mp4');
    const r = spawnSync('ffmpeg', ['-y', '-loglevel', 'error', '-f', 'concat', '-safe', '0', '-i', listFile, '-vf', `fps=${cfg.fps},scale=1920:1080:flags=lanczos,format=yuv420p`, '-c:v', 'libx264', '-crf', '17', '-preset', 'medium', '-movflags', '+faststart', out], { encoding: 'utf8' });
    if (r.error) throw new Error('ffmpeg not found on PATH: ' + r.error.message);
    if (r.status !== 0) throw new Error('ffmpeg: ' + r.stderr);
    const dur = last.t + tailSeconds;
    fs.rmSync(this.dir, { recursive: true, force: true });
    return { out, seconds: +dur.toFixed(2) };
  }
}

// ---- interaction helpers -------------------------------------------------
let mx = 700, my = 400;
export async function glide(page, x, y, steps = 28, ms = 14) {
  const sx = mx, sy = my;
  for (let i = 1; i <= steps; i++) {
    const t = i / steps, e = t < 0.5 ? 2 * t * t : 1 - Math.pow(-2 * t + 2, 2) / 2;
    await page.mouse.move(sx + (x - sx) * e, sy + (y - sy) * e);
    await sleep(ms);
  }
  mx = x; my = y;
}
export async function center(loc) {
  await loc.first().scrollIntoViewIfNeeded().catch(() => {});
  const b = await loc.first().boundingBox();
  if (!b) throw new Error('no bounding box');
  return { x: b.x + b.width / 2, y: b.y + b.height / 2 };
}
export async function moveTo(page, loc) { const c = await center(loc); await glide(page, c.x, c.y); return c; }
export async function clickOn(page, loc, { wait = 500 } = {}) {
  await moveTo(page, loc); await sleep(180); await page.mouse.down(); await sleep(70); await page.mouse.up(); await sleep(wait);
}
// Click if the thing is there; a missing optional element must not sink the whole take.
export async function tryClick(page, loc, opts) {
  if (await loc.first().isVisible().catch(() => false)) { await clickOn(page, loc, opts); return true; }
  return false;
}
export async function settle(page, ms = 700) {
  await page.waitForLoadState('networkidle').catch(() => {});
  await page.waitForFunction(() => !document.querySelector('.spinner,.skel,[aria-busy="true"]'), null, { timeout: 8000 }).catch(() => {});
  await sleep(ms);
}
export async function go(page, route) { await page.goto(BASE + route, { waitUntil: 'networkidle' }); await settle(page); }
export async function smoothScroll(page, dy, steps = 30, ms = 22) {
  for (let i = 0; i < steps; i++) { await page.mouse.wheel(0, dy / steps); await sleep(ms); }
}
// Fail the take if forbidden text (the demo password, localhost) is on screen.
export async function guard(page) {
  const txt = (await page.evaluate(() => document.body.innerText)).toLowerCase();
  const hit = cfg.guards.forbiddenText.find((s) => txt.includes(s.toLowerCase()));
  if (hit && !(process.env.DEMO_ALLOW_LOCAL && /localhost|127\.0\.0\.1/.test(hit))) throw new Error(`guard: "${hit}" is on screen at ${page.url()}`);
}
// Wait with the recording running; pads a scene to its target length.
export async function until(rec, seconds) {
  while (rec.elapsed() < seconds) await sleep(100);
  rec.lastOut = Math.max(rec.lastOut, seconds);
}
