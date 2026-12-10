# Plan — Kugelstoßpendel

Handoff for the Claude session that builds it. Written 2026-12-10 at Carlo's request (roadmap 3.5, Massepunkte,
Erhaltungssätze, VL 4–6, Streuvorgänge VL 9, Blatt 5 Aufg. 13/14; the contact law belongs to VL 13, Deformation).
**Status 2026-12-10: built** with all the recommendations of §9 (Carlo's answer the same day); see `design_notes.md` §18.
Departures: steel's restitution 0.98, not 0.95 (§18: at 0.95 the row swung together after 9 impacts); the frame in dark
steel and the balls in a smoother chrome of their own (the headless screenshots); "Hartmetall" on the page for tungsten
carbide.

Read first: `README.md`, `design_notes.md` (§4 the noir look, §5 the bridge contracts, §6 the site incl. the topic
headings, §8 adding a simulation, §9 pitfalls, §10 the squared Tempo, §15 the force arrows' minimum length and the
scope, §16 the close views that pan and `SetViewAt`, §17 a slowdown stated as a factor instead of a Tempo),
`roadmap.md` §1, §2 and §5. Template: `Assets/Galton/` and `Assets/Dipole/` (scene setup on `NoirBuild`, physics
assembly, tests, a page with tabs, HUD and close views), `Assets/Motor/` for the bench oscilloscope and the force
arrows.


## 1 Why this experiment, and what the simulation adds

Five steel balls hang side by side in a row; one is lifted and let go, it stops dead at the row and the ball at the
far end flies out to the same height; two in, two out. The lecture uses it for momentum and energy conservation. It
happens in about a tenth of a millisecond: the hall sees a click and the result, never the collision. The usual
explanation ("momentum and energy demand it") is also incomplete: for touching balls those are two equations for
five unknown velocities. The simulation shows:

- **The collision in slow motion**, about ten thousand times slower (stated on the page): the swing stalls into the
  impact, a force pulse runs through the touching balls in a few hundred microseconds, the last ball leaves. With the
  helpers on, velocity arrows and energy bars show momentum and energy handed on from ball to ball. The balls move
  only about 40 µm in that time, so nothing visibly moves without the helpers. That is honest, and the page says so.
- **Why one ball flies out, and only nearly one**: with a small gap between the balls the impact is a sequence of
  two-ball collisions, and each hands on all of its velocity (equal masses, elastic): exactly one out. Touching
  balls with the Hertz contact law (F ∝ δ^{3/2}) carry a pulse about five ball diameters wide (Nesterenko's solitary
  wave). In a chain of five it doesn't fully form, so the other balls keep small velocities. That is why a real
  cradle ends up with all balls swinging together.
- **Unequal masses**: one ball of a different material. A light ball bounces back and a heavy one pushes several out;
  a ball of lead swallows energy. No real cradle can be changed on request.
- **The decay**: in Zeitraffer, the clean clack turns over dozens of swings into the whole row swinging together, and
  the energy bars show where the energy went.


## 2 The apparatus (estimated; "Maße geschätzt")

A lecture-size cradle standing on the bench, ≈ 55 cm tall:

- **Five chrome-steel balls**, Ø 40 mm (263 g each), in a frame with places for seven (the ball-count slider removes
  balls from the hooks, §5). Each ball hangs on a **bifilar V** of two thin steel wires from two parallel top bars
  30 cm apart. The V keeps it swinging in the row's plane. The distance from the bars to the ball's centre is 40 cm
  (period 1.27 s).
- **Pivots spaced exactly one diameter apart**: at rest the balls just touch, with no preload. In the gap setting
  (§5) the hooks move apart by the gap (1–2 mm), as on adjustable lecture versions.
- **The frame**: a heavy base plate (cast iron), two uprights and the top bars (`LectureSteel`), wires dark steel.
  Optional: a black **scale arc** behind the outer balls with a tick every 5°, so the release angle and the far ball's
  height can be read (an instrument, not a helper).
- **Other balls** for the "Andere Kugel" tab, the same Ø 40 mm in other materials (all grey, palette rule):
  aluminium (90 g, light matte grey), tungsten carbide (523 g, dark grey), lead (380 g, dull dark grey, soft).
- **The bench oscilloscope** beside it (the Verbrennungsmotor's housing, as on the Motor page), showing the contact
  forces against time in microseconds: a storage scope that triggers on the first contact and keeps the trace until
  the next impact. The roadmap's "plots in the scene" rule (§5). The page says the forces are what piezo sensors in
  the balls would measure.

Camera ≈ 1.1 m, a little above and to the side of the row; the shared proportions (floor ≈ 1.4 camera distances,
spot pool ≈ 0.4–0.5).

Hertz numbers at the default release (30°, impact at 1.03 m/s, steel on steel; E 210 GPa, ν 0.29): **contact time
120 µs, largest compression 42 µm, peak force 4.1 kN, contact radius 0.65 mm**. Aluminium on steel: 120 µs, 2.1 kN;
tungsten carbide: 115 µs, 5.7 kN. Lead would be 270 µs elastically, but it yields long before (the mean pressure is
≈ 700 MPa, lead yields near 10 MPa), so its contact is plastic (§3).


## 3 Physics

Plain C# assembly `CradlePhysics`, double, no engine references, tested with `dotnet test` (as in `design_notes.md`
§11).

- **Each ball a physical pendulum** in the row's plane: its angle θᵢ about its own pivot line (the bifilar V rigid),
  moment of inertia m(L² + 2/5 R²) about it. Gravity plus the contact forces with its neighbours along the line of
  centres, as generalised torques. Only neighbours can touch. Positions in 2D (x along the row, y up), so contacts
  away from the bottom are handled exactly.
- **Contact law** (`Contact`): Hertz F = (4/3) E* √R* δ^{3/2} with E*, R* from the two balls' materials. Dissipation
  is viscoelastic (the Hertz force times (1 + α δ̇), Hunt–Crossley form), with α a material constant, so the
  restitution e(v) falls with the impact speed as it does for real balls. α is calibrated so that steel on steel at
  1 m/s gives e ≈ 0.95 (to check against data; the tests pin whatever value is chosen).
- **Lead** (`PlasticContact`): elastic-plastic, Thornton's model. Hertz until the mean pressure reaches the yield
  pressure, then linear in δ; unloading elastic from the larger contact radius. Restitution ≈ 0.2–0.3 at 1 m/s
  comes out of it (to check). Fallback, if it is too much for the plan's size: Hertz with strong damping tuned to the
  same e, and `design_notes.md` says it is a model.
- **Two time scales**: the swing (1.27 s) and the contact (120 µs), four orders apart. Free swinging uses RK4 at
  0.5 ms. As soon as two approaching balls come within one free step of touching, the step drops to ≈ 0.5 µs
  (≈ 250 steps per contact; velocity Verlet or RK4, whichever the tests prefer) until every pair has been apart and
  separating for a while. One impact with touching balls is ≈ 1000–2000 small steps, with gaps (1 mm at 1 m/s:
  4 ms) ≈ 8000. Cheap in .NET; measure on the Web.
- **The Zeitlupe** (`SlowMotion`, the controller's own time factor, never `Time.timeScale`): with "Zeitlupe beim
  Stoß" on, the factor follows the smallest gap g between approaching neighbours: f = clamp(g / (v_close τ), f_min, 1).
  So the gap shrinks exponentially in real time with τ ≈ 0.05 s (the swing visibly brakes over the last ≈ 5 cm),
  holds f_min ≈ 8 · 10⁻⁵ during contact (120 µs → 1.5 s real time), and runs up the same way as the balls separate.
  With gaps the rule brakes again before each of the following collisions, so the sequence plays as separate
  clacks. Numbers to tune on the page. The HUD gives the current factor ("12 000-fach langsamer").
- **Outputs** (`Tally`): per impact the velocities of all balls once the contacts have opened (v₁ … v₅ as fractions
  of the incoming speed), the contact time per pair, the peak force, the largest compression, the elastic energy per
  contact, the total momentum and energy, the energy in the common swing (the centre of mass's motion) and in the
  relative motion, the number of impacts.

Tests (EditMode + `dotnet test`):
- Two balls, e = 1: contact time 2.94 δ_max / v and δ_max = (15 m* v² / 16 E* √R*)^{2/5} against Hertz's closed
  forms within 1 %; momentum and energy through the impact to 10⁻⁶; halving the small step changes the outgoing
  velocities by < 10⁻⁴.
- Gaps, equal masses, e = 1: n in, n out for n = 1 … 4, the residual velocities < 10⁻³ of the incoming one.
- Gaps, unequal masses: each two-ball collision follows v₁' = (m₁ − m₂)/(m₁ + m₂) v₁, v₂' = 2m₁/(m₁ + m₂) v₁ within
  10⁻³ (the gaps make the sequence exact).
- Touching, equal masses, e = 1: the last ball gets most of the energy and the others small velocities. Record the
  numbers and compare them with the literature (Herrmann & Seitz, Am. J. Phys. 50, 977 (1982); Hinch & Saint-Jean,
  Proc. R. Soc. A 455, 3201 (1999)). A **linear contact law** in the same chain gives a visibly different, spread-out
  result: a test only, to show the law matters (§9).
- Free swing: the period equals the exact physical pendulum's (elliptic integral) to 10⁻⁶.
- Restitution of each material pair at 1 m/s matches its calibration within 1 %; the energy never grows.
- The decay: with dissipation the relative-motion energy decays while the common swing stays. Measure how many swings
  it takes and compare with a real cradle (Hutzler et al., "Rocking Newton's cradle", Am. J. Phys. 72, 1508 (2004);
  a video of the lecture's cradle if Carlo has one). The "Abklingen" tab depends on this (§5, §9).
- Determinism: the same preset gives the same run.


## 4 The look

1. **The row of chrome balls**: the shot. Five large balls under one spot, the purest chrome object of the site.
   Here chrome is right (five big balls, not thousands of small ones as on the Galton-Brett): the shared `Chrome`
   (smoothness 0.85), tuned on screenshots. The failure mode is five identical white stars in the bloom. The spot's
   highlight must stay a small sharp point below the threshold, and the rim light below the horizon (§4 of the
   design notes) so no upward face catches it.
2. **Light for a row**: one spot from above, slightly in front, its pool just covering the base plate. The balls
   mirror the studio cubemap and each other's dark sides. Real chrome balls show their neighbours; the cubemap can't.
   Optional experiment: a reflection probe at the row's centre, rendered once at the start (balls at rest; while
   swinging the error is small) — keep it only if it reads better and costs little on the Web.
3. **The wires**: thin (0.6 mm) dark lines that must not flicker or vanish at 1.1 m. Cylinders with MSAA, or the
   `Noir/Line` shader with a constant pixel width if they alias.
4. **Bullet time**: the swing brakes into the impact and **the snow stops in the air** with it (the particle
   systems' simulation speed follows the controller's factor). The second picture of the page: balls frozen
   mid-clack, flakes hanging under the spot, a red pulse running along the row.
5. **Helpers** (Anzeige):
   - *Impuls*: a white arrow (as ω) at each ball's centre along the row, ∝ its momentum; the arrows pass the momentum
     from ball to ball in the Zeitlupe. Arrows below ≈ 13 mm hide (the Motor's lesson), so the residual velocities are
     in the HUD as numbers, not as dots.
   - *Kraft*: at each contact a pair of red arrows (as D and F_C), ∝ the contact force (scale: ≈ 4 kN to 6 cm), drawn
     on top. Only during contact, so only in the Zeitlupe.
   - *Energie*: under each ball a bar of its kinetic energy (white) on its potential energy (grey); between the balls
     a small bar of the elastic energy stored in the contact; at the side the total. In the Zeitlupe the energy goes
     into a contact and comes out on the other side.
   - Labels follow the master switch only, as everywhere.
6. **The oscilloscope**: four traces F₁₂ … F₄₅ (white, stacked with offsets, labelled at the left), 0–1 ms
   horizontally; the touching chain gives overlapping humps marching along, the gap setting four separate ones.
   Not a helper: it stays with all switches off.
7. **Close view** "Stoß heranholen" (stage button and double-click, as on the Galton-Brett): the camera at the contact
   between the first two balls, low and from the side, so the force arrows and the touching point fill the view.
8. **Sound** (§9): the clack per impact, its loudness from the impact energy (synthesised clips, no
   `OnAudioFilterRead` on the Web); with gaps a short rattle; in the Zeitlupe a single slowed clack, or silence
   (to try).

Risks: the bloom stars (1); the wires (3); the Web's frame rate during an impact at 1× (≈ 8000 small steps in one
frame with gaps, should be fine, measure); the "Abklingen" tab if the model doesn't reproduce the drift on a
realistic time scale (§3: then no tab, rather than tuned dissipation).


## 5 Scenarios, controls, helpers (German UI, formal "Sie", short texts, no apparatus numbers)

| Tab | Content |
|---|---|
| **Kugelstoßpendel** | Five steel balls, one lifted on the left: n in, n out. Sliders for the balls lifted left (0–4) and right (0–4), so both sides can be dropped together; Impuls on. Zeitlupe off. |
| **Zeitlupe** | The same row with "Zeitlupe beim Stoß" on: the pulse through the chain; Kraft and Impuls on, the scope in view. A segmented control [Berührend \| Mit Spalt]: the wave vs. the sequence of two-ball collisions. HUD with contact time, peak force and the velocities after the impact. |
| **Andere Kugel** | One ball of another material [Aluminium \| Stahl \| Wolframcarbid \| Blei] at a place [außen \| Mitte]: light bounces back, heavy pushes several out, lead swallows energy. Energie on. |
| **Abklingen** | Zeitraffer (up to 10×): the clean clack gives way over dozens of swings to all balls swinging together; Energie on, the HUD splits the energy into common swing and relative motion. Only if the tests of §3 support it (§9). |

Panel *Versuch*: Kugeln im Gestell (2–7), Links gehoben, Rechts gehoben, Auslenkung (10–45°), Kontakt [Berührend |
Mit Spalt], Material and Platz (Andere Kugel), Zeitlupe beim Stoß [Aus | Ein] (in every tab; on by default only in
Zeitlupe). *Anzeige*: Impuls, Kraft, Energie (each tab those that can show something). Toolbar: pause, Neustart (the
balls lifted again), **Loslassen** (red primary), Tempo (0.05 … 1, Abklingen up to 10), sound. Stage button "Stoß
heranholen" (also a double-click).

HUD: Zeitlupe (the factor, while it slows), Stoßdauer (µs), größte Kraft (kN), größte Eindrückung (µm),
Geschwindigkeiten nach dem Stoß (v₁ … v₅, in % of the incoming one), Stöße; Abklingen: Energie (% of the start),
davon Gleichtakt.

Text (short): momentum and energy are conserved in every impact. For touching balls that alone doesn't decide what
happens: with a gap it is a sequence of simple collisions, touching it is a pulse through the row, and a little is
left behind, which is why a real cradle ends up swinging as one. In the Zeitlupe the balls barely move; the arrows
show what passes through them.


## 6 Bridge (draft; document as a §5 table in design_notes when built)

`CradleBridge` on `WebBridge`, `source: "cradle"`. Commands: `ApplyPreset {balls, liftLeft, liftRight, angleDeg,
contact: "touching" | "gap", gapMm, oddMaterial: "steel" | "aluminium" | "carbide" | "lead", oddPlace: "end" |
"middle", slowMotion, timeScale, paused, show}`, `SetHelpers {momentum, force, energy, labels}`, `SetBalls`,
`SetLiftLeft`, `SetLiftRight`, `SetAngle`, `SetContact`, `SetOddMaterial`, `SetOddPlace`, `SetSlowMotion`, `Release`
(Loslassen; not `Start`, Unity calls that itself), `SetTimeScale`, `SetPaused`, `SetSound`, `SetView`, `SetViewAt`,
`SetCamera` (test hook), `Restart`. No component on `WebBridge` may have a method named like a command (§9 of the
design notes).

State ~10 Hz real time, also paused: `run, time, stage ("rest" | "lifted" | "swinging" | "impact"), balls, angles[],
velocities[], contactForces[], slowdown (the current factor), lastImpact {durationUs[], peakForceKn, maxCompressionUm,
velocitiesAfter[]}, impacts, energy, energyCommon, momentum, timeScale, actualTimeScale, lagging, paused`.


## 7 Building it, in milestones

1. Physics assembly + tests (§3), including the literature comparison and the decay; report the numbers to Carlo
   before the look (they decide the text and whether Abklingen stays).
2. Look: frame, wires, five chrome balls, the light; **screenshots to Carlo early** (the bloom stars decide the
   page), the headless-browser check (memory note).
3. Zeitlupe, helpers, scope, the frozen snow, the close view; sound.
4. Page `cradle/`; start-page row under **Mechanik, tag "Erhaltungssätze", as 01** (VL 4–6 come before Foucault's
   VL 7; the rows after it renumbered 02–09, design notes §6 and §8); thumbnail `assets/thumbs/cradle.svg` (greyscale:
   the frame and the row, one ball out); build profile *Web - Cradle - Release* (a text copy of the Dipole's),
   `SimBuild` item → `../cradle/sim`.
5. `design_notes.md`: §1, §2, §5 table, a new section; README; roadmap status.

Unity: `Assets/Cradle/` with `CradleScene.unity` (a file copy of `StirlingScene.unity`, own GUID), `Physics/` (asmdef
`CradlePhysics`), `Scripts/`, `Tests/EditMode/`, `Editor/CradleSceneSetup.cs` on `NoirBuild`.


## 8 Lessons to carry over

- Serialized values on components override script defaults: tuning changes belong in the setup script.
- Chrome blooms on small parts facing the camera (Stirling, Galton); here the chrome is the point, so it is tuned
  first, not last.
- Arrows shorter than their heads read as dots (Motor): hide below a minimum length, give small values as numbers.
- The controller's own time factor (Tempo × Zeitlupe), never `Time.timeScale`; "Bild verlangsamt" when the frame
  can't keep up.
- `NoirBuild.Transparent` with Alpha + preserve specular, not Premultiply (if the scope's glass or anything else is
  transparent; design notes §10).
- Carlo keeps the Unity editor open: he runs the menu steps and the build; batch mode only when he says it's closed.


## 9 Questions for Carlo (ask before building; recommendations first)

| Question | Recommendation |
|---|---|
| How the collision is slowed | **Automatic Zeitlupe at each impact** (the swing brakes into it, the factor in the HUD), a switch in every tab, on in Zeitlupe. Alternatives: an instant replay of the last impact, slowed; or only the Tempo slider (useless here: 0.05× leaves the impact at 2 ms). |
| Unequal masses | **Same size, other materials** (aluminium, tungsten carbide, lead; all grey). Alternative: steel balls of other sizes (changes the geometry: the centres must stay on one line). |
| Inelastic | **One lead ball** (a real plastic contact) in Andere Kugel, no separate tab. Alternative: a restitution slider for all contacts (a model parameter, as p on the Galton-Brett). |
| The Abklingen tab | **Only if the tests show the drift** to common swinging on a realistic time scale with the calibrated dissipation; otherwise three tabs. |
| A linear contact law ("weiche Federn") as a counterfactual | **Tests only**: it is not a real material, against "true physics". A sentence in the text can say the result depends on the contact law. |
| Deformation drawn magnified (a labelled ×1000 inset of the contact) | **No**: the scope, the force arrows and the HUD's µm carry it. The roadmap allows a labelled inset (§4, Ostabweichung), so it is possible later. |
| Snow frozen in the Zeitlupe | **Yes**: it shows the slow motion without a helper. |
| Combine with the Luftkissenbahn (3.5b, roadmap §5) | **Not now**: another apparatus with its own scene; later as its own page or an apparatus switch as on the Motor page, if wanted. |
| Lifting the balls by dragging them | **No, sliders + Loslassen**: a drag orbits the camera everywhere else. |
| Place on the start page | **Mechanik, tag "Erhaltungssätze", as 01**, the rows after it renumbered. Alternative: after the Kreisel as 04 without renumbering, out of lecture order. |
| Sound | **Yes, off by default**: the clack is the apparatus' character. |
