// Builds remotion/props.json (durations, captions, clips, audio), copies clips and audio into public/, and writes an .srt per cut.
import fs from 'node:fs'; import path from 'node:path'; import { fileURLToPath } from 'node:url';
import { spawnSync } from 'node:child_process';
const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const vo = JSON.parse(fs.readFileSync(path.join(root, 'voiceover.json'), 'utf8'));
const fps = 30, pad = 0.5;
const dur = (f) => { const r = spawnSync('ffprobe', ['-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', f], { encoding: 'utf8' }); if (r.error) throw new Error('ffprobe not found on PATH (it ships with ffmpeg)'); return parseFloat(r.stdout); };
for (const d of ['clips', 'audio']) fs.mkdirSync(path.join(root, 'public', d), { recursive: true });
const props = {};
for (const [cutName, cut] of Object.entries(vo.cuts)) {
  let t = 0; const scenes = [];
  for (const id of cut.scenes) {
    const s = vo.scenes.find((x) => x.id === id); const text = s[cut.key] || s.line;
    const words = text.split(/\s+/).length; const card = !!s.cardTitle;
    const wav = path.join(root, 'audio', `${cutName}-${id}.wav`); const hasAudio = fs.existsSync(wav);
    let secs = Math.max(s.secs * (cut.scale || 1), words / 2.2 + 0.3);
    if (hasAudio) { fs.copyFileSync(wav, path.join(root, 'public/audio', `${cutName}-${id}.wav`)); secs = Math.max(secs, dur(wav) + pad); }
    let clip = null;
    if (!card) {
      const src = path.join(root, 'capture/out', id + '.mp4');
      if (!fs.existsSync(src)) { console.log('missing clip', id, '(scene skipped)'); continue; }
      fs.copyFileSync(src, path.join(root, 'public/clips', id + '.mp4')); clip = `clips/${id}.mp4`;
      secs = Math.min(secs, dur(src));
    }
    const frames = Math.round(secs * fps);
    scenes.push({ id, clip, audio: hasAudio ? `audio/${cutName}-${id}.wav` : null, from: t, frames, section: s.section, caption: s.caption, line: text, card, cardTitle: s.cardTitle, cardSub: s.cardSub });
    t += frames;
  }
  props[cutName] = { fps, w: cut.w, h: cut.h, total: t, scenes };
  console.log(cutName, (t / fps).toFixed(1) + 's', scenes.length + ' scenes');
}
fs.writeFileSync(path.join(root, 'remotion/props.json'), JSON.stringify(props, null, 1));
fs.mkdirSync(path.join(root, 'out'), { recursive: true });
for (const [n, p] of Object.entries(props)) {
  const ts = (f) => { const ms = Math.round((f / p.fps) * 1000); const h = String(Math.floor(ms / 3600000)).padStart(2, '0'), m = String(Math.floor(ms / 60000) % 60).padStart(2, '0'), sec = String(Math.floor(ms / 1000) % 60).padStart(2, '0'); return `${h}:${m}:${sec},${String(ms % 1000).padStart(3, '0')}`; };
  fs.writeFileSync(path.join(root, 'out', `timesheets-demo-${n.toLowerCase()}.srt`), p.scenes.map((s, i) => `${i + 1}\n${ts(s.from + 6)} --> ${ts(s.from + s.frames - 6)}\n${s.line}\n`).join('\n'));
}
