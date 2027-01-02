namespace Hoss.Ui.Theme;

/// <summary>
/// Every visual token the UI uses: colours (#RRGGBB, or #RRGGBBAA for translucent fills), CSS backgrounds
/// (gradients, plus on wood small texture tiles of our own: the walnut planks, the felt's nap and the card stock, rendered
/// by tools/textures/render.py and served from <c>_content/Hoss.Ui/textures</c>; TexturesShould keeps them under 150 KB
/// all told), the font stacks, corner radii and shadows.
/// Components never hard-code these. Each token reaches the page twice: through the MudTheme built from it
/// and as a CSS custom property, <c>--hoss-{kebab-name}</c>, for scoped CSS.
/// </summary>
public sealed record HossPalette
{
  // Brand and actions
  public required string Primary { get; init; }
  public required string PrimaryContrast { get; init; }
  public required string Secondary { get; init; }
  public required string SecondaryContrast { get; init; }
  public required string Success { get; init; }
  public required string Error { get; init; }

  /// <summary>Quiet (secondary-action) buttons and empty tracks; <see cref="Text"/> sits on it.</summary>
  public required string Raised { get; init; }

  /// <summary>An empty track (a switch that is off, a score bar): visible (3:1) on the surface and the page.</summary>
  public required string Track { get; init; }

  // Surfaces and text
  /// <summary>The page ground as one colour: MudBlazor's background and the contrast reference.</summary>
  public required string Background { get; init; }

  /// <summary>The page ground as drawn: a CSS background (wood grain and planks, or a flat colour).</summary>
  public required string Page { get; init; }

  /// <summary>Panels, seat badges, the game info sheet.</summary>
  public required string Surface { get; init; }
  public required string AppBar { get; init; }
  public required string AppBarText { get; init; }
  public required string Text { get; init; }
  public required string TextMuted { get; init; }
  public required string TextDisabled { get; init; }
  public required string Lines { get; init; }
  public required string ActionDisabled { get; init; }
  public required string ActionDisabledBackground { get; init; }

  /// <summary>Behind a sheet or modal (#RRGGBBAA).</summary>
  public required string Scrim { get; init; }

  // The card table
  /// <summary>The play area as drawn (felt with its nap, or a neon grid): a CSS background.</summary>
  public required string Table { get; init; }

  /// <summary>The play area as one colour, for contrast checks of what is drawn on it.</summary>
  public required string TableBase { get; init; }

  public required string TableRim { get; init; }
  public required string TableShadow { get; init; }
  public required string Seat { get; init; }
  public required string SeatMine { get; init; }

  // Teams: told apart by word and glyph too (● filled us, ○ ring them), never by colour alone.
  public required string TeamUs { get; init; }
  public required string TeamThem { get; init; }

  /// <summary>The thin strips along the felt's edges: yours top and bottom (you and your partner), theirs on the sides. Subtle; 3:1 on the felt.</summary>
  public required string FeltEdgeUs { get; init; }
  public required string FeltEdgeThem { get; init; }

  // Cards
  public required string CardFace { get; init; }

  /// <summary>The card face as drawn (a CSS background): paper with a slight tooth and sheen on wood, flat on neon. <see cref="CardFace"/> is its colour, for contrast checks.</summary>
  public required string CardStock { get; init; }
  public required string CardEdge { get; init; }
  public required string CardShadow { get; init; }

  /// <summary>Quiet text on the card face: the "BID" under a bid card's number.</summary>
  public required string CardInkMuted { get; init; }

  /// <summary>A passed bid's card: a dull face, PASS in <see cref="SuitBlack"/>.</summary>
  public required string CardPassed { get; init; }

  /// <summary>The face-down pattern: a CSS background.</summary>
  public required string CardBack { get; init; }

  public required string CardBackEdge { get; init; }
  public required string SuitBlack { get; init; }
  public required string SuitRed { get; init; }

  /// <summary>Words about a red suit on the panels (the first game's "hearts"): <see cref="SuitRed"/> is for the card face, and too dark there.</summary>
  public required string SuitRedText { get; init; }

  /// <summary>The ring for the selected card, whose turn it is, and the winning card (box-shadow).</summary>
  public required string Ring { get; init; }

  /// <summary>The ring's own colour, for a border that goes with it (the seat whose turn it is): the brightest brass on the table.</summary>
  public required string RingColour { get; init; }

  /// <summary>The ring around a live main button (box-shadow): on wood a thin dark gap first, so the ring frames the brass face instead of merging into it.</summary>
  public required string RingLive { get; init; }

  /// <summary>The ring round what the first game's words are about (box-shadow): white, so it is never taken for the tap's gold.</summary>
  public required string RingLook { get; init; }

  // Brass (design A, "polished brass"): metal that catches the light in a few key places (the logo, the felt's
  // frame, the live main buttons and landing tiles, the game-won crown). Wood draws it with a highlight and a shade;
  // neon maps every brass token to its flat yellow, so it renders as before.
  /// <summary>The metal's base colour.</summary>
  public required string Brass { get; init; }

  /// <summary>Where the light catches it.</summary>
  public required string BrassHi { get; init; }

  /// <summary>Between the highlight and the base: the upper half of the logo's lettering.</summary>
  public required string BrassLight { get; init; }

  /// <summary>The lettering's foot, its darkest stop (4.5:1 on <see cref="LogoField"/>).</summary>
  public required string BrassShade { get; init; }

  /// <summary>The metal's shadow: a thin outline or inner edge only, never a fill.</summary>
  public required string BrassLo { get; init; }

  /// <summary>Bright flat brass for thin lines and small text (the logo's frame, rule and line; the desktop sign's rules).</summary>
  public required string BrassInk { get; init; }

  /// <summary>The border of a brass-faced button.</summary>
  public required string BrassEdge { get; init; }

  /// <summary>The thin dark outline around brass lettering and rivets (an SVG paint: a colour, or <c>none</c>).</summary>
  public required string BrassOutline { get; init; }

  /// <summary>A brass button's face (a CSS background): a polished bar, lighter on top with a hard step at its middle. <see cref="PrimaryContrast"/> sits on it.</summary>
  public required string BrassFace { get; init; }

  /// <summary>A brass button's bevel (box-shadow, listed before the button's own): a light top edge, a darker bottom edge.</summary>
  public required string BrassBevel { get; init; }

  /// <summary>The felt's frame (a CSS background, or <c>none</c>): a band of brass sheen around the play area.</summary>
  public required string TableFrame { get; init; }

  // The hand-result banner (the hand summary modal and the game-won screen)
  /// <summary>The result card as drawn (a parchment gradient, or a flat panel): a CSS background.</summary>
  public required string Banner { get; init; }

  /// <summary>The result card as one colour, for contrast checks.</summary>
  public required string BannerBase { get; init; }

  public required string BannerEdge { get; init; }

  /// <summary>The result card's frame and drop shadow (box-shadow).</summary>
  public required string BannerShadow { get; init; }

  public required string BannerText { get; init; }
  public required string BannerMuted { get; init; }

  /// <summary>"WE MADE IT!" and the points, on the banner.</summary>
  public required string Made { get; init; }

  /// <summary>"SET!" and the points, on the banner.</summary>
  public required string Set { get; init; }

  /// <summary>The calm celebration: the small stars around a made hand and the game-won crown.</summary>
  public required string Sparkle { get; init; }

  /// <summary>The headline's glow (text-shadow): none on wood, a neon bloom on neon.</summary>
  public required string HeadlineGlow { get; init; }

  /// <summary>The glow on the card winning the trick when our team played it (box-shadow, in <see cref="TeamUs"/>).</summary>
  public required string RingUs { get; init; }

  /// <summary>The glow on the card winning the trick when their team played it (box-shadow, in <see cref="TeamThem"/>).</summary>
  public required string RingThem { get; init; }

  /// <summary>The ring for the card the lone player gives up in a Hoss swap (box-shadow, in the secondary colour).</summary>
  public required string RingDiscard { get; init; }

  // Trump on the table (design option C): a watermark of the trump suit on the felt, a band on every trump card.
  /// <summary>
  /// The trump watermark of a red suit on the felt (#RRGGBBAA): pressed into the felt on wood (a darker imprint), a faint
  /// outline on neon. Quiet by design: 1.15:1 to 1.6:1 on <see cref="TableBase"/>, so cards, the crown and the ring win.
  /// </summary>
  public required string TrumpMarkRed { get; init; }

  /// <summary>The trump watermark of a black suit on the felt (#RRGGBBAA), as quiet as the red one.</summary>
  public required string TrumpMarkBlack { get; init; }

  /// <summary>The watermark's fill: <c>currentColor</c> (an imprint) or <c>none</c> (an outline).</summary>
  public required string TrumpMarkFill { get; init; }

  /// <summary>The watermark's outline width in the suit's 24-unit drawing (0 for none).</summary>
  public required string TrumpMarkLine { get; init; }

  /// <summary>A filter on the watermark: none on wood, a faint bloom on neon.</summary>
  public required string TrumpMarkGlow { get; init; }

  /// <summary>The band along the foot of every trump card (both bars included).</summary>
  public required string TrumpBand { get; init; }

  /// <summary>The band's 1px top edge: 3:1 on the card face, so the band shows even where its fill is close to the face.</summary>
  public required string TrumpBandEdge { get; init; }

  /// <summary>The band's height as a share of the card's width (a number).</summary>
  public required string TrumpBandSize { get; init; }

  /// <summary>The band's glow (box-shadow): none on wood, a short bloom on neon.</summary>
  public required string TrumpBandGlow { get; init; }

  // Reactions (the table's shouts) and their motion
  /// <summary>The bubble's slant: a hand-painted sign leans a little on wood; neon stands straight.</summary>
  public required string ReactionTilt { get; init; }

  /// <summary>How long a bubble takes to pop in (a CSS time).</summary>
  public required string MotionReactionIn { get; init; }

  /// <summary>An emoji after a shout's words, relative to them (a wide pixel face needs it bigger to read).</summary>
  public required string ReactionEmojiSize { get; init; }

  /// <summary>How long a bubble takes to fade out (a CSS time; at most ReactionStage.Fade).</summary>
  public required string MotionReactionOut { get; init; }

  /// <summary>The pop's easing: a weighty settle on wood, a snappier overshoot on neon.</summary>
  public required string MotionReactionEase { get; init; }

  // The logo (Components/Logo): the Iron Marker plaque. Its lettering is brass (BrassHi to BrassShade), its frame,
  // rule and line in BrassInk, its rivets domed brass; HOSS in FontDisplay and the line under it in FontLabel; the
  // sizes are in the plaque's own units (it is 272 wide).
  /// <summary>The plaque's cast rim, its base colour (brass on wood, hot pink on neon); the sheen runs from <see cref="LogoRimHi"/> to <see cref="LogoRimLo"/>.</summary>
  public required string LogoRim { get; init; }

  /// <summary>Where the light catches the rim (the start of its sheen).</summary>
  public required string LogoRimHi { get; init; }

  /// <summary>The rim's shade, its darkest stop (3:1 on the page).</summary>
  public required string LogoRimLo { get; init; }

  /// <summary>The plaque's field, behind the lettering.</summary>
  public required string LogoField { get; init; }

  /// <summary>A filter around the whole plaque: none on wood, a pink neon glow on neon.</summary>
  public required string LogoGlow { get; init; }

  /// <summary>HOSS on its arc, in plaque units (a wide pixel face needs less).</summary>
  public required string LogoTitleSize { get; init; }

  /// <summary>"BID BIG. GO HOSS." under the rule, in plaque units.</summary>
  public required string LogoLineSize { get; init; }

  public required string LogoLineSpacing { get; init; }

  // Type
  /// <summary>Body text and controls.</summary>
  public required string Font { get; init; }

  /// <summary>Logo, headings, score numbers and main buttons.</summary>
  public required string FontDisplay { get; init; }

  /// <summary>
  /// An emoji in a shout: the system's colour-emoji faces (none is self-hosted), so a platform with a black-and-white
  /// emoji glyph in some fallback font still draws the colour one.
  /// </summary>
  public required string FontEmoji { get; init; }

  /// <summary>The status line, labels, tags and table captions.</summary>
  public required string FontLabel { get; init; }

  /// <summary>Card ranks.</summary>
  public required string FontRank { get; init; }

  public required string RankWeight { get; init; }

  /// <summary>Size multiplier for <see cref="FontLabel"/> (a pixel terminal face needs more size to read the same).</summary>
  public required string LabelScale { get; init; }

  /// <summary>Size multiplier for <see cref="FontDisplay"/> (a wide pixel face needs less).</summary>
  public required string DisplayScale { get; init; }

  /// <summary>The smallest size <see cref="FontDisplay"/> is drawn at, whatever <see cref="DisplayScale"/> makes of it.</summary>
  public required string DisplayMin { get; init; }

  // Shape
  public required string Radius { get; init; }
  public required string RadiusLarge { get; init; }
  public required string RadiusCard { get; init; }

  /// <summary>Fully round: pills, round icon buttons, the ● team marker.</summary>
  public required string RadiusPill { get; init; }

  /// <summary>No fill (a transparent background for buttons drawn as text).</summary>
  public required string Clear { get; init; }

  // Card motion (durations in ms, read by CardMotion too): a played card flying to the felt, the taken trick
  // held then gathered to its winner, your hand closing the gap. Wood is calm and weighty, neon snappier.
  /// <summary>A card's flight from its player to the felt (250–450 ms).</summary>
  public required string MotionCardPlay { get; init; }

  /// <summary>Between cards that land in the same update, so they arrive one after another.</summary>
  public required string MotionCardStagger { get; init; }

  /// <summary>The easing of a card's flight: quick out, soft landing.</summary>
  public required string MotionCardEase { get; init; }

  /// <summary>A filter at the moment a card lands (none on wood; a short neon flicker).</summary>
  public required string MotionCardLand { get; init; }

  /// <summary>Reduced motion: the short fade that replaces every card move.</summary>
  public required string MotionCardFade { get; init; }

  /// <summary>How long a taken trick stays readable, the winning card raised, before it is gathered.</summary>
  public required string MotionTrickHold { get; init; }

  /// <summary>The taken trick gathering and sliding to its winner's seat.</summary>
  public required string MotionTrickCollect { get; init; }

  /// <summary>The trick count's pop when the trick lands.</summary>
  public required string MotionTrickTick { get; init; }

  /// <summary>Your hand closing the gap a played card left.</summary>
  public required string MotionHandClose { get; init; }

  // The right bar's slam (TrickArea): the card lifted big on its way, dropped hard, squashed on impact, the felt
  // jolted, an impact ring and a few bits thrown out: sawdust and splinters on wood, a shockwave and pixels on neon.
  /// <summary>The impact after the right bar lands: squash, ring, bits and the felt's shake (paced; inside the trick's hold).</summary>
  public required string MotionSlamImpact { get; init; }

  /// <summary>How big the right bar is at the top of its lift, before it is dropped.</summary>
  public required string MotionSlamLift { get; init; }

  /// <summary>The easing of the drop onto the felt: slow at the top, hitting fast.</summary>
  public required string MotionSlamDrop { get; init; }

  /// <summary>How far the felt jolts as the right bar hits (hoss-card-motion.js).</summary>
  public required string SlamShake { get; init; }

  /// <summary>The impact's colour: sawdust on wood, cyan on neon.</summary>
  public required string SlamDust { get; init; }

  /// <summary>The impact ring's and bits' glow (box-shadow).</summary>
  public required string SlamGlow { get; init; }

  /// <summary>The card's filter at the moment of impact: a little lighter on wood, a neon flash.</summary>
  public required string SlamFlash { get; init; }

  /// <summary>The impact ring's softness (filter): dust is blurred, a shockwave crisp.</summary>
  public required string SlamBlur { get; init; }

  /// <summary>Option B winning-card double spotlight rim + elevated shadow during the trick hold.</summary>
  public required string TrickSpotlight { get; init; }

  /// <summary>Option B winning-card static rim under prefers-reduced-motion.</summary>
  public required string TrickSpotlightReduced { get; init; }

  /// <summary>Option B subtle sheen gradient sweeping across the winning card.</summary>
  public required string TrickSheen { get; init; }

  /// <summary>Option B gold ring burst shadow on the winning seat's badge when the trick arrives.</summary>
  public required string TrickBadgeBurst { get; init; }

  /// <summary>The impact ring's width.</summary>
  public required string SlamRing { get; init; }

  /// <summary>One bit thrown out by the impact: a splinter (long and thin) on wood, a square pixel on neon.</summary>
  public required string SlamBitWidth { get; init; }

  public required string SlamBitHeight { get; init; }

  public required string SlamBitRadius { get; init; }
}
