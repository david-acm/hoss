# The Hoss logo: Iron Marker, keystone plaque, straight lettering

The owner's chosen logo: a blue cast-iron historical-marker plaque with a gold rim, cut as a Pennsylvania keystone (a
level top with a square notch at each corner, straight sides narrowing to a level bottom; it replaced the earlier
arched top), a spade in the crest, HOSS set in a straight horizontal line (Alfa Slab One), a level gold rule and "BID BIG. GO HOSS." (Zilla Slab
700). Neon: a pink rim, a dark field, yellow lines, Press Start 2P and VT323, and a pink glow
(`drop-shadow(0 0 3px #FF2D6B) drop-shadow(0 0 9px #FF2D6B66)`). The app icon is the plain rounded-square plaque with
one H, unchanged by the straight lettering, in the same polished brass as the wooden plaque.

Wood's plaque is polished brass (design A): the rim a sheen (`#FFEDB8` to `#9C7536`, a thin `#6E4A18` edge), HOSS
and the spade a vertical brass gradient (`#FFEDB8`, `#F0C866`, `#D4A548`, `#CC9A3E`; every stop 4.5:1 on the field)
with a thin dark outline, domed rivets, and the frame, rule and line in bright brass `#F2D27E`. The neon plaque and
the neon icon are unchanged. `marker-wood.png` was re-rendered alone (render.js's marker step).

The wooden app icon took the same brass later: the rim the plaque's sheen (`#FFEDB8` to `#9C7536`) with a thin
`#6E4A18` outer edge and a dark edge round the blue face, the frame in bright brass `#F2D27E`, domed rivets, and the H
in the lettering's vertical brass gradient over a `#3A2610` outline. The favicon (`favicon.svg`, `favicon-32.png`)
drops the two hairlines (the outer edge, the H's outline), which only blur at 16 to 32 px.

**The H is centred by its ink.** Both icon masters carry the H as an outline (no font, so every renderer agrees),
placed so the glyph's own bounds are centred on the face at (50, 50). It used to be text on a baseline: Alfa Slab
One's cap height sat the wooden H 2.7 units (27 px at 1024) low, and Press Start 2P's advance pulled the neon H 2.9
units left. `render.js` traces the outline again from its glyph table on every run, and
`tests/Hoss.UiTests/Layout/AppIconsShould` checks the outline in every SVG and the ink of every rendered PNG are centred.

In the app the logo is `src/Hoss.Ui/Components/Logo`, drawn from these masters with the theme's tokens
(`--hoss-logo-*`, `--hoss-brass-*`; the gradients are the plaque's own, ids unique per instance) and without the post,
so it floats as a heading.

| File | What it is |
|---|---|
| `marker-wood.svg`, `marker-neon.svg` | The masters: the keystone exactly as `src/Hoss.Ui/Components/Logo` draws it on the landing page (no post), exported from the running app with its theme's colours written in. Text in the web fonts. |
| `marker-wood.png`, `marker-neon.png` | The masters at 1380×1060 (5× the 276×212 view), transparent, rendered with the real fonts (neon with its glow). |
| `marker-wood-christmas.svg`, `marker-neon-christmas.svg` | The masters dressed for Christmas as the app shows them (Dec 1 to Jan 6): snow on the flat top and both notches and a sprig of holly on wood, a string of lights on neon; the cross in the crest. A wider view (308×232) so the decorations fit; the app icons don't change. |
| `icon-wood.svg`, `icon-neon.svg` | The icon masters (100×100). The H is an outline, centred by its ink (`render.js` writes its path). |
| `icon-neon-1024.png` | The neon icon at 1024×1024. |
| `render.js` | Traces the masters' H, writes the served icon SVGs and the iOS app's copies, and renders every PNG. |

HOSS was first set on a gentle arc; the owner chose straight lettering instead. The plaque then changed from an arched
top to the keystone; the colours and faces are unchanged. The masters were exported from the app's own `Logo` on
2026-12-23, so a later change to the logo starts in `Logo.razor` and is exported again.

Served by the app, in `src/Hoss.Web/wwwroot/icons` (written by `render.js`):

| File | What it is |
|---|---|
| `icon-wood.svg`, `icon-neon.svg` | The masters as served. |
| `favicon.svg` | The wooden icon without its hairlines, for 16 to 32 px. |
| `icon-ios.svg` | The wood icon full-bleed: square corners, the plaque fills the square. |
| `favicon-32.png` | The PNG favicon for browsers without SVG icons. |
| `apple-touch-icon.png` | 180×180, full-bleed and opaque (iOS rounds it). |
| `icon-192.png`, `icon-512.png`, `icon-1024.png` | The wood icon with its rounded corners, transparent outside them. |
| `icon-1024-ios.png` | 1024×1024 for the iOS app: full-bleed, square corners, no transparency (Apple applies its own mask). |

It also writes the iOS app's copies, `src/Hoss.Shell/Resources/AppIcon/appicon.svg` (`icon-ios.svg`, 1024) and
`Resources/Splash/splash.svg` (`icon-wood.svg`, 128): MAUI rejects a hyphen in an asset's file name.
| `christmas/` | The Christmas set (the same file names: favicon, PNGs, outlined SVGs): the plaque with snow on its top edge (with volume, as in the app: a soft shadow on the plaque, a cool shade under the drift, white at its top and cooler underneath, and a highlight along it) and a sprig of holly, linked by the page head in season with the Christmas flag on (Hoss.Ui's `SeasonIcons`, `Layout/IconLinks`). |

The iOS app's Christmas icon is an alternate app icon: `src/Hoss.Shell/Platforms/iOS/Resources/Seasonal.xcassets`
(`AppIconChristmas`, its picture a copy of `christmas/icon-1024-ios.png`), declared by the shell's `AlternateAppIcon`
and switched to by `NativeAppIcon` in season with the flag on.

To render again (Node and the Playwright package, with a Chromium or Edge; not part of the build), from the repository
root:

```bash
NODE_PATH=$(npm root -g) node assets/logo/render.js /usr/bin/microsoft-edge
```

## The link preview

`src/Hoss.Web/wwwroot/link-preview.jpg` (1200×630) is what a Hoss link shows in Messages, WhatsApp and the like
(`Hoss.Web/Components/LinkPreview.razor`): the game's own `Logo` and `PlayingCard` components on the wooden table, never
in season. To draw it again after the sign or the cards change (Docker and a Chromium or Edge; by hand, never in CI):

```bash
dotnet build tests/Hoss.E2eTests -c Release
HOSS_LINK_PREVIEW=1 PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH=/usr/bin/microsoft-edge \
  dotnet test tests/Hoss.E2eTests --no-build -c Release --filter Category=LinkPreviewPicture
```

Previewers keep a picture for a long time: a new one needs a new file name (`LinkPreview.razor`) to show soon.
