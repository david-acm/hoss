# ADR 0002: UI themes (wooden table by default, Neon second)

**Status:** accepted · 2026-12-12 · Refs #12

## Context
The owner reviewed two visual directions in the mockups: a wooden card table with green felt, and the neon
synthwave CRT look the research recommended ([ux-research.md](../ux-research.md) §3). They chose the wooden
table as the default and kept Neon as a second theme a player can switch to. ADR 0001 already set the
mechanism: the theme tokens in `src/Hoss.Ui/Theme`, and a test that forbids hard-coded styles anywhere else.

## Decisions

**Two themes in the `HossThemes` registry.**
- `wood` (title "Wooden table") is `HossThemes.Default`.
- `neon` (title "Neon") is the second.
- Each is a `HossPalette`: a flat record of tokens. `HossTheme` turns the palette into a MudTheme (both
  palettes are filled, so MudBlazor's own components follow it) and into `--hoss-*` CSS variables on `:root`.

**Tokens, not stylesheets per theme.**
- Components style themselves only with `var(--hoss-*)`, and `NoHardCodedStylesShould` enforces it.
- So a theme is data:
  - colours: page, wood, felt, raised surfaces, the US / THEM team colours, card face, edge and back, the
    black and red suit colours, the focus ring;
  - fonts: display, label, rank, and the base family;
  - radii: including the pill and the card;
  - shadows;
  - brass (design A, "polished brass"): `Brass`, `BrassHi`, `BrassLight`, `BrassShade`, `BrassLo`, `BrassInk`, the
    button face and bevel, the felt's frame, the logo rim's sheen stops, and the turn ring's own colour
    (`RingColour`, wood's brightest brass) with `RingLive`, its ring across a dark gap around a live main button.
    Wood draws them as metal (a highlight and a shade); neon maps each to its flat value (`Primary`, `LogoRim`,
    `none`), so it renders as before. `ThemeShould` checks every stop (text on the face, the logo's lettering and
    rim, the crown, the frame) and that the ring stays the brightest, most saturated brass.
- Wood grain, planks and felt were first CSS gradients plus an inline SVG noise data URI. Now they are small
  tiles of our own (WebP, rendered from seeded noise by `tools/textures/render.py`, committed with the script, served by
  `Hoss.Ui` from `_content/Hoss.Ui/textures`, so the iOS app gets them too) under CSS lighting gradients; 150 KB at most
  for all of them (`TexturesShould`). No photographs, nothing from another host.
- A second test (`KeepClearOfMudBlazorsGlobalColourClasses`) keeps component CSS from using class names such
  as `.black` or `.red`. MudBlazor defines those globally as background utilities, and one of them once
  painted every spade black.

**Contrast is tested per theme.**
- `ThemeShould` checks every theme for AA contrast:
  - text and muted text on every ground they sit on;
  - both suit colours on the card face;
  - the primary button text on the primary colour.
- A new theme fails the build until it reads well.

**Fonts are self-hosted, in the RCL.**
- The faces:
  - wood: Alfa Slab One + Zilla Slab 500/600/700;
  - neon: Press Start 2P + VT323 + Inter 400/600/700/800.
- The woff2 files come from the `@fontsource/*` npm packages and live in `src/Hoss.Ui/wwwroot/fonts`
  (served at `_content/Hoss.Ui/fonts/`), with their OFL licences.
- `HossFonts` writes the `@font-face` rules and `HossThemeProvider` renders them.
- No third party sees a request, and a MAUI shell that hosts the same RCL gets the same fonts.
- They live in the RCL, not in `Hoss.Web/wwwroot` as first suggested, for exactly that reuse.

**The choice is per browser.**
- The theme switch is in the game info sheet.
- `HossThemeProvider` stores the theme name in `localStorage["hoss-theme"]` and restores it on the first
  interactive render. An unknown stored name falls back to the default.
- Nothing is stored server-side.

**Seasons are a layer over the theme, not a theme (Christmas, 2026).**
- `SeasonCalendar` says which season it is from the device's local date (Christmas: December 1 to January 6), read
  through the injected `TimeProvider`; nothing is stored, and there is no switch for players.
- Each theme carries its own `ChristmasPalette` (folk on wood, arcade on neon): `--hoss-xmas-*` tokens laid over the
  theme's variables only while the season is on, contrast-tested like the theme. Out of season nothing changes.
- The decorations are few and small (the logo, a snowfall behind the landing page and the lobby, an ornament on the
  felt and the hand summary, snowflakes by the winner's crown, snowy card backs) and never change a layout, a label or
  a rule. Another season is one more `Season` value, a palette per theme and the decorations that read it.

## Consequences
- A third theme is one more `HossPalette` in the registry, with no component changes. The contrast test
  covers it automatically.
- Visual changes are token changes. A component that needs a new kind of value (say, a new surface) adds a
  token to `HossPalette` and to every theme.
- The first render uses the default theme, because the stored choice is read over JS interop once the
  circuit is interactive. A Neon player briefly sees wood on load. That is acceptable for now; reading a
  cookie on the server would remove it if it ever matters.
