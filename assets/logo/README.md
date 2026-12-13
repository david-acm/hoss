# The Hoss logo: Iron Marker (arched logo, straight icons)

The owner's chosen logo: a blue cast-iron historical-marker plaque with a gold rim, an arched top, a spade in the
crest, HOSS on a gentle arc (Alfa Slab One), a curved gold rule and "BID BIG. GO HOSS." (Zilla Slab 700). Neon: a
pink rim, a dark field, yellow lines, Press Start 2P and VT323, and a pink glow
(`drop-shadow(0 0 3px #FF2D6B) drop-shadow(0 0 9px #FF2D6B66)`).

The landing-page logo is the arched marker above, HOSS on its arc. The app icons use the straight marker: the same
plate (the arched top, square bottom corners, rim, field, inner rule and rivets) with one straight H and no lettering
on an arc, at every size down to the 32 px favicon.

In the app the logo is `src/Hoss.Ui/Components/Logo`, drawn from these masters with the theme's tokens
(`--hoss-logo-*`) and without the post, so it floats as a heading.

| File | What it is |
|---|---|
| `marker-wood.svg`, `marker-neon.svg` | The approved masters (400×300, with the post). Text in the web fonts. |
| `marker-wood.png`, `marker-neon.png` | The masters at 1600×1200, transparent, rendered with the real fonts (neon with its glow). |
| `icon-wood.svg`, `icon-neon.svg` | The icon masters (100×100): the marker's arched plate filling the square, a straight H. The H is text in the web font (its `y` is the baseline `render.js` outlines it at). |
| `icon-neon-1024.png` | The neon icon at 1024×1024. |
| `render.js` | Renders every PNG here and in `src/Hoss.Web/wwwroot/icons`, and writes the outlined icon SVGs there. |

Served by the app, in `src/Hoss.Web/wwwroot/icons` (written by `render.js`):

| File | What it is |
|---|---|
| `favicon.svg`, `icon-wood.svg`, `icon-neon.svg` | The icons with the H outlined (no font needed when shown as an image). |
| `icon-ios.svg` | The wood icon full-bleed: an opaque square in the wooden table's colour (`#3A2416`, the wood theme's background) with the plaque at 84% in the middle, inside Apple's rounded mask. |
| `favicon-32.png` | The PNG favicon for browsers without SVG icons. |
| `apple-touch-icon.png` | `icon-ios.svg` at 180×180, opaque (iOS rounds it). |
| `icon-192.png`, `icon-512.png`, `icon-1024.png` | The wood icon, transparent outside the plaque (above its arched top). |
| `icon-1024-ios.png` | `icon-ios.svg` at 1024×1024 for the iOS app: square, no transparency (Apple applies its own mask). |

To render again (Node and the Playwright package, with a Chromium or Edge; not part of the build), from the repository
root:

```bash
NODE_PATH=$(npm root -g) node assets/logo/render.js /usr/bin/microsoft-edge
```
