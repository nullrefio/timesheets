# Timesheets demo video

A scripted pipeline, ported from the HireHub one (`C:\code\HireHub\demo`):

1. **Capture** - Playwright signs in as each demo role and walks the real site while a DevTools screencast records the page, with a cursor and click ripple drawn in the page. Every scene only looks; nothing is changed, so the site never needs re-seeding because of a take.
2. **Voice** - Google Cloud Text-to-Speech (Gemini voice) reads `voiceover.json`.
3. **Compose** - Remotion adds the title cards, section chips and captions, and renders the video.

The one video is the `Walkthrough` cut (about 2:20, 16 scenes), with an `.srt` and a poster PNG.

## One-time setup

You need Node 20+ and ffmpeg (with ffprobe) on PATH. On Windows: `winget install Gyan.FFmpeg`.

```
cd C:\code\timesheets\demo
npm i
npm run browser          # installs the Chromium that Playwright drives (about 150 MB)
```

## Run it

1. **Seed the site you are filming.** Dates in the demo data are relative to the day it was seeded, so re-seed first
   (on the server: `docker compose run --rm --no-deps seed`, or `rebuild-db.bat` locally). Check the site looks right in a browser: `approver1@example.test`, `admin@example.test`, `billing@example.test`, `payroll@example.test` and `avery.dunmore@example.test` all use the demo password.
2. **Capture.**
   ```
   node capture/run.mjs            # every scene -> capture/out/sN.mp4
   node capture/run.mjs s5 s12     # just those scenes
   ```
   It films https://timesheets.cc by default. To film a copy running on your machine:
   `set DEMO_BASE_URL=http://localhost:5173` and `set DEMO_ALLOW_LOCAL=1` (PowerShell: `$env:DEMO_BASE_URL=...`).
   A failed scene prints `FAIL`, saves `capture/out/sN.fail.png` and the rest carry on. Re-run just that scene.
3. **Check the words per second** (no API call): `node scripts/tts.mjs --ssml-only`. Shorten any line flagged `TOO FAST` in `voiceover.json`.
4. **Narration** (optional; without it you get silent cuts with captions):
   ```
   gcloud auth login
   node scripts/tts.mjs            # writes audio/<Cut>-<scene>.wav, skips files that exist
   ```
   Uses the Gemini voice on the project named in `voiceover.json`. With `GOOGLE_TTS_API_KEY` set it falls back to the Chirp 3 HD voice of the same name.
5. **Render.**
   ```
   node scripts/render-all.mjs             # the Walkthrough + poster + .srt  -> out/
   ```
   Files are `out/timesheets-demo-walkthrough-voiced.mp4` (or `-silent.mp4` with no audio). Remotion downloads its own browser the first time.

## Editing

- Words and captions: `voiceover.json` (delete the matching `audio/*.wav` to re-voice a line).
- What the viewer sees in a scene: `capture/scenes.mjs`.
- Look of the cards, chips and captions: `remotion/Video.tsx`.
- Which scenes are in which cut: `cuts` in `voiceover.json`.

## Notes

- The password is typed off camera before recording starts, and a take fails if the demo password or "localhost" appears on screen.
- Scenes that cannot find their data (an empty list, say) still record; look at each clip before rendering.
- No claims beyond the product: no prices, customer counts or "trusted by", and gross amounts only.
