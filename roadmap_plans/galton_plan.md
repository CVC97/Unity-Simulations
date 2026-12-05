# Plan — Galton-Brett

Handoff for the Claude session that builds it. Written 2026-12-05 at Carlo's request (roadmap 3.1, Messen und
Statistik, VL 2). **Status 2026-12-05: built** (`design_notes.md` §16, which supersedes this plan). Carlo's answers to
§9: Bernoulli with drawn hops **and** the fifth tab "Echte Stöße"; sound yes, off by default; on the start page a field
of its own, "Statistische Physik", at the end as 07 (not Mechanik 01); batch mode allowed. The rest as recommended.

Read first: `README.md`, `design_notes.md` (§4 the noir look, §5 the bridge contracts, §6 the site incl. the topic
headings on the start page, §8 adding a simulation, §9 pitfalls, §12–§15 the latest examples: `NoirBuild`, the
controller's own Tempo, sound, instruments), `roadmap.md` §1, §2 and §5. Template: `Assets/Bucket/` and
`Assets/Motor/` (scene setup on `NoirBuild`, physics assembly, tests, a page with tabs and HUD).


## 1 Why this experiment, and what the simulation adds

The Galton board is the lecture's picture of chance turning into law (VL 2: measurement, scatter, mean, standard
deviation): balls fall through rows of pins, each pin sends a ball left or right, and the bins below fill into a bell
curve. One ball is unpredictable, thousands are not. The real board shows it once, with a few hundred balls, and
then has to be turned over. The simulation shows:

- **Thousands of balls**, again and again, fast or in slow motion: the pile growing into the binomial distribution, and
  how ragged it is with few balls.
- **Why the bell**: one ball's path as a sequence of left/right decisions; the bin it ends in is the number of
  "rechts"; the number of paths to each pin is Pascal's triangle (the binomial coefficient), drawn on the pins.
- **The width ∝ √n**: more rows, a wider curve, but slower than the board grows.
- **A biased board** (p ≠ ½): the curve shifts to n p and narrows by √(p q), which no real board does on request.
- **Small samples and the mean**: 20 balls scatter far from the curve; their mean scatters much less (σ/√N): the
  standard error, which is the point of VL 2.


## 2 The apparatus (estimated; "Maße geschätzt")

A lecture board standing upright on the table, ≈ 50 cm wide and 90 cm tall:

- **The board**: a matte black back panel in a dark steel frame; a **glass front** (the Stirling's glass, faint: it
  keeps the balls in and catches a glint at the edge, it must not veil the board; tune on screenshots).
- **The hopper** at the top: a funnel holding the balls, a **slide gate** at its neck (a small lever: the release);
  the balls leave one by one.
- **The pin field**: steel pins (Ø 2 mm, 12 mm apart, rows 10.4 mm apart: a triangular lattice), 16 rows by default,
  up to 32 (the board is generated per preset: one scene, the pin field and bins rebuilt).
- **The balls**: steel balls Ø 3 mm (the shared grey metals, `LectureSteel`-like; see §4 for the glint problem),
  ≈ 2000 in the hopper (the number capped by the rows, see the bins).
- **The bins**: n + 1 slots, one pin spacing wide (inside just over 4 ball diameters), ≈ 30 cm tall, thin steel
  walls; they hold ≈ 400 balls each, so the number of balls is capped by the rows (the fullest bin, C(n, n/2)/2ⁿ of
  them, must fit: ≈ 1000 balls at 4 rows, 2000 at 16, 2900 at 32); a **scale**
  along the bottom (bin number k = 0 … n) and a height scale at the side (counts, from the packing).
- **A second scale below** for the sample tab: a short rail where each sample's mean is placed as a bead (§5).
- One **red ball** (the palette's red marker): the ball whose path is followed (helper "Ein Weg").

Size ≈ 90 cm tall; camera ≈ 1.6 m, slightly from the side; the shared proportions (floor ≈ 1.4 camera distances, spot
pool ≈ 0.4–0.5).


## 3 Physics

Plain C# assembly `GaltonPhysics`, double, a seeded random generator (PCG or xorshift, not `UnityEngine.Random`, so
tests and `dotnet test` reproduce), tested with `dotnet test`.

**The model is the lecture's** (decided in the roadmap, confirm in §9): every pin a Bernoulli trial, right with
probability p, left with q = 1 − p, independent. The motion between pins is a ballistic hop drawn to match: the
statistics are exact, the motion is a picture of them (the page says so in one sentence). A real board's balls carry
momentum and skip pins, so its distribution is only close to binomial; that is the optional fifth tab (§9).

- **Board geometry** (`GaltonBoard`): pin positions in a triangle of n rows, bin edges, the hopper's exit above the
  top pin; all in metres, y up, x across the board.
- **One ball's path** (`BallPath`): n decisions from the generator; for each row a hop from the contact point on pin
  (row, j) to the contact point on the next pin, a parabola under g with the time from the drop height
  (√(2h/g) ≈ 46 ms per row at 10.4 mm, plus a small sideways speed); a slight random jitter in the bounce (height,
  timing, ± 10 %) so balls don't move in lockstep. After the last row: the free fall into bin k = number of "rechts".
  The arc must not cut through a pin (tested).
- **The pile** (`BinPacking`): balls in a bin settle into a hexagonal packing (4 and 3 balls in alternating layers,
  layer height √3/2 d); each new ball takes a free slot in the lowest unfilled layer (random among them), falls to it
  and bounces once. Counts → height is then exact and the pile looks like a pile. No ball–ball collisions in flight:
  the release rate is limited (§4 risks) and the page says nothing about it unless asked.
- **Statistics** (`Tally`): counts per bin, N, mean and standard deviation of k (measured), the expected binomial
  N·C(n, k) pᵏ qⁿ⁻ᵏ, its normal approximation (n p, √(n p q)), the standard error σ/√N, the per-bin scatter
  ±√(N p_k (1 − p_k)); for the sample tab the list of sample means.
- **The flip** (Neustart, §9): the board turns over in its plane (≈ 2 s), the balls run back into the hopper as an
  animation (no physics, ordered by bin, staggered), the tally resets.
- **Optional: real collisions** (fifth tab, §9): 2D discs on round pins with restitution e ≈ 0.4–0.6 and a little
  friction, a fixed step (≈ 0.2 ms) with a uniform grid for the pins; balls among themselves ignored in flight (sparse),
  the bins as above. The distribution comes out of the dynamics: near-Gaussian, but its width depends on e and the
  pin spacing, not √(n p q); a tilted board (a sideways component of g) biases it physically.

Tests (EditMode + `dotnet test`):
- With a fixed seed and 10⁶ balls: the counts pass a χ² test against the binomial (n = 4, 16, 32; p = ½, 0.3), the
  mean is n p and the variance n p q within their standard errors.
- The bin index equals the number of "rechts" in the path; Pascal's numbers on the pins are C(row, j) and sum to 2^row.
- Paths: every hop starts and ends on a pin's contact point, never closer to any pin than r_pin + r_ball, and the
  time per row matches √(2h/g) within the jitter.
- Packing: no two balls overlap, all inside their bin, the height after m balls matches the layer formula.
- Sample means of N balls scatter with σ/√N (10⁴ samples of 20, within a few per cent).
- Deterministic: the same seed gives the same run (the page's Neustart can then reproduce a sample if wanted).
- Optional collision model: energy decreases at every pin contact (e < 1), no ball passes through a pin at the largest
  speed (step size check), the symmetric board gives a symmetric distribution within the noise.


## 4 The look

1. **The pour** — the shot: a stream of steel balls leaving the funnel, fanning out through the pins in a glittering
   cloud and piling up in the bins into the curve; the side spot catches every ball. **The risk is the lesson of the
   Stirling**: small chrome parts facing the camera bloom into white dots; thousands of them make a white mush. So:
   steel, not chrome (smoothness ≈ 0.6–0.7), the spot from the upper side so the highlights sit on the balls' flanks,
   the bloom threshold checked on screenshots; settled balls darker (they shade each other: a cheap per-instance
   factor by depth in the pile).
2. **Rendering thousands of balls**: one sphere mesh (low poly, ≈ 80 triangles), drawn with
   `Graphics.RenderMeshInstanced` (instancing on the material; chunks of ≤ 1023 per call for WebGL), no GameObjects per
   ball; settled balls in their own static instance buffer (written when a ball lands, not each frame). Shadows from
   the balls only in close views, or not at all (the spot's shadow map with 3000 instances is the cost on phones).
3. **The curve on the glass** (helper "Verteilung"): the expected binomial as a thin glowing line drawn on the glass
   front over the bins, at the height the counts will reach (it is a prediction the pile grows into); its normal
   approximation dashed. White glow, like the Stirling's ideal cycle on the scope.
4. **Pascal's triangle** (helper "Wege"): small white numbers beside the pins (the number of paths to each pin), fading
   out below row ≈ 10 where they get too long; with "Ein Weg" the red ball's path lights the pins it touches and its
   decisions are written along the side ("R L R R L …", k = number of R).
5. **Statistics on the board** (helper "Mittelwert und σ"): a red tick for the measured mean under the bins and a
   bracket ± σ, the expected values as grey ticks; per-bin error bars ± √(N p_k q_k) on the curve with "Streuung".
6. **The flip**: the board turns over in its plane on its stand; real boards are reset like that, and it hides the
   reset honestly.
7. **Light**: a tall flat apparatus: one spot from the upper front side, raking across the board so the pins cast
   short shadows, the frame and the bins' walls catching edges; the back panel black. Snow: none or very sparse (it
   would pass behind the glass).
8. **Sound** (§9): the rain of clicks on the pins, many voices from a small pool of samples, the louder the more
   balls are in flight; the pile's patter at the bottom. Off by default.

Risks: the glint mush (above); ball–ball overlaps in flight at high release rates (limit to ≈ 30 balls/s by default,
up to 100 with Zeitraffer; if overlaps show, delay a ball's next hop while another occupies its pin); the frame rate
on phones with 3000 instances (measure early).


## 5 Scenarios, controls, helpers (German UI, formal "Sie", short texts, no apparatus numbers)

| Tab | Content |
|---|---|
| **Galton-Brett** | 16 rows, p = ½, 2000 balls: open the gate, watch the curve grow; helpers Verteilung and Ein Weg on. |
| **Reihen** | A slider for the rows (4 … 32): the curve widens as √n; Pascal's triangle on, few balls first. |
| **Schief** | p as a slider (0.1 … 0.9, see §9 how it is shown): the curve moves to n p and narrows. |
| **Stichprobe** | 20 balls per sample: the pile far from the curve; each sample's mean put as a bead on the rail below; after many samples the beads pile into a narrow curve of width σ/√20. A button "Nächste Stichprobe". |
| *(optional)* **Echte Stöße** | The collision model (§3): the same board with real bounces; the measured width against √(n p q); a tilt slider instead of p. |

Panel *Versuch*: Reihen, Wahrscheinlichkeit rechts (Schief), Kugeln (100 … the cap of §2), Zufluss (Kugeln pro Sekunde),
Stichprobengröße (Stichprobe). *Anzeige*: Verteilung, Wege (Pascal), Ein Weg, Mittelwert und σ, Streuung, Zählung (the
counts above the bins). Toolbar: pause, Neustart (the flip), Loslassen / Anhalten (red primary: the gate), Eine Kugel,
Tempo (0.05 … 4: slow motion for one ball's path, Zeitraffer for the pile), sound.

HUD: Kugeln (unten / gesamt), Mittelwert (gemessen | erwartet n p), Standardabweichung (gemessen | √(n p q)),
Fehler des Mittelwerts (σ/√N); in Stichprobe: Stichproben, Streuung der Mittelwerte (gemessen | σ/√N).

Text (short): one ball is chance, many balls are a law; the bin is the number of "rechts"; the curve is the binomial
distribution, for many rows the Gauss curve; the scatter of a mean falls as 1/√N, which is why one measures more than
once. The motion between pins is drawn to match the model (one sentence).


## 6 Bridge (draft; document as a §5 table in design_notes when built)

`GaltonBridge` on `WebBridge`, `source: "galton"`. Commands: `ApplyPreset {rows, p, balls, rate, sampleSize,
model: "bernoulli" | "collisions", tilt, timeScale, paused, show}`, `SetRows`, `SetBias`, `SetBalls`, `SetRate`,
`SetGate` (Loslassen / Anhalten), `DropOne`, `NextSample`, `SetHelpers {curve, pascal, path, stats, errors, counts,
labels}`, `SetTimeScale`, `SetPaused`, `SetSound`, `SetView`, `Restart` (the flip). State ~10 Hz: `run, time, rows, p,
released, landed, inFlight, counts[], mean, sd, expectedMean, expectedSd, stdError, samples, sampleMeanSd, pathText,
flipping, timeScale, actualTimeScale, lagging, paused`.


## 7 Building it, in milestones

1. Physics assembly + tests (Bernoulli paths, packing, tally, sample means).
2. Look: board, hopper, pins, bins, 2000 instanced balls pouring; **screenshots to Carlo early** (the glints decide
   the page), and a frame-rate check in the headless browser (memory note on the Firefox check) and on a phone.
3. Helpers: curve on the glass, Pascal numbers, the red ball's path, mean and σ, error bars, the flip; sound.
4. Page `galton/`, start-page row (Mechanik, tag "Messen und Statistik"; VL 2 is the first lecture, so it becomes
   **01 and the rows after it are renumbered**, design notes §6 and §8; see §9), thumbnail `assets/thumbs/galton.svg`
   (greyscale: the pin triangle and the pile), build profile *Web - Galton - Release*, `SimBuild` item → `../galton/sim`.
5. Optional: the collision model and its tab (only if §9 says so and 1–4 stand).
6. `design_notes.md`: §1, §2, §5 table, a new section; README; roadmap status.

Unity: `Assets/Galton/` with `GaltonScene.unity` (a file copy of `StirlingScene.unity`, own GUID), `Physics/` (asmdef
`GaltonPhysics`), `Scripts/`, `Tests/EditMode/`, `Editor/GaltonSceneSetup.cs` on `NoirBuild`.


## 8 Lessons to carry over (Stirling, Verbrennungsmotor, Eimer, Motor)

- Serialized values on components override script defaults: tuning changes belong in the setup script.
- Chrome on small parts facing the camera blooms into white dots: here it is the main risk, not a detail (§4).
- Labels drawn on top hide together with what they label (the Pascal numbers, the counts).
- The controller's own Tempo (not `Time.timeScale`), with "Bild verlangsamt" when the frame can't keep up.
- Physics tested first, the look in screenshot rounds (expect several; the glints first).
- Carlo keeps the Unity editor open: he runs the menu steps and the build; batch mode only when he says it's closed.


## 9 Questions for Carlo (ask before building; recommendations first)

| Question | Recommendation |
|---|---|
| The model | **Bernoulli per pin with drawn hops** (exact statistics, cheap for thousands of balls; the page says the motion is drawn to match). The real collision dynamics only as the optional fifth tab. |
| A fifth tab "Echte Stöße" | **Later, if the four stand**: it adds a real lesson (a real board is only close to binomial; a tilted board biases it physically), but it is a second solver and its own tuning. |
| How p ≠ ½ is shown in Schief | **Honestly as the model's parameter** ("Wahrscheinlichkeit rechts"), the board unchanged; not a tilted board (in the Bernoulli model a tilt would be a fake). With the collision tab, a real tilt there. |
| Neustart as the flip | **Yes**: the board turns over in its plane and the balls run back (an animation, stated); a plain reset is the alternative. |
| The red ball | **Yes, one red ball** for "Ein Weg" (the palette's red marker); everything else grey steel. |
| Place on the start page | **Under Mechanik, tag "Messen und Statistik", as 01** (VL 2 is the first lecture; the rows after it renumbered to 02–07). Alternative: a heading of its own ("Messen und Statistik") above Mechanik. |
| Sound | **Yes, off by default**: the rain of clicks is the board's character. |
