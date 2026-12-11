# Plan — Nebelkammer

Handoff for the Claude session that builds it. Written 2026-12-11 at Carlo's request (roadmap 3.41, Kern- und
Teilchenphysik; the first page of that field). **Status 2026-12-11: built** with the recommendations of §9 (taken
as they stand: Carlo asked for the plan to be implemented); see `design_notes.md` §20, where the departures are recorded.
The scene's menu steps and the build are still to run, so the look (§4) is not yet tuned on screenshots.

Read first: `README.md`, `design_notes.md` (§4 the noir look, §5 the bridge contracts, §6 the site incl. the topic
headings, §8 adding a simulation, §9 pitfalls incl. the keyboard capture for pages with inputs, §16 the Galton-Brett:
thousands of instanced balls, the bloom mush, double-click with `SetViewAt`, §18 the Kugelstoßpendel: the snow's pace
from the controller, §19 GINIX: generated tables in C#, event-driven work spread over frames), `roadmap.md` §1, §2e,
§5. Template: `Assets/Galton/` (instancing, the Tempo, picking a point on the canvas) and `Assets/Cradle/` (the newest
scene setup on `NoirBuild`, the snow).


## 1 Why this experiment, and what the simulation adds

A diffusion cloud chamber makes ionising radiation visible: above a cold black plate, alcohol vapour is
supersaturated in a thin layer, and every charged particle that crosses it leaves a trail of ions on which droplets
condense into a white track, lit from the side. Short thick tracks are alphas, thin wiggly ones electrons, straight
thin ones mostly muons from the sky. The lecture shows it for a few minutes, from a distance, and every track is gone
in a second or two. The simulation shows:

- **The tracks, close and as long as wanted**, with what each one is: a label on demand, the ruler on the plate,
  a double-click on a track to measure it (length, and from it the energy; in the field the radius and the momentum).
- **The background that is always there**: muons, electrons, now and then an alpha from radon in the air, with their
  real rates.
- **Sources** one at a time: an alpha emitter (all tracks the same length: the range is sharp), a beta emitter
  (curly tracks of every length), thoron from a gas mantle (two alphas from one point within a fraction of a second:
  a decay chain seen directly).
- **A magnetic field**: electrons curl with a radius that gives their momentum; alphas and muons hardly bend, for
  different reasons (an alpha's momentum is large, a muon's larger still).
- **A long exposure**: tracks collected as in a photograph, so the alpha source's star with its sharp edge and the
  spread of the betas can be compared at a glance.
- **Shielding**: a sheet of paper stops the alphas; aluminium thins out the betas.


## 2 The apparatus (estimated; "Maße geschätzt")

A large lecture diffusion chamber, continuous operation (no expansion), on a bench:

- **The viewing area** 45 × 45 cm: a black metal plate, cooled to ≈ −28 °C from below (the cooling unit in the housing
  under it, its fans behind grilles), under a glass hood ≈ 20 cm high (the Galton-Brett's glass: no environment
  reflections, only highlights and edges).
- **The alcohol supply**: a heated trough with felt along the top of the hood's walls (isopropanol), out of which the
  vapour diffuses down to the cold plate. The **sensitive layer** is ≈ 1 cm thick just above the plate (a parameter
  of the physics, §3).
- **The clearing field**: a grid of thin wires over the plate edge with a high voltage that sweeps away old ions (the
  reason the chamber doesn't fog up); its supply in the housing with a small display.
- **The light**: a white LED strip along one long side, just above the plate, shining across it (grazing); the room
  dark. This is the light of the scene: the tracks are lit by it, the rest only by a faint rim light.
- **The source holder**: a rod through a port in the hood's side wall, the source on its tip at the plate's level
  in the middle of the sensitive layer; it slides in and out (Quelle einsetzen / entfernen). A small frame in front
  of it takes an absorber sheet (paper, aluminium).
- **The magnet** (Magnetfeld tab): a strong permanent magnet under the plate below the source's area, its pole face
  ≈ 10 × 10 cm, ≈ 0.1–0.2 T in the layer (a field map computed, §3); see §9 for the alternative.
- **The gas mantle** (Thoron tab): an old thoriated gas mantle in a small dish at the plate's edge, its thoron
  diffusing into the chamber.

Camera ≈ 1.0 m, from the front above at ≈ 50°, so the plate fills the view and the light strip is at the side; a
close view straight down onto the source's area ("Quelle heranholen") and one onto the plate's centre.


## 3 Physics

Plain C# assembly `CloudPhysics`, double, a seeded generator (PCG32 as `GaltonRandom`), no engine references, tested
with `dotnet test`. **The transport is true** (tabulated stopping powers, ranges and fluxes); **the droplets are a
visual model** (their growth, sinking and fading tuned to look like a real chamber, stated on the page).

- **The gas**: air with isopropanol vapour at the layer's temperature (≈ −20 °C on average): its density ≈ 1.15 × that
  at room temperature, so ranges are ≈ 15 % shorter than the textbook's in air (Am-241's 4.0 cm → ≈ 3.4 cm; to be
  computed from the composition).
- **Stopping powers and ranges** (`Stopping`): NIST's ASTAR (alphas) and ESTAR (electrons) for dry air, plus the
  vapour's share by Bragg's additivity, stored as generated C# tables (as GINIX's materials; the script in `Tools/`),
  scaled by density. Muons by Bethe–Bloch (minimum-ionising in this range: ≈ 2.2 keV/cm in the cold gas).
- **Alphas** (`AlphaTrack`): straight, the energy loss along the path from the table (the Bragg curve: the droplets
  denser towards the end), range straggling ≈ 1 %, a rare kink from nuclear scattering near the end, short delta rays.
  Through an absorber the energy before the gas from the absorber's table (paper ≈ 80 µm stops 5.5 MeV).
- **Electrons** (`ElectronTrack`): condensed-history Monte Carlo: steps of a fraction of the remaining range, the energy
  loss from ESTAR, the deflection per step by the Highland formula (a Gaussian core), occasional hard deflections
  (single scattering tail), delta rays by Møller; in the field the Lorentz force on each step. Their tracks wander,
  curl near the end, leave the layer up or down and come back.
- **Muons** (`Cosmics`): the sea-level flux ≈ 1 per cm² and minute through a horizontal surface, the cos² θ zenith
  distribution, the momentum spectrum tabulated (most above 1 GeV/c); straight lines through the whole chamber, visible
  only inside the layer: a steep muon leaves a stub of ≈ 1 cm, a flat one a long track. **Rates** from the flux: ≈ 34
  muons per second through the plate; a track longer than 5 cm only about once in 20 s (the roadmap's "every few
  seconds" was optimistic: to check against videos of real chambers; the layer's thickness decides).
- **The rest of the background**: electrons from cosmic rays and from gamma rays of the room (Compton electrons
  starting in the gas), radon-222 and its daughters in the air (an alpha anywhere in the layer every ≈ 10–20 s at
  ≈ 30 Bq/m³ indoors; 5.49, 6.00, 7.69 MeV). Rates as stated estimates.
- **Sources** (`Sources`): Am-241 (α 5.49 MeV; its 60 keV gammas hardly interact in the gas, ignored, stated); Sr-90/Y-90
  (β⁻ up to 0.55 and 2.28 MeV, the measured spectra tabulated); Ra-226 as an option (α 4.78, 5.49, 6.00, 7.69 MeV from the
  chain: several sharp ranges, §9); thoron from the mantle: Rn-220 (α 6.29 MeV, T½ 55.6 s) then Po-216 (α 6.78 MeV,
  T½ 0.145 s) from the same point, in another direction: the V. Activities chosen for a lively but readable chamber
  (stated: "Aktivität wie bei einer Schulquelle"), the emission isotropic, only the tracks that start into the layer
  matter.
- **The magnet** (`Field`): a field map of the block magnet (two charged sheets, the usual closed form), vertical in
  the layer, weaker towards the edges; tests check the radius p/(qB) in a uniform part. Electron radii at 0.1 T: 1.1 cm at
  0.1 MeV, 4.7 cm at 1 MeV; an alpha of 5.5 MeV 3.4 m, a 1 GeV/c muon 33 m: straight on this scale.
- **The droplets** (`Droplets`, visual model): along each track droplets in proportion to the energy lost per cm
  (compressed: an alpha's 10³ × an electron's would be a white bar against an invisible hair; the compression stated),
  appearing over ≈ 0.1–0.3 s, growing, sinking (≈ 3 mm/s for 10 µm drops, Stokes), spreading by diffusion and the gas's
  slow drift, gone after ≈ 1–3 s (a track's life: tuned on videos). Plus the **drizzle**: the fine rain of droplets that
  falls through every running chamber (the Cradle's snow, smaller and dimmer).
- **Time**: real time with the controller's own Tempo (0.1 … 1; in the long exposure up to 20 ×, a Zeitraffer), never
  `Time.timeScale`. The particles cross in nanoseconds: the tracks appear at once. **Pause freezes the droplets** too.
- **Measuring** (`Measure`): for a picked track its particle, its visible length in the layer, for a stopping alpha the
  energy from the range table (the inverse), for an electron in the field the radius fitted to its first part and the
  momentum from it.

Tests (EditMode + `dotnet test`):
- Alphas: the range of 5.49 MeV in dry air at 15 °C against ASTAR within 1 %; the energy deposited along a stopping
  track equals the initial energy; the Bragg curve's peak near the end; the absorber: 5.5 MeV stopped by 80 µm of paper.
- Electrons: the mean path to rest against ESTAR's CSDA range within 5 %; the deflection after a given thickness against
  Highland's width; energy conserved (deposits + delta rays); in a uniform field the radius p/(qB) within 1 % for a
  track without scattering, and the sign of the curl from the charge.
- Muons: the sampled zenith distribution against cos² θ (χ²), the rate through the plate against the flux, the visible
  lengths' distribution against the layer's geometry.
- Thoron: the times between the two alphas exponential with T½ 0.145 s; both from the same point.
- Rates: background and sources within their statistical errors over 10⁴ s.
- Determinism: the same seed gives the same tracks.


## 4 The look

1. **The shot**: the black plate seen at an angle, a band of light grazing over it from the strip at the side; in the
   layer white tracks appear out of nothing, the alphas' thick short strokes from the source in a star, electrons'
   faint threads wandering off, now and then a long straight line across the plate; the drizzle shimmering in the
   light; all of it fading and replaced. The tracks are the picture, the apparatus around them dark.
2. **Droplets as instanced particles** (`Graphics.RenderMeshInstanced` billboards in chunks of 1023, as the
   Galton-Brett's balls, or a particle system fed from the physics: measure both): a few hundred to a few thousand per
   track, ≈ 10⁴–5 · 10⁴ alive. **The risk is the Galton-Brett's white mush**: additive droplets piling up in the bloom.
   So each droplet faint, the brightness of an alpha's core limited, the bloom threshold checked on screenshots.
3. **The light's direction matters**: small droplets scatter forward much more than sideways (Mie); a track is brighter
   when the camera looks towards the strip. An optional factor from the angle between the light and the view, so
   orbiting changes the brightness as in a real chamber. To try, keep if it reads well.
4. **The hood**: glass without environment reflections (Galton, Eimer); the light strip's reflection in it is the
   failure mode to look for. The trough's felt a dull grey band, the wire grid fine dark lines.
5. **Helpers** (Anzeige; all off = the bare chamber):
   - *Teilchen*: a label at each fresh track (α, β⁻, β⁺, μ, e⁻), small, grey, fading with the track.
   - *Maßstab*: a centimetre grid on the plate (faint lines, numbers every 5 cm), drawn under the tracks.
   - *Bahn*: a muon's full straight path through the chamber as a faint line (from above, through the layer, into the
     plate), so the stubs read as steep tracks; an electron's path outside the layer likewise.
   - *Feld*: the magnet's field as ⊙ / ⊗ symbols on the plate (the Dipol's symbols), size ∝ √B.
   - The **measured track** red (the palette's red marker), its numbers in the HUD.
6. **Long exposure** (Belichtung [Live | Langzeit]): the droplets of finished tracks are not removed but kept as a faint
   image on the plate (a render texture accumulated each frame from the droplets), as a photograph with an open
   shutter; the live tracks on top. Neustart clears it.
7. **Light and camera**: the LED strip a long emissive bar with a spot of its own grazing across the plate (≈ 5° above
   it); rim light below the horizon (shared); ambient very low; the drizzle and the tracks lit only inside the band.
   No snow (the drizzle replaces it).

Risks: the mush (2); tracks that read as particle noise instead of fine lines (the droplets' size, spacing and
growth decide; tune on screenshots and against videos); the frame rate on phones with many droplets; the glass.


## 5 Scenarios, controls, helpers (German UI, formal "Sie", short texts, no apparatus numbers)

| Tab | Content |
|---|---|
| **Hintergrund** | No source: muons, electrons, now and then a radon alpha. Teilchen on. "What is always there." |
| **Alphastrahler** | Am-241 (or Ra-226, §9) in the holder: the star of tracks of one length; Absorber [Keiner \| Papier]; Maßstab on. |
| **Betastrahler** | Sr-90: thin curly tracks of every length; Absorber [Keiner \| Aluminium 1 mm]. |
| **Thoron** | The gas mantle: alphas from anywhere in the layer, and the V of two alphas a fraction of a second apart. |
| **Magnetfeld** | Sr-90 over the magnet: electrons curling; the field's strength and direction (umpolen); Feld on. |

Panel *Versuch*: Quelle [eingesetzt | entfernt] (as the red primary in the toolbar too), Absorber, Feldstärke and
Umpolen (Magnetfeld), Belichtung [Live | Langzeit] in every tab. *Anzeige*: Teilchen, Maßstab, Bahn, Feld (each tab
those that can show something). Toolbar: pause, Neustart (clears the chamber and the exposure), **Quelle einsetzen /
entfernen** (red primary; not in Hintergrund and Thoron), Tempo (0.1 … 1, with Langzeit up to 20). Stage button "Quelle
heranholen" (the close view from above). **A double-click on a track measures it** (it turns red, the HUD shows
particle, length, energy or radius and momentum); a double-click beside the tracks goes back.

HUD: Spuren pro Minute (α, Elektronen, Myonen; counted over the last minute), Belichtungszeit (Langzeit), Feldstärke
(Magnetfeld), the measurement.

Text (short): what condenses where and why; the three kinds of tracks and what makes them look different (how much
they ionise per centimetre, how heavy they are); the range of alphas is sharp, that of betas not; most straight tracks
come from the sky. The droplets are a model, the tracks' lengths and rates real (one sentence).


## 6 Bridge (draft; document as a §5 table in design_notes when built)

`CloudBridge` on `WebBridge`, `source: "cloud"`. Commands: `ApplyPreset {tab, source: "none" | "am241" | "ra226" |
"sr90" | "thoron", sourceIn, absorber: "none" | "paper" | "aluminium", field (T, signed), exposure: "live" | "long",
timeScale, paused, show}`, `SetHelpers {labels, ruler, paths, field}`, `SetSourceIn`, `SetSource`, `SetAbsorber`,
`SetField`, `SetExposure`, `SetTimeScale`, `SetPaused`, `PickAt` (JSON `{x, y}`: the canvas point, 0…1 from the bottom
left; measures the nearest track within a few pixels, or clears), `SetView`, `SetCamera` (test hook), `Restart`. No
component on `WebBridge` may have a method named like a command (design notes §9).

State ~10 Hz real time, also paused: `run, time, tab, source, sourceIn, absorber, field, exposure, exposureTime,
ratesPerMinute {alpha, electron, muon}, counts {…}, tracksAlive, droplets, picked {kind, lengthCm, energyMeV,
radiusCm, momentumMeV, charge} (null if none), timeScale, actualTimeScale, lagging, paused`.


## 7 Building it, in milestones

1. **Physics assembly + tests** (§3): tables, alphas, electrons, muons, sources, rates. Report the rates and the
   visible-length distribution to Carlo before the look (they decide how lively the chamber is).
2. **The look first on the tracks**: the plate, the strip's light and the droplets, with the physics feeding them;
   **screenshots to Carlo early** (fine lines or noise, the mush), the headless-browser check (memory note) with its
   frame rate; compare with a video of a real chamber.
3. The apparatus around it (hood, trough, cooling housing, clearing grid and supply, source holder, absorber frame,
   magnet, mantle), the views; the helpers; the long exposure; picking and measuring.
4. Page `cloud-chamber/`; start-page row under a new heading **Kern- und Teilchenphysik** (after Optik, before
   Statistische Physik, roadmap §5), tag "Strahlung und ihr Nachweis", as **10** (the Galton-Brett becomes 11; design
   notes §6, §8); thumbnail `assets/thumbs/cloud-chamber.svg` (greyscale: the plate in its band of light, a star of
   short strokes, one long line); build profile *Web - Cloud - Release* (a text copy of the Kugelstoßpendel's),
   `SimBuild` item → `../cloud-chamber/sim`.
5. `design_notes.md`: §1, §2, §5 table, a new section; README; roadmap status.

Unity: `Assets/CloudChamber/` with `CloudChamberScene.unity` (a file copy of `CradleScene.unity`, own GUID), `Physics/`
(asmdef `CloudPhysics`), `Scripts/`, `Tests/EditMode/`, `Tools/` (the table scripts, not built),
`Editor/CloudChamberSceneSetup.cs` on `NoirBuild`.


## 8 Lessons to carry over

- Thousands of small bright things bloom into a mush (Galton): faint droplets, the threshold checked first.
- Glass without environment reflections, only highlights (Galton, Eimer); `NoirBuild.Transparent` with Alpha +
  preserve specular (design notes §10).
- Generated tables as C# (GINIX), so the physics runs in `dotnet test` without Unity.
- The controller's own Tempo; the drizzle's pace from it (the Cradle's snow); "Bild verlangsamt" when the frame can't
  keep up.
- Labels small and fading with what they label; arrows and symbols hidden below a readable size (Motor).
- A page with inputs (if any) needs Unity's keyboard capture off (design notes §9).
- Serialized values override script defaults: tuning in the setup script.
- Carlo keeps the Unity editor open: he runs the menu steps and the build; batch mode only when he says it's closed.


## 9 Questions for Carlo (ask before building; recommendations first)

| Question | Recommendation |
|---|---|
| The chamber type | **A large continuous diffusion chamber** (45 × 45 cm), as in lecture halls. Alternative: Wilson's expansion chamber (tracks only at the moment of expansion: historical, less lively). |
| The magnet | **A real block magnet under the plate** with its computed field, so the curling is strongest over it and fades outside. Alternative: an idealised uniform field over the whole plate (cleaner circles, stated as an idealisation). |
| The alpha source | **Am-241 by default, Ra-226 as a switch** in the tab: Ra-226's chain gives several sharp ranges, a strong picture in the long exposure. |
| Thoron as its own tab | **Yes**: the V of two alphas is a decay chain seen directly, and the gas mantle is a classic of the lecture. |
| Long exposure | **A switch in every tab**, not a tab of its own. |
| Measuring by double-click | **Yes**; the close view by the stage button only (the double-click is taken). |
| The helper *Bahn* (paths outside the layer) | **Yes**, gated: it explains the stubs. |
| Brightness from the viewing angle (forward scattering) | **Try it**, keep if it reads well. |
| Sound | **None** (a chamber is silent but for its fans). Alternative: a Geiger counter beside it, clicking (a second detector). |
| Place on the start page | **Kern- und Teilchenphysik, a new heading after Optik, as 10**; the Galton-Brett 11. Tag "Strahlung und ihr Nachweis". |
