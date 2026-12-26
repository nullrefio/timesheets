// Narration. node scripts/tts.mjs --ssml-only   (words-per-second table, no API)  |  node scripts/tts.mjs [Walkthrough]
// Google Cloud Text-to-Speech with a Gemini voice. Auth: a gcloud login (gcloud auth login) on the project in voiceover.json,
// or GOOGLE_TTS_API_KEY (falls back to the Chirp 3 HD voice of the same name). Existing audio/<Cut>-<id>.wav files are kept; delete one to redo it.
import fs from 'node:fs'; import { execSync } from 'node:child_process'; import path from 'node:path'; import { fileURLToPath } from 'node:url';
const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const vo = JSON.parse(fs.readFileSync(path.join(root, 'voiceover.json'), 'utf8'));
const byId = Object.fromEntries(vo.scenes.map((s) => [s.id, s]));
const say = (t) => Object.entries(vo.aliases).reduce((a, [k, v]) => a.split(k).join(v), t);
const only = process.argv.includes('--ssml-only');
const cuts = process.argv.slice(2).filter((a) => !a.startsWith('--'));
const todo = cuts.length ? cuts : Object.keys(vo.cuts);
fs.mkdirSync(path.join(root, 'audio'), { recursive: true });
const key = process.env.GOOGLE_TTS_API_KEY || process.env.GEMINI_API_KEY;
let bad = 0;
for (const c of todo) {
  const cut = vo.cuts[c];
  for (const id of cut.scenes) {
    const s = byId[id]; const text = s[cut.key] || s.line; const words = text.split(/\s+/).length;
    const wps = words / Math.max(s.secs * (cut.scale || 1), words / 2.2 + 0.3);
    const flag = wps > 2.4 ? 'TOO FAST' : '';
    if (flag) bad++;
    console.log(`${c}\t${id}\t${words}w\t${wps.toFixed(2)} w/s\t${flag}`);
    if (only) continue;
    const out = path.join(root, 'audio', `${c}-${id}.wav`); if (fs.existsSync(out)) continue;
    // The Gemini TTS model needs a gcloud login on the voice project; an API key can only use the Chirp 3 HD voice of the same name.
    const gemini = !key || process.env.TTS_MODEL === 'gemini';
    let auth = {};
    if (!key) auth = { Authorization: 'Bearer ' + execSync('gcloud auth print-access-token', { encoding: 'utf8' }).trim() };
    const r = await fetch('https://texttospeech.googleapis.com/v1/text:synthesize' + (key ? `?key=${key}` : ''), {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', ...auth, ...(!key && vo.project ? { 'X-Goog-User-Project': vo.project } : {}) },
      body: JSON.stringify({ input: gemini ? { text: say(text), prompt: vo.stylePrompt } : { text: say(text) }, voice: gemini ? { languageCode: 'en-US', name: vo.voice, modelName: vo.model } : { languageCode: 'en-US', name: 'en-US-Chirp3-HD-' + vo.voice }, audioConfig: { audioEncoding: 'LINEAR16', sampleRateHertz: 24000 } }) });
    if (!r.ok) throw new Error(`TTS ${c}/${id}: ${r.status} ${(await r.text()).slice(0, 300)}`);
    fs.writeFileSync(out, Buffer.from((await r.json()).audioContent, 'base64'));
  }
}
if (bad) console.log(`\n${bad} line(s) flagged: shorten them.`);
