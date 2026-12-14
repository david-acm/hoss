# The Hoss logo: Iron Marker, arched plaque, straight lettering

The owner's chosen logo: a blue cast-iron historical-marker plaque with a gold rim, an arched top, a spade in the
crest, HOSS set in a straight horizontal line (Alfa Slab One), a level gold rule and "BID BIG. GO HOSS." (Zilla Slab
700). Neon: a pink rim, a dark field, yellow lines, Press Start 2P and VT323, and a pink glow
(`drop-shadow(0 0 3px #FF2D6B) drop-shadow(0 0 9px #FF2D6B66)`). The app icon is the plain rounded-square plaque with
one H, unchanged by the straight lettering.

In the app the logo is `src/Hoss.Ui/Components/Logo`, drawn from these masters with the theme's tokens
(`--hoss-logo-*`) and without the post, so it floats as a heading.

| File | What it is |
|---|---|
| `marker-wood.svg`, `marker-neon.svg` | The approved masters (400×300, with the post). Text in the web fonts. |
| `marker-wood.png`, `marker-neon.png` | The masters at 1600×1200, transparent, rendered with the real fonts (neon with its glow). |
| `icon-wood.svg`, `icon-neon.svg` | The approved icon masters (100×100). The H is text in the web font. |
| `icon-neon-1024.png` | The neon icon at 1024×1024. |
| `render.js` | Renders every PNG here and in `src/Hoss.Web/wwwroot/icons`, and writes the outlined icon SVGs there. |

HOSS was first set on a gentle arc; the owner chose straight lettering instead, centred at x=200 on the baseline y=180
with the rule level at y=196 (x 130 to 270). The plaque, its arched crest, the colours, faces and sizes are unchanged.

Served by the app, in `src/Hoss.Web/wwwroot/icons` (written by `render.js`):

| File | What it is |
|---|---|
| `favicon.svg`, `icon-wood.svg`, `icon-neon.svg` | The icons with the H outlined (no font needed when shown as an image). |
| `icon-ios.svg` | The wood icon full-bleed: square corners, the plaque fills the square. |
| `favicon-32.png` | The PNG favicon for browsers without SVG icons. |
| `apple-touch-icon.png` | 180×180, full-bleed and opaque (iOS rounds it). |
| `icon-192.png`, `icon-512.png`, `icon-1024.png` | The wood icon with its rounded corners, transparent outside them. |
| `icon-1024-ios.png` | 1024×1024 for the iOS app: full-bleed, square corners, no transparency (Apple applies its own mask). |

To render again (Node and the Playwright package, with a Chromium or Edge; not part of the build), from the repository
root:

```bash
NODE_PATH=$(npm root -g) node assets/logo/render.js /usr/bin/microsoft-edge
```
