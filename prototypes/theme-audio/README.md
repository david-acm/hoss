# Theme audio prototype (not shipped)

Scratch exploration of per-theme sound effects and background music. Nothing here is used by the app.

- `proposal.md`: the inventory, the proposal, open questions and the build plan.
- `demo.html`: a listening page. Serve this folder (e.g. `npx http-server prototypes/theme-audio`) and open
  `demo.html`; every sound is synthesized live by `theme-audio.js` (no audio files).
- `render.html` + `tool/render.mjs`: renders every cue and each music loop to WAV/MP3/M4A/OGG with an
  `OfflineAudioContext` in headless Chromium/Edge (`npm i playwright-core` in a scratch folder, then
  `node tool/render.mjs prototypes/theme-audio`; output in `prototypes/theme-audio/renders/`, not committed).
