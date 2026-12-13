// The cue when it becomes your move (Game.razor): a short two-note tone when the Sound switch is on, and a
// short vibration on a touch phone when the Vibration switch is on. Both are best effort: a browser that blocks audio before the first tap,
// or has no vibration, just stays quiet. The banner above the hand always says it too.
let audio;

export function cue(sound, vibrate) {
  if (sound) {
    try {
      audio ??= new AudioContext();
      if (audio.state === 'suspended') audio.resume();
      const now = audio.currentTime;
      [[660, 0], [880, 0.09]].forEach(([frequency, at]) => {
        const tone = audio.createOscillator();
        const level = audio.createGain();
        tone.type = 'sine';
        tone.frequency.value = frequency;
        level.gain.setValueAtTime(0.0001, now + at);
        level.gain.exponentialRampToValueAtTime(0.12, now + at + 0.015);
        level.gain.exponentialRampToValueAtTime(0.0001, now + at + 0.14);
        tone.connect(level).connect(audio.destination);
        tone.start(now + at);
        tone.stop(now + at + 0.16);
      });
    } catch {
      // No audio here.
    }
  }

  if (vibrate && typeof navigator.vibrate === 'function' && window.matchMedia('(pointer: coarse)').matches) {
    try {
      navigator.vibrate(40);
    } catch {
      // Vibration refused (no user activation yet).
    }
  }
}
