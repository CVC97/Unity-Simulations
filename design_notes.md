# Design notes — Physikversuche (engine simulations)

What was built and why: the decisions behind the site and its simulations, for anyone (or any Claude session) who
extends it or adds the next simulation. **How to** set up, build and publish is in `README.md`.

Built by Carlo (physics education group, Göttingen) with Claude, from 2026-11-18. Claude writes code and editor
scripts; Carlo checks in the editor and decides the look.


## 1 Origin and status (2026-11-20)

The first simulation, the **Vorlesungskreisel**, was made in the precession repo (`ilias-precession-simulation`,
commit `5f36b9b`) as a third build next to its toy top and lab gyroscope, then moved here: it doesn't belong to the
ILIAS learning module (gated learning path for the lab experiment, light theme, panel rules), and further lecture
experiments will follow in the same style. The precession repo was returned to its state before (module and original
untouched); its physics and view scripts were **copied**, not shared: a fix on one side doesn't reach the other.

| | |
|---|---|
| Name | **Physikversuche** (until 2026-11-28 "Vorlesungsversuche": the roadmap goes beyond the lecture) |
| Site | static, GitHub Pages, published on a `site-v*` tag (`.github/workflows/pages.yml`) |
| Unity | one project `unity-simulations/` for all simulations, Unity 6000.6.4f1, URP, Web |
| Simulations | `gyroscope/` (Vorlesungskreisel), `foucault/` (Foucault-Pendel, from 2026-11-24, section 11), `stirling/` (Stirling-Motor, from 2026-11-28, section 12), `combustion/` (Verbrennungsmotor, from 2026-11-29, section 13) |


## 2 Layout

```
unity-simulations/Assets/Shared/        the noir look and what every simulation uses
  Materials/                the apparatus materials every simulation uses (LectureSteel, Chrome, DarkSteel, CastIron,
                            Floor, Black; values in NoirEditor.LectureMaterials, since 2026-11-25); arrows L (yellow),
                            ω (white), D (red), marker (red), snowflake, trail, label (black halo)
  NoirVolumeProfile.asset   post-processing: bloom, tonemapping, contrast, vignette, film grain
  Textures/                 studio_reflection.hdr (small cubemap: reflections for metal)
  Meshes/                   SmoothCylinder (96 sides)
  Scripts/                  SimulationTime, OrbitCamera, VectorArrow(3D), ArrowBase, VectorLabel, ConeMesh, HelperCone,
                            PhysicsToUnity
  Shaders/                  LightShaft (a visible beam: soft at its silhouette, additive)
  Physics/                  Vec3d in the plain assembly SharedPhysics (no engine references); both physics
                            assemblies reference it (moved from Gyroscope/Physics on 2026-11-24, GUID kept)
  Plugins/SimBridge.jslib   C# → page: window.onSimMessage(message)
  Editor/                   NoirEditor (shared materials, FindInScene, labels, smooth cylinder), SimBuild (web builds
                            into the site), NoirBuild (parts, generated meshes and materials for a setup script; taken
                            from the Stirling's setup for the Verbrennungsmotor, 2026-11-29)
unity-simulations/Assets/Gyroscope/     the Vorlesungskreisel: scene, apparatus, controller, helpers, bridge, physics, tests, setup
unity-simulations/Assets/Foucault/      the Foucault-Pendel: the same parts (section 11)
unity-simulations/Assets/Stirling/      the Stirling-Motor: the same parts, generated meshes and textures (section 12)
unity-simulations/Assets/Combustion/    the Verbrennungsmotor: the same parts (section 13)
unity-simulations/Assets/WebGLTemplates/Noir   loading screen of the full-window version (<sim>/sim/index.html)
assets/                     the site: noir.css, sim.js, fonts/ (Bebas Neue, Inter; SIL OFL), thumbs/ (start page)
<name>/                     one simulation's page (index.html + <name>.js) and its build (sim/)
```

**One Unity project for all simulations**, `unity-simulations/` (Carlo, 2026-11-20; named so for the Hub and file managers): the look is shared by construction, one set of
packages and settings. Each simulation has its own scene and build profile and builds only its own scene.

**The page holds the canvas itself** (no iframe): commands go straight to `unityInstance.SendMessage`, the state
comes back through a global function. No postMessage, origin check or allowlist — those were needed in the module
only because Angular hosted the build in an iframe.


## 3 The Vorlesungskreisel: apparatus and physics

A thin, light disk (with a picture on top) on a long rod; the rod ends in a heavy tripod with a ring at its feet.
Disk, rod, tripod and ring are one rigid body spinning about the rod; the tripod's apex rests on the tip of a thin fixed
pin on a pedestal. Numbers are **estimates** (`LectureGyroscope.asset`): disk 150 g, R 0.20 m at +0.75 m; rod 0.35 kg;
legs 0.6 kg; ring 2.5 kg, R 0.09–0.14 m at −0.119 m. I₃ ≈ 0.041 kg m², I₁ ≈ 0.21 + m·0.75² kg m².

| Decision | Why |
|---|---|
| **Heavy ring below the tip → the bare top hangs** (k < 0) | The real apparatus carries most weight in the tripod (Carlo). A hanging top is stable without spin and precesses *against* its spin sense — the first insight of the page. |
| **Add-on weight on the hub** (0–300 g): 120 g balance it (k = 0 exactly within ±5 g), more makes it top-heavy | One apparatus shows all three regimes. The snap to k = 0 lets the force-free helpers (nutation cones) appear; physically it is a fine-tuned weight. The ring's height is chosen so that 120 g is the balance. |
| **Stop at 32°** (`ApparatusRig.stopThetaDeg`): a tripod leg touches the pin; the physics stops, `fallen` until restart | Slow top-heavy tops tip; better an honest stop than passing through the pin. A slider change after the stop restarts. |
| **Vectors drawn from the spike on the hub** (`VectorDisplay.anchorHeight`) | From the pivot, L⃗ and ω⃗ would run hidden inside the 75 cm rod. |
| Physics = the precession repo's `GyroscopeModel` (symmetric heavy top, Euler angles, reduced form, RK4 with substeps, double) | Tested; k < 0 works unchanged (tests: energy, reversed steady rate, stability limit, tipping). |

Physics notes:
- Steady precession exists for a hanging top at any spin; for a top-heavy one only if I₃²ω₃² ≥ 4 k I₁ cos θ
  (300 g, 15°: ≈ 330 rpm). Released at 15° with 300 g: tips below ≈ 350 rpm, dips to 26° at 400 rpm, < 18° from 600.
- Euler angles are singular at θ = 0. The hanging top released at low spin swings back towards the vertical: with spin
  it turns just short of it (≈ 0.07° at 1 rpm), at exactly 0 rpm it swings through (θ < 0, harmless). Checked stable at
  the real step (0.2 ms); a very small but nonzero spin with a much larger step would not be.
- The rest (conventions, display spin limiter, trail fed from the integration, `SimulationTime`) is as in the precession
  repo's design notes, section 3.


## 4 The noir look (Carlo, tuned on screenshots 2026-11-18)

The original toy top's look (black stage, spotlight pool, snow lit only in the spot, emissive vectors with bloom,
film grain), scaled ×4 to an apparatus 1.6 m tall. Colour only for the red marker and the vectors; everything else
greys. **Precession light grey** (Carlo: no blue). Cones: Nutationskegel grey, Rastpolkegel yellow (around L⃗),
Gangpolkegel white (contains ω⃗). The Nutationskegel is a darker mid grey (110, 112, 118; Carlo, 2026-11-23): the cones
are additive and faint, so the earlier light grey at 0.14 looked as bright as the white Gangpolkegel at 0.1.

Lessons (each was a visible fault first):
- **Metal needs something to reflect.** Without baked lighting there is no reflection probe: steel and chrome mirror the
  black stage and turn black. A small studio cubemap at intensity 0.55, plus ambient 0.09 (original 0.04).
- **The original's rim light** (directional, on the camera) came from behind 20° above: at low camera angles every
  horizontal top (foot, collar, floor) mirrored it into the bloom as a white ball. From 3° below the horizon it still
  rims the vertical parts but no upward face can catch it. With that fixed the materials could be glossy again
  (chrome 0.85, lacquer 0.75).
- **Floor rough** (smoothness 0.08): at grazing angles the Fresnel highlight of the spot bloomed. The camera stays above
  4° pitch.
- **Light cones**: additive URP Unlit with an alpha ramp along the cone (HelperCone's UV v: apex 0 → rim 1), faint
  (surface 0.1–0.14); rim lines below the bloom threshold. Brighter ones dominated the scene.
- The skybox is gone (the camera clears to black; it cost 2 MB).
- **One set of materials, a light per apparatus** (Carlo, 2026-11-25). The Foucault-Pendel's own copies drifted apart
  over four rounds of "too bright" and still didn't reach the Kreisel's look: the cause was the light, not the
  surfaces. So the metals and the floor are shared assets (`Assets/Shared/Materials`, moved from the Kreisel's folder
  with their GUIDs), and each simulation gets the lighting its shape needs: the Kreisel, a tall silhouette, a soft spot
  from the side; the pendulum, which lies flat, a hard shaft from above (section 11). A scene keeps its own material
  only for parts the others don't have (the Kreisel's lacquer, rubber, disk).
- Spot shadows need the URP shadow distance (`PC_RPAsset`, the Web quality level): 3 m, set for the Kreisel's camera
  at 2.9 m, cut off every shadow in the Foucault hall (camera 7.5 m). 20 m since 2026-11-25; on the Kreisel this only
  keeps the shadows when zoomed out. The Mobile asset has no spot shadows at all.

The disk shows a picture (`Assets/Gyroscope/Textures/DiskArt.png`, square, the disk is the inscribed circle); until it
exists a generated placeholder (moon behind cell bars, one red spot). It must be original art: no characters from
films or comics.


## 5 Page ↔ simulation contract

### Vorlesungskreisel

Page → simulation: `unityInstance.SendMessage("WebBridge", cmd, value)`, through `sim.send(cmd, value)`
(`assets/sim.js`: objects as JSON, booleans as 1/0, queued until Unity runs).

| Command | Value | Effect |
|---|---|---|
| `ApplyPreset` | JSON, complete state (missing keys → defaults of `GyroscopePreset`) | one restart |
| `SetHelpers` | JSON, partial `{L, omega, D, labels, precessionCone, nutationCone, spaceCone, bodyCone, trail}` | live |
| `SetRpm`, `SetAddOnMassGrams`, `SetTheta0Deg` | number | the running top continues (segment + 1) |
| `SetStartMode` | `"guided"` / `"released"` | restart |
| `SetFriction`, `SetPushThetaDot`, `SetPushPhiDot` | number | no restart |
| `SetTimeScale`, `SetPaused` | number / 0–1 | |
| `Restart`, `Push` | — | a `Push` right after a preset hits the new run |

Simulation → page: `window.onSimMessage({source: "gyroscope", type: "ready" | "state", …})`; state ~10 Hz real time,
also paused: `run, segment, time, thetaDeg, phiDeg, phiDot (signed: < 0 = against the spin), omegaR, omegaP,
addOnMassGrams, balanced, paused, spinLimited, fallen`.

The cones are gated by physics in the simulation (precession cone only with torque; nutation cones only balanced and
after a push), the switches only say what *may* be shown. All switches off = the bare experiment.


### Foucault-Pendel

Same mechanics (`WebBridge`, `sim.send`, `SimPostToPage`), `FoucaultBridge`:

| Command | Value | Effect |
|---|---|---|
| `ApplyPreset` | JSON, complete state `{latitudeDeg, amplitude, frame, timeScale, paused, show}` (missing keys → defaults of `FoucaultPreset`) | one release |
| `SetHelpers` | JSON, partial `{omega, coriolis, plane, compass, labels, trace}` | live |
| `SetLatitude` | number, deg, north positive | the pendulum swings on (segment + 1) |
| `SetAmplitude` | number, m horizontally, 0.8–1.6 | released anew |
| `SetFrame` | `"earth"` / `"stars"` | live; stars is only shown at ±90° |
| `SetTimeScale` | number, the Zeitraffer factor (1 … 2000) | live; *not* Unity's time scale |
| `SetPaused` | 0–1 | |
| `Restart` | — | released anew |

Simulation → page: `{source: "foucault", type: "ready" | "state", …}`; state ~10 Hz real time, also paused: `run,
segment, time (s simulated), latitudeDeg, planeRateDegPerHour (signed: < 0 = clockwise), turnedDeg (measured, signed),
amplitude, swingPeriod, timeScale, actualTimeScale, lagging, frame (shown), starsAllowed, pinsDown, pinsTotal,
bobVisible, paused`.

The Coriolis arrow hides while the fan replaces the bob; labels and trace follow the master switch only (as on the
Kreisel); the fan, the degree ring and the pins are not helpers.


### Stirling-Motor

Same mechanics, `StirlingBridge` (with `SimulationTime`, `StirlingSound`, `StirlingViews` on `WebBridge`):

| Command | Value | Effect |
|---|---|---|
| `ApplyPreset` | JSON, complete state `{mode: "engine" \| "driven", heaterW, brake, load, motorRpm, direction: "forward" \| "backward", warm, startRpm, phases, timeScale, paused, show}` (missing keys → defaults of `StirlingPreset`) | restart; `startRpm` > 0 settles 120 s out of sight first |
| `SetHelpers` | JSON, partial `{gas, ideal, energy, strobe, labels}` | live |
| `SetHeater` | number, W (0–300) | live |
| `SetLoad` | number, N m, the brake's torque (0–1.2; only with `brake`) | live |
| `SetMotorRpm` | number (0–900), driven tabs | live |
| `SetTimeScale` | number, the Tempo (0.05 … 20) | live; *not* Unity's time scale |
| `SetPaused`, `SetSound` | 0–1 | |
| `SetView` | `"engine"` / `"scope"` | the camera glides to the oscilloscope's screen and back |
| `Restart`, `Push` | — | `Push` = Anwerfen (engine tabs) |

Simulation → page: `{source: "stirling", type: "ready" | "state", …}`; state ~10 Hz real time, also paused: `run, time, mode,
rpm (signed: < 0 = against the engine sense), crankDeg, tHot, tCold, tCoil (°C: head, cold end, coil), pressure (bar),
volume (cm³), turnValid, workPerTurn, qHot, qCold (J per turn, into the gas positive), power, brakePower, efficiency,
carnot, motorPower, cop, carnotCop (−1: no temperature difference yet), phase, stalled, strobe (flashing), displaySlowed (the parts drawn slower than they run), timeScale,
actualTimeScale, lagging, paused`. Per-turn values are of the last full turn; `turnValid` is false while the shaft stands
or creeps. The loop itself stays in Unity (the oscilloscope); the page only shows numbers.

The oscilloscope and the brake are instruments, not helpers (they stay with all switches off); the labels of the
energy arrows follow the master switch only.


### Verbrennungsmotor

Same mechanics, `CombustionBridge` (with `SimulationTime`, `CombustionSound`, `CombustionViews` on `WebBridge`):

| Command | Value | Effect |
|---|---|---|
| `ApplyPreset` | JSON, complete state `{fuel: "petrol" \| "diesel", compression (0 = the fuel's usual 10 / 18), load, spark, mode: "free" \| "bench", benchRpm, firing, startRpm, phases, scale: "linear" \| "log", timeScale, paused, show}` (missing keys → defaults of `CombustionPreset`) | restart; settles 20 cycles out of sight first (free with `startRpm` 0: standing) |
| `SetHelpers` | JSON, partial `{charge, ideal, energy, strobe, labels}` | live |
| `SetFuel` | `"petrol"` / `"diesel"` | restart with the fuel's usual ε (the page sends the tab's preset instead) |
| `SetCompression` | number, ε (6–22) | at the next gas-exchange TDC; the head glides there |
| `SetLoad` | number, 0–1: petrol the throttle, diesel the fuel quantity | live (diesel: from the next injection) |
| `SetSpark` | number, ° before the firing TDC (0–45) | live |
| `SetBenchRpm` | number (600–3000) | live (not on the page yet) |
| `SetScale` | `"linear"` / `"log"` | the oscilloscope's scale |
| `SetTimeScale` | number, the Tempo (0.005 … 1) | live; *not* Unity's time scale |
| `SetPaused`, `SetSound`, `SetFiring` | 0–1 | |
| `SetView` | `"engine"` / `"scope"` | the camera glides to the oscilloscope's screen and back |
| `StartEngine`, `StopEngine`, `Restart` | — | Starten (fuel and ignition on; a standing free engine is cranked), Abstellen (off; on the bench the machine drives it). Not `Start`: Unity would call that itself |

Simulation → page: `{source: "combustion", type: "ready" | "state", …}`; state ~10 Hz real time, also paused: `run, time,
fuel, mode, rpm, crankDeg (0–720, 0 = TDC at the start of intake), stroke ("intake" | "compression" | "power" |
"exhaust"), pressure (bar), volume (cm³), tGas, tWall, tExhaust (°C; the exhaust thermocouple lags 2 s), compression,
intakePressure (bar), load (the governor's in free mode), throttleDeg, spark, firing, cranking, stopped, noStart,
cycleValid, workPerCycle, imep (bar), pumpingWork (J), fuelMg, fuelPower, power (indicated), brakePower (< 0: the machine
drives), wallPower, exhaustPower (W), efficiency (indicated), brakeEfficiency, idealEfficiency, peakPressure (bar),
peakAngle (° after TDC), lambda (0 = none), knocking, misfire (in the last cycle), strobe, displaySlowed, timeScale,
actualTimeScale, lagging, paused`. Per-cycle values are of the last full cycle; `cycleValid` is false while the engine
stands. The loop stays in Unity (the oscilloscope).

The oscilloscope, the thermometers, the dynamometer and the flame are not helpers (they stay with all switches off);
the oscilloscope's scale is an instrument setting (a segmented control in *Anzeige*, outside the master switch).


## 6 The site

- **Plain static pages**, no framework and no build step: a few pages with sliders and text don't need one, and Carlo
  reads Python/C more easily than TypeScript. Shared look in `assets/noir.css`, shared code in `assets/sim.js`
  (loading with progress and errors, command queue, wheel guard, fullscreen, control builders).
- **One simulation, several scenarios** per page (tabs): one WebGL load; each tab sends a complete preset and swaps
  controls, display chips and text. Vorlesungskreisel: Hängend, Ausbalanciert (preset + automatic push), Kopflastig, Frei.
- Always noir, German, formal "Sie". Fonts are bundled (`assets/fonts`, woff2 from Fontsource, OFL): no external
  fonts or CDNs (GDPR). Bebas Neue has one weight, so headings are weight 400 (no faux bold).

**The simulation block** (Carlo, 2026-11-20: the first panel looked "all over the place"): one bordered block of
scenario tabs on top of the stage, a toolbar under it, a side panel beside it (below it on narrow screens).
- Sharp corners everywhere; every button, tab and chip is `--control` high (2.25 rem). No underlined links: navigation
  is small caps with a red bar growing in on hover; buttons are bordered boxes.
- **Readouts on the stage** as a HUD (top left), not in the panel: they belong to what is seen.
- **Toolbar**: pause/play and restart as icon buttons, Stoß as the one red primary button, **Tempo as a slider**
  (0.05–1 × real time; Carlo: not a Zeitlupe button).
- **Side panel**: *Versuch* (only this scenario's sliders; start mode as a segmented control) and *Anzeige* (display
  chips in the simulation's colours, vectors by symbol (three per row), named ones as many per row as fit at the longest name's width, i.e. one per row in the side panel (2026-11-25: two per row cut off "Himmelsrichtungen"); a master switch greys them out but keeps their state). Each
  scenario lists only the chips that can show something there (no nutation cones while there is torque, no D⃗ and
  precession cone while balanced); the simulation gates the cones by physics anyway.
  Labels and trail have no chips (Carlo): they follow the master switch only. Each label already hides with its vector
  (`VectorLabel`) or cone (ω_P, `PrecessionDisplay`), so labels are coupled to what they label.
- On wide screens the panel is as tall as tabs + stage + toolbar (`contain: size`) and scrolls inside.
- **Fullscreen** takes the whole block (stage, toolbar, panel; the panel hides on narrow screens) via the Fullscreen
  API, Esc returns; without the API (iPhone) a fixed overlay. This replaced the header link to `sim/`, which had no
  way back. The full-window build `<sim>/sim/` still exists and now has a "Zurück" link to its page.
- **Mouse wheel**: over the canvas it scrolls the page until the simulation is clicked; then it zooms until the pointer
  leaves the stage (always in fullscreen). A hint says so. Done in the page (`sim.js`, a capture listener on window
  that keeps the event from Unity), no change in Unity.
- **Text** spans the page width in two columns (h2 across both), instead of one narrow column beside empty space.
  The columns are fixed, not flowed (Carlo, 2026-11-28; `.split` in `noir.css`): **general things left, practical
  ones right**. In a scenario's text the explanation left, the "Probieren Sie" note right (`scenarioText()` in
  `sim.js` splits the HTML by `.note`); in the section below it the apparatus left, Zeitraffer / Bedienung right
  (`split-left` / `split-right` in the page's HTML). One column on narrow screens, left before right.
  All running text is justified (Blocksatz, Carlo) with the browser's German hyphenation (`lang="de"`). The lead
  under the title ends at the line between simulation and panel; on narrow screens it takes the full width.
- Numbers in German notation (decimal comma). Vectors in the page text are bold italic, without arrows (Carlo: the CSS
  arrows didn't look like TeX).
- Texts are short (Carlo, 2026-11-23): what to look at and one thing to try; no apparatus numbers (masses, the
  balancing weight, rpm limits) – those are here, in section 3.
- **Start page** (Carlo, 2026-11-25): the experiments as one bordered, numbered list, a thin row each (number,
  thumbnail, tag + title, description, arrow), not cards side by side: more experiments will follow. Numbered in the
  order of the lecture (Vorlesungsplan Experimentalphysik 1: Bewegte Bezugssysteme before Starre Körper, so Foucault
  01, Kreisel 02), not by topic; topic subheadings once there are more than ~6–8. Hover as on the navigation: a red
  bar grows in on the left, the number turns red.
- **Thumbnails** `assets/thumbs/<name>.svg`, 4:3: greyscale line drawings of the apparatus in its spot pool (written
  by hand/script, no build step). They may be replaced by a greyscale still from the simulation later; keep 4:3.
- **No cross-links between simulation pages** (Carlo, 2026-11-25): the forced "Weitere Versuche" links don't scale;
  the way to another experiment is the overview (header and footer).
- Open: English as the main language with a header toggle was asked for and then put on hold (2026-11-20) – the
  simulation itself stays German (D for the torque) in any case.
- **Sound** (the Stirling-Motor's, the first; roadmap §5): off by default, a speaker button at the end of the toolbar,
  `soundButton()` in `sim.js` (keeps the viewer's choice in `localStorage`, every access in try/catch, works without
  it). A later simulation with sound uses the same builder and a `SetSound` command.


## 7 Build and deploy

- `SimBuild` builds a simulation's profile straight into its site folder (`../gyroscope/sim`, `../foucault/sim`,
  `../stirling/sim`, `../combustion/sim`); the folder name gives
  the file names the page loads (`sim.loader.js`, `sim.data.unityweb`, …). Profile *Web - Gyroscope - Release*:
  derived from the precession original's Pages profile (gzip **with decompression fallback**, because GitHub Pages
  sends no `Content-Encoding`), scene list = the gyroscope scene only, template Noir.
- The builds are committed (Pages can't run Unity); the workflow publishes on a `site-v*` tag only, so half-finished
  work on master never goes live, and it uploads only the site (start page, `assets/`, simulation folders), never
  `unity-simulations/`.


## 8 Adding a simulation

1. `unity-simulations/Assets/<Name>/`: scene (start from a copy of the gyroscope scene for camera, lights, volume, snow, floor),
   scripts, a bridge MonoBehaviour on a `WebBridge` object posting through `SimPostToPage`, an editor setup script
   with rerunnable menu steps. Materials from `NoirEditor.LectureMaterials()`; the light designed for the apparatus'
   shape (section 4).
2. Build profile *Web - <Name> - Release* (duplicate the gyroscope's, change the scene list) and a menu item in
   `SimBuild` with output `../<name>/sim`.
3. Site folder `<name>/` with `index.html` + `<name>.js` (use `assets/sim.js`), a row in the start page's list at
   its place in the lecture (renumber the rows after it) and a thumbnail `assets/thumbs/<name>.svg` (section 6).
4. Keep the physics in a plain C# assembly without engine references and test it with `dotnet` (precession repo,
   design notes §6).


## 9 Pitfalls

- **Menu steps in Play mode**: material assets save, the scene doesn't, and the change is lost on exit. The setup
  steps refuse to run in Play mode.
- Renamed C# classes keep their scene references only if the `.cs.meta` (GUID) stays and the file name matches the
  class; renamed serialized fields need `[FormerlySerializedAs]` (the controller's `rig` was `lectureRig`).
- Batch mode needs the editor closed for that project (lock file).
- The TMP font assets get re-serialized by TextMeshPro now and then; don't commit those changes by accident.
- **Static TextMeshPro objects: position a plain parent, not the text.** A setup script that set `localPosition` on a
  TMP text (a RectTransform) under a plain Transform kept only z when the scene was saved: the Foucault's O and W ended
  up in the platform's centre in the build, while the editor still showed them right. Labels moved at runtime
  (`VectorLabel`) aren't affected.
- Precession repo pitfalls (shadowing, struct copies, prefabs, pink shaders from Editor folders, build profiles
  override Player settings, Strip Engine Code) apply here too: its `design_notes.md`, section 6.


## 10 Open items

- Carlo's disk picture (`DiskArt.png`); real masses and sizes of the lecture apparatus, if anyone measures them.
- Touch orbit (one finger) and pinch zoom (two) are in `OrbitCamera` (Shared) since 2026-11-20; they need a rebuild
  and a test on a real phone/tablet. The precession repo's copy of `OrbitCamera` doesn't have them.
- Page language: English + German toggle on hold (section 6).
- **The disk is too bright** (Carlo, 2026-11-23): seen from above, the top of the disk is a white blob in the bloom,
  its picture and edge lost. Likely the white placeholder art (bars, moon) fully lit by the spot and then pushed over
  the bloom threshold. To look at, in this order: the art's brightness (the final `DiskArt.png` may already fix it),
  the disk material (base colour / smoothness, so it stays below the bloom threshold), then the spot's intensity on the
  disk. A scene change: through the setup menu steps, then rebuild. Not started.
- **Foucault-Pendel** (section 11): written 2026-11-24, not yet run in the editor. Carlo: open
  `Assets/Foucault/FoucaultScene.unity`, *Foucault → Set up everything*, play (WebBridge → ⋮ → *Apply test preset*:
  pole, star view, 1000×), run the tests, then *Foucault → Build web version* and look at the page. Everything visual
  (light, materials, sizes, label offsets, fan and trace brightness) is a first guess to tune on screenshots.
- **Foucault look, fifth round** (Carlo, 2026-11-25: the fourth was better but low in contrast, uniformly dark grey,
  and the snow filled close views like a starfield; the Kreisel, "Sin City", is the reference). The light rethought
  (section 11, *Light*) and the materials made the Kreisel's (section 4). Needs *Foucault → Set up everything*, a
  rebuild and screenshots; also a look at the Kreisel (*Gyroscope → Set up everything* is not needed: its scene
  refers to the moved materials by GUID). To tune: the shaft's intensity (`ShaftMaterial(0.025f)`), the spot's (380), the snow's rates (100 + 50 /s), glow (0.12) and `flakeScale` (1.6). **Done** (Carlo, 2026-11-25: approved, "as the thumbnail"). **Dropped: a light that follows the swing plane** (a band of light along the plane, turning with it; following the bob was ruled out first: it strobes from 20× on and lights what moves, not the reference that turns). Why: it shows the plane a second time (trace, plane helper); it is a helper that can't be switched off, against "all switches off = the bare experiment" (section 5), and gating it would change the light when helpers are toggled; and it breaks the composition of concentric circles under one vertical beam. Worth reconsidering only for a lecture mode where helpers are part of the show.
- The precession repo's design notes still describe the lab/module side; keep any physics fix in mind for both copies.
- **Stirling-Motor** (section 12): written 2026-11-28 from `roadmap_plans/stirling_plan.md`; run, tuned in three rounds
  of screenshots and built by Carlo on 2026-11-29 (still open: sound and the settle hitch checked in a browser). The
  original instructions, kept for a rebuild: Carlo: open `Assets/Stirling/StirlingScene.unity` (new, a file copy of the Kreisel's scene), *Stirling → Set
  up everything*, play (WebBridge → ⋮ on `StirlingBridge` → *Apply test preset*: running, Vier Takte, 0.1×, gas, ideal
  cycle and energy arrows; ⋮ on `StirlingController` → *Anwerfen*), run the tests, then *Stirling → Build web version*
  (raise the version in *Web - Stirling - Release* first) and look at the page. The plan wanted the look first
  (milestone 1, screenshots before the physics): everything visual is a first guess, expect rounds as with Foucault.
  To look at first: the glass (`StirlingGlass`: alpha 0.05, smoothness 0.95; plastic-looking or invisible are the two
  failure modes), the coil's glow and light (`CoilGlow`: emission 2, max 2.5, reference 1100 K, light 0.06), the motes'
  brightness and tint (`GasMotes`: 0.1), the key light (7.5, 30°), the oscilloscope's phosphor (trace 0.9, spot 3) and its
  readability in the start view, the flywheel blur, the frost. Not checked: `AudioClip.Create` on Web, the
  settle hitch on a running start in the browser (120 s simulated at 1 ms ≈ 120 k steps), the page in a browser (only
  `node --check`). **Round 2** (Carlo's first screenshots, 2026-11-28): coil glow and its light far down, motes faint,
  energy arrows smaller and all on the right, the pressure line down beside the frame instead of an arc in front of
  the cylinder, the heater leads lower; Tempo as an Inspector slider. Needs *Stirling → Set up everything* again (the
  values are on the scene's components) and new screenshots.


- **Verbrennungsmotor** (section 13): written 2026-11-29 from `roadmap_plans/combustion_plan.md`, not yet run in the
  editor. The physics is tested (`dotnet test`, 26 tests); the Unity scripts and the setup compile against the
  editor's assemblies (checked outside the project), but nothing has been seen yet. Carlo: open
  `Assets/Combustion/CombustionScene.unity` (new, a file copy of the Stirling's scene), *Combustion → Set up
  everything*, play (WebBridge → ⋮ on `CombustionBridge` → *Apply test preset*: petrol, idling, Viertakt, 0.02×, the
  charge), run the tests, then *Combustion → Build web version* and look at the page. **Before the next `site-v*` tag**
  the build must be committed: the workflow refuses a simulation folder without `sim/Build/sim.loader.js`, and the
  start page already lists row 04. Everything visual is a first guess, expect rounds as with the Stirling. To look at
  first: the flame (`CombustionFlame`: front alpha 0.22, the material × 3; the soot 0.16; the light 0.05 petrol /
  0.35 diesel), whether the blue front reads at all through the glass, the spray, the valve train's proportions and
  the gear mesh (`NoirBuild.Prism`, never rendered yet: check the faces' winding), the motes (0.1), the key light
  (9, 28°) against the taller engine, the flywheel (Ø 36 cm) behind the glass, the oscilloscope's ranges in both
  scales, the start view (1.3 m), the cables' routes. Not checked: sound, the frame rate on the Web at 1× (≈ 48 k
  steps per simulated second at 2000 rpm, 1.1 µs each in .NET), the page in a browser (only `node --check`).
  **Round 1** (Carlo's first screenshots from the editor, 2026-11-29: it builds and runs; valve train, gears, strokes on
  the scope, dials and the blue flame are there): the scope showed only its spot (the trace faded over 3 s of real time,
  an idling cycle at 0.02× takes 7 s: the fade now stretches to 2.5 cycles' real duration); the flame a clump of
  saturated blue dots (now 2600 particles of 1.8 mm at alpha 0.07, a paler blue); fuel line and ignition lead arced
  through the air (now down the head, over the deck, down a column, along the floor); the deck plate read as a light
  grey table (black now), the pipes' bends, the flywheel's rim face and the load cell bloomed (cast iron, black).
  Needs *Combustion → Set up everything* again and new screenshots.

## 11 The Foucault-Pendel: apparatus, physics, display (2026-11-24)

Built from `foucault_plan.md` (local note) after Carlo's answers to its open questions on 2026-11-24: no real pendulum
in Göttingen is known, so it is **estimated** (15 m, 25 kg steel bob of 26 cm, the Kreisel's grey metals, φ = 51.5° N); star-fixed view **only
at the poles** (option a); **true physics with a Zeitraffer** up to 2000×, no exaggerated Earth rotation; **ring of
pins** yes; **no Ellipse tab** (Airy precession stays in the tests only).

| Decision | Why |
|---|---|
| Physics: spherical pendulum in Cartesian East-North-Up, tension as constraint force, RK4 with a fixed 0.02 s step, then projected back onto \|r\| = L (`FoucaultModel`) | Spherical coordinates are singular at the bottom, which the bob passes every swing; the full nonlinear equations keep Airy precession. |
| Zeitraffer is the controller's own factor: each frame integrates `Time.deltaTime × factor` in fixed steps, at most 6000 per frame (`Lagging` beyond) | Unity's time scale is capped at 100 and would scale `fixedDeltaTime`. Pause still goes through `SimulationTime` (time scale 0). ≈ 13 M steps/s in .NET; 2000× needs 0.1 M. |
| Swing plane **measured**, not assumed: from the tensor ω₀² p pᵀ + v vᵀ of the horizontal motion (`SwingEllipse`), unwrapped every frame | It gives the plane at every instant, exact for a flat swing; the HUD's "Gedreht" and the plane helper show what the pendulum really does. The HUD's rate is the formula −15.04 °/h · sin φ. |
| **Fan** instead of the bob from 20× to 100× (`FanDisplay`): an additive sector from the suspension to the bob's arc, glowing at the arc; the bob hides at half | Above ~50× the bob swings several times per frame and only flickers. |
| **Trace** as chords between turning points (`TraceDisplay`), a new one only after the plane has turned 1.5° and from the other end of the swing (`traceSpacingDeg`); 120 kept = half a turn, a full star, older ones fade. With the bob hidden in the fan, the live piece is the newest whole swing | The Coriolis ellipse is far below a millimetre (b/a ≈ Ω sin φ / ω₀ ~ 10⁻⁴), so chords are exact. One per half swing (Carlo's screenshots, 2026-11-24) turned only ~0.02° apart and merged into a solid white wedge; spaced chords miss the centre by ≤ 1.6 cm, about the line width. |
| **Hall** = the Earth-fixed root (floor, platform, pins, trace, pendulum, helpers). Star view: the Hall turns at Ω sin φ beneath a fixed camera; switching back freezes it | The pendulum is its child, so in the star view its plane stands still without extra physics. A true inertial view elsewhere would tilt the hall around the Earth's axis (Carlo: poles only). |
| **Pins**: 48 on a ring 6 cm inside the stylus' reach, offset half a spacing from the starting plane; a pin falls when the stylus' path in one step comes within 1.5 cm (`PinRing`); the fall is drawn in real time | None falls on the first swing; in Göttingen the first one after ~15 min, all 48 after half a turn (~15 h); none at the equator. |
| **Light: an oculus** straight above the axis, 13 m up: a hard spot (16.6°, inner 14.5°) whose pool ends at 1.9 m, just beyond the swing at the slider's end; a subtle additive cone makes the shaft visible (`LightShaft` mesh, shader `Noir/LightShaft` in Shared: brightness ∝ \|n·v\| per face, i.e. the path length through the beam, so it fades at its silhouette; and upwards as v⁵). As a URP Unlit cone it read as a solid, hard-edged column. Snow through the hall (radius 4.5 m, 6 m high), flakes with a faint glow of their own (`FoucaultSnowflake`, emission 0.12) so they show dimly in the dark and light up in the shaft; uniform transform scale (a non-uniform one stretched the flakes), flakes 1.6 × the Kreisel's startSize (at its world size they were invisible at 7.5 m, at 3.3 × too big). Spot 380 (half the Kreisel's illuminance: darker, like the start page's thumbnail), ambient 0.015 (Kreisel 0.09). Platform `LectureBlack` (shared, 12/12/12, matte) so only what lies on it catches the light, as in the thumbnail (with the floor's grey the pool read as a grey disk); floor unlit black (`FoucaultVoid`): it is never in the light, and lit it mirrored the studio cubemap at grazing angles as a grey plane with a horizon | The Kreisel's soft side spot, even dimmed and narrowed, left the flat platform a large mid-grey area. Now the pool is a lit circle in black, the degree ring and letters glow outside it, the bob has a white cap and its shadow lies on the swing plane. On the axis, it is the same in the star view. |
| Ω (white, as ω on the Kreisel) on the pendulum's axis 2 m up, fixed length, with its parts Ω sin φ and Ω cos φ (light grey, no glow); Coriolis force (red, as D) at the bob, 150 m/N. Labels without the black halo (`FoucaultLabel.mat`) | Ω is the same everywhere; the vertical part is the teaching point. The force is a few mN. Labels have a fixed world size: beside the platform the orbiting camera came close and they grew huge. Closer than 6 m they shrink (`VectorLabel.nearDistance`, 2026-11-25): zoomed in at the bob, F_C still filled the view. The parts of Ω are labelled beside their middles, on the side away from Ω (`along`, `awayFrom`): at their tips, next to Ω's, the three overlapped in some views. F_C 0.3 m higher (`lift`): seen end-on its label sat on the bob. The halo is invisible on the Kreisel's black stage but showed as a dark border over the lit platform. |

Physics notes (tests in `Assets/Foucault/Tests/EditMode`, also run with `dotnet test`, see below):
- The plane turns at 0.9976 · Ω sin φ for 1.2 m amplitude: the 0.24 % is the expected finite-amplitude (Airy) part of
  the Coriolis ellipse, (3/8)(a/L)². Zero at the equator, opposite sense in the south.
- Airy: L = 10 m, a = 1 m, b = 1 cm gives 7.67 °/h (formula 7.66 °/h) – the plan's estimate holds.
- Without Ω the period matches the exact pendulum 4K(k)/ω₀ to 10⁻⁶; the Jacobi constant drifts < 10⁻⁶ of the swing
  energy in an hour.
- Pins: the stylus reaches every pin below its head for amplitudes 0.8–1.6 m (pins 11 cm; the stylus tip is 4.5 cm
  above the platform at rest and rises by r²/2L). Larger amplitudes would need taller pins.

Running the physics tests outside Unity: a scratch project with `Microsoft.NET.Test.Sdk`, `NUnit` 3.14,
`NUnit3TestAdapter`, `TargetFramework net10.0`, `EnableDefaultCompileItems false` and
`<Compile Include="…/Assets/Shared/Physics/*.cs; …/Assets/Foucault/Physics/*.cs; …/Assets/Foucault/Tests/EditMode/*.cs" />`
(likewise for Gyroscope), then `dotnet test`.

Scene: `FoucaultScene.unity` started as a file copy of the Kreisel's scene (own GUID), and the build profile
*Web - Foucault - Release* as a text copy of the Kreisel's (scene list, product name "Foucault-Pendel", new
productGUID). Everything else comes from the menu steps (*Foucault → 1 Build hall* removes the Kreisel's objects).

The page (`foucault/`): tabs Göttingen, Pol, Äquator, Südhalbkugel (presets of the latitude slider); panel *Versuch*
(Breitengrad, Auslenkung, Bezugssystem [Erde | Sterne], Sterne disabled away from the poles) and *Anzeige* (chips Ω,
F_C, Schwingungsebene, Himmelsrichtungen); toolbar pause, "Neu loslassen", Zeitraffer slider in 1-2-5 steps; HUD
Breitengrad, Drehung (°/h with sense), Volle Drehung, Zeit, Gedreht, Stifte.


## 12 The Stirling-Motor: apparatus, physics, display (2026-11-28)

Built from `roadmap_plans/stirling_plan.md` (local note, final after Carlo's answers of 2026-11-28): **the lecture's
glass hot-air engine**, a beta engine with displacer and working piston in one vertical glass cylinder, built for the
camera ("the most impressive / best experience"); the pV loop on an **oscilloscope in the scene**, not on the page;
**Kältemaschine and Wärmepumpe as two tabs**; gas motes **coloured by temperature**; dimensions **estimated** (the page
says so); thumbnail **greyscale**.

Apparatus (`StirlingGeometry`, all heights from it, so the scene and the physics agree): bore 60 mm, displacer stroke
40 mm, piston stroke 30 mm (85 cm³ swept), 90° phase, slider cranks (rods 60 and 110 mm), 1.5 mm closest gap between
displacer and piston, a 12 mm coil space above the displacer; dead volumes 34 cm³ hot, 15 cm³ gap, 10 cm³ cold, total
volume 146–231 cm³, overlap G = 25.9 mm (a gamma engine would need 35). The engine is 45 cm tall; the crankshaft runs
along z, the flywheel (Ø 25 cm, 6 spokes) behind it, the Prony brake in front, the motor behind on the right, the
oscilloscope on the left, turned to the start view.

| Decision | Why |
|---|---|
| **Schmidt's isothermal model** with three spaces (hot = head temperature, cold = cooling jacket, the gap at the log mean), uniform pressure, plus losses: regenerator ε = 0.8 ((1 − ε) c_v m ΔT per turn), heat leak 0.04 W/K, friction 0.012 N m + 0.006 N m s · ω (`StirlingModel`) | Closed form, an exact first law, the real engine's rounded loop; without losses it gives Carnot (tested), so the losses make it real. Adiabatic spaces (Urieli) were not needed: η ≈ 18 % against Carnot ≈ 35 % at 200 W. |
| **Thermal states**: coil (0.4 J/K), head (60 J/K, 0.45 W/K to the hall), cold end (400 J/K, 6 W/K to the water) | The engine warms up, slows when loaded, the head cools below 0 °C as a refrigerator; the coil's glow follows its temperature (`CoilGlow`: blackbody colour, Planck at 580 nm compressed by ^0.4): it dims when the engine draws heat. At rest at 200 W the head is ≈ 420 °C and the coil ≈ 990 °C; running ≈ 190 °C and ≈ 760 °C. |
| One state vector with the **energy integrals inside**, RK4, 0.25 ms; turns closed at every 2π, interpolated within the step | W = Q_H + Q_C holds per turn to round-off; the per-turn values (HUD, energy arrows) are exact for the turn. ≈ 0.5 µs per step in .NET. |
| **Driven tabs: the motor sets the speed** (first order, 0.6 s), its torque is what it takes | Stiff controller without a stiff equation. Forward (the engine sense) the head cools: −9 °C at 300 rpm, 0 °C after ≈ 90 s; backward it warms to ≈ 54 °C. Which is which came out of the model and matches the lecture. |
| **Tempo 0.05 … 20×**, the controller's own factor (as Foucault's Zeitraffer), Unity's time scale stays 1 | Slow motion to see which piston leads, faster for the thermal tabs (the head's time constant is minutes, as in the hall): those start at 10×. In the editor the same Tempo is a slider on `StirlingController` (log10: −1.3 … 1.3, so slow motion gets half of it; Carlo, 2026-11-28). |
| Presets start **warm** (the head's still temperature) and, where the engine should run at once (Vier Takte, Mit Last), **settled**: 120 s simulated at 1 ms before the first frame | No minute of waiting; the Motor tab starts at rest for the flick (Anwerfen adds 30 rad/s). |
| **Gas motes** (`GasMotes`, 900 of 1.8 mm at brightness 0.1, a particle system that only draws; first 1400 at 0.55 read as a solid white fill): in each space as many as its share of the mass (∝ V/T), spread evenly, carried with the space; the gap is a plug flow, so motes come out at the end where the gas leaves; jitter ∝ √T; tint from grey-white to the coil's hue with T | Density and temperature at a glance, honest as a picture (the page says: not molecules). |
| **Oscilloscope** (`Oscilloscope`): XY, V fixed between the engine's extremes, p auto-ranged slowly; a phosphor trace sampled every 1° from the integration, fading over 1.3 turns and 3 s real time; white-grey, the spot blooms; the ideal cycle dashed; the phase named in Vier Takte | Plots in the scene (roadmap §5). Fading by turns keeps the loop closed in slow motion. The ideal cycle (two isotherms, two isochores, same gas, same V_min/V_max) widens the range: the real loop then sits small inside it, which is the point. |
| **Flywheel**: a blurred disc (radial alpha = the spokes' cover) takes over from 0.12 to 0.45 of the spoke spacing per frame, spokes hidden at half; **Stroboskop** helper flashing 0.15 rev/s slower than the shaft (from 90 rpm), the parts and the motes show the last flash | Both from the plan's open question: blur for the bare view, the strobe as lecture practice. The oscilloscope stays live. |
| **The parts turn at most 36° per frame** (`StirlingController.maxDegreesPerFrame`, at the smoothed frame rate): faster, the shown crank angle advances by that only, always in the true sense; slower, it shows the true pose again and catches the lost phase up gradually. The flywheel's blur follows the true motion; the page adds "Bild verlangsamt" to the rpm (Carlo, 2026-11-28) | At idle (570 rpm) and 60 fps the crank turned 57° per frame, at 30 fps 115°, and at 10× Tempo 300° per frame, which looks like 60° backwards: pistons and conrods jumped or seemed to run in reverse. A concession of the picture like the Foucault fan; physics, oscilloscope, sound and readouts stay true. The motes follow the parts. |
| **Temperature as instruments** (Carlo, 2026-11-28: the two reservoirs' temperatures came too short): a twin dial thermometer at the front right (`Thermometer`; Kopf −50 … 500 °C with a long tick at 0 °C, Kühlung 0 … 100 °C, damped needles, the exact value in each dial's gap), thermocouple leads from clips at the back right of cap and jacket, straight down behind the cylinder and over the base plate to sockets on the instrument's back (2026-11-29: from posts on top they swung through the air across Q_C), the instrument 1.35 × its first size; the oscilloscope's isotherms named "T_H = … °C" (upper, hotter) and "T_C = … °C" (lower) with the ideal cycle | Instruments like the oscilloscope: visible with all helpers off, no new colour. No chrome on small parts facing the camera (knobs, sockets, posts bloomed into white dots in close views; the scope's knobs and inputs and the pressure line are dark steel since 2026-11-29). Named by role on the scope, so in the Kältemaschine the head is T_C, as it should be for a refrigerator; by place on the thermometers. The texts now say the displacer does no work and that the gas, as in the ideal cycle, has its space's temperature (warm because it is moved to the head, not because it is compressed). Considered next, after screenshots: a "Temperatur" chip tinting head, jacket and gas (warm hue above room temperature, white towards frost, no blue), and the regenerator gap as a band warm at the top. |
| **Energy arrows** (`EnergyFlow`): Q_H at the head (the coil's warm hue), Q_C at the jacket (light grey), W towards the flywheel (white), flat, additive, widths 0.15 mm/W, all on the right (away from the scope and the pressure line), into the gas = the tip at the apparatus; first 0.35 mm/W with larger labels, which competed with the engine | The first law as a Sankey picture; W is visibly the thin one. |
| **Frost** (`Frost`): an alpha-clipped noise shell round the hot end and a disc on the cap, growing below 0 °C (∝ how far below), melting above | The Kältemaschine's picture. |
| **Glass**: URP Lit, transparent, premultiplied (specular and reflections at full strength), base alpha 0.05; the water dark, alpha 0.6 | No refraction; a thin glass that only shows its highlights and Fresnel rim. The highest risk of the scene. |
| **Sound** (`StirlingSound`), off by default: clips synthesised at the start with `AudioClip.Create` (knock at the piston's bottom dead centre, hiss ∝ speed, heater hum, motor whine) | Unity Web has no `OnAudioFilterRead`. Everything follows the motion as seen (slow motion: slow knocks). |
| Light: the Kreisel's soft side spot from the front right (7.5, 30°/12°, ≈ 0.6 × its illuminance), rim light 1.6, ambient 0.06, the coil's point light (0.06, range 0.12 m, no shadows); the coil's emission 2 at 1100 K, at most 2.5 (first 3.5 / 8 / 0.35: the whole head and the jacket glowed orange) | A compact vertical apparatus like the Kreisel; dimmer, the coil is the star. |

Physics notes (tests in `Assets/Stirling/Tests/EditMode`, also with `dotnet test` as in section 11):
- Pressure and work per turn match Schmidt's closed form to 10⁻⁹ (sinusoidal motion: rods 0); without losses W/Q_e is
  Carnot's to 10⁻⁹.
- Per turn W = Q_H + Q_C to round-off; the shaft's balance W = friction + brake + Δ(½Iω²) and the energy of head and
  cold end (electric = Q_H + losses + stored) hold to the step's accuracy.
- At 200 W: idle ≈ 570 rpm, 2.3 J per turn, 22 W indicated. Brake power peaks at ≈ 0.3–0.45 N m (≈ 11 W), above ≈ 0.7
  N m it stalls (the page says so; the controller calls it stalled after 1.5 s below 15 rpm with the brake loaded).
- Warm, at the piston's dead point, without a push: it stays (it may rock into the nearest equilibrium).

Scene: `StirlingScene.unity` started as a file copy of the Kreisel's scene (own GUID), the build profile *Web -
Stirling - Release* as a text copy of the Foucault's (scene list, product name "Stirling-Motor", new productGUID,
version 1.0.0). Everything else comes from the menu steps (*Stirling → 1 Build engine* removes the Kreisel's objects).
Own materials only for glass, water, coil, screen, graticule, phosphor, motes, energy arrows, blur, frost, label.

The page (`stirling/`): tabs Motor, Vier Takte, Mit Last, Kältemaschine, Wärmepumpe; panel *Versuch* (Heizleistung,
Last, Motordrehzahl, as the tab needs) and *Anzeige* (chips Gas, Idealer Prozess, Energiefluss, Stroboskop); toolbar
pause, Neustart, Anwerfen (engine tabs), Tempo slider in 1-2-5 steps, sound; a stage button (and a double-click) for
the oscilloscope's close view; HUD Drehzahl, Kopf, Kühlung, Arbeit pro Umlauf, Leistung (and at the brake), Wirkungsgrad
with Carnot's; driven: Motorleistung, Kälte-/Heizleistung, Leistungszahl with Carnot's.


## 13 The Verbrennungsmotor: apparatus, physics, display (2026-11-29)

Built from `roadmap_plans/combustion_plan.md` (local note) after Carlo's decisions of 2026-11-29: **one entry with a
Benzin / Diesel switch** on one engine; a **glass cylinder** (an optical research engine; the page says so:
"educational purposes, so we have this freedom"); the physics Claude's choice, **a one-zone, crank-angle-resolved
model**; the **Otto flame faint blue-violet as it really is** (the one exception to "no blue"). Dimensions estimated.

Apparatus (`CombustionGeometry`, all heights from it): bore 80 mm, stroke 88 mm (442 cm³), rod 145 mm, crankshaft
0.20 m above the floor; the head with the glass (and the valve train on it) is raised or lowered with ε (6–22, built
at 10; 13 mm between the extremes), as on the variable-compression test engines. Two valves on the z axis (intake Ø 32
behind, exhaust Ø 28 in front; 8.5 / 8 mm lift; IVO 12° before TDC, IVC 48° after BDC, EVO 50° before BDC, EVC 15° after
TDC), opened by rockers (ratio 1.15) and push rods from a camshaft at half speed on the left, timing gears 20/40 in
front; spark plug on the left, injector in the middle; intake (with the throttle, its lever and a quadrant) and
exhaust to the right; flywheel Ø 36 cm behind (0.3 kg m²); the dynamometer behind on the right by a belt; the
oscilloscope on the left, the twin thermometer (Abgas 0–1000 °C, Kopf 0–250 °C) in front on the right.

| Decision | Why |
|---|---|
| **One zone, crank-angle-resolved** (`CombustionModel`): the gas in the cylinder one mixture (air with the petrol vapour counted as air, and stoichiometric products), mass, internal energy, unburnt fuel and products as states; c_p linear in T for each (`CombustionGas`, no dissociation); first law with the valve flows | The standard "0D" engine model: true enough for the loops, the efficiencies, the pumping loop and the limits without being a combustion simulation. κ falls with temperature, which is what keeps the real loop below the air-standard one. |
| **Gas exchange**: compressible orifice flow through the valves (C_d 0.65, curtain area up to the port), linear near equal pressures (the √ there made RK4 chatter); a 0.6 L plenum behind a throttle; **port buffers**: what the cylinder pushes into a port flows back first | So the pumping loop, the throttling and the residual gas come out of it. The plenum was 1.5 L first: the idle governor surged with its lag. |
| **Throttle characteristic** (load → open area, log-linear between knots, an electronic throttle) | The flow through a butterfly saturates from ≈ 20° on; with a physical flap angle most of the slider did nothing. Now the IMEP grows about linearly with the load at 2000 rpm (1.1 … 11.7 bar). The drawn flap shows the true angle, acos(1 − area share). |
| **Petrol**: spark at 25° before TDC (MBT for the 60° Wiebe burn, a = 5, m = 2, longer with residual gas); **knock** when the Livengood–Wu integral of Douaud–Eyzat's delay (RON 95, × 4 calibration) over the unburnt end gas (isentropic from the spark) reaches 1 before 95 % is burnt; then the rest burns in 4° | Knock is marked, not computed chemistry (the plan): the HUD, the flash in the end gas, the ping. The calibration puts the full-load limit at 2000 rpm between ε = 10 and 10.25, so the usual ε = 10 sits just below it; retarding the spark lifts it (ε = 13 runs clean at 15°, at the cost of efficiency). |
| **Knock on the pressure trace**: the measured pressure gets the chamber's ringing added, f = 1.84 c/(πB) ≈ 6–7 kHz, amplitude 0.5 × the unburnt share × p, decaying in 0.8 ms; the scope samples every step while it rings | The end gas ignites late in the burn, so the one-zone pressure rises by only ≈ 2 %; real knock shows as this ringing. An estimate, said on the page ("gezeigt, nicht berechnet"). |
| **Diesel**: injection from 8° before TDC at 12 g/s (sin² rate), up to 24 mg (λ ≈ 1.35); **ignition delay by a Livengood–Wu integral of Wolfer's correlation** τ = 0.44 ms · p^−1.19 · exp(4650 K/T); no ignition by 90° after TDC = misfire; then a double Wiebe: 60 % of the fuel injected by then burns premixed in ≈ 0.4 ms, the rest diffusion-controlled until 40° after the end of injection | The plan named Hardenberg–Hase, but its delay hardly depends on temperature (an apparent activation of ≈ 1000 K): the diesel ignited at any ε. Wolfer's Arrhenius term gives the ignition limit: at 2000 rpm, full load, between ε = 14 and 14.5. With the premixed share 0.6 the peak sits ≈ 9° after TDC, the top broad: the "plateau" against Otto's peak. |
| **Wall heat by Hohenberg** against one wall temperature (head, piston, liner), which warms with a capacity of 2250 J/K and loses 25 W/K to the hall (fins) | ≈ 18–19 % of the fuel's energy at full load, ≈ 25 % at part load; the head ≈ 175 °C at full load (Kopf dial). Presets settle with the wall's warm-up hurried × 100. |
| **The shaft**: flywheel 0.3 kg m², friction as an FMEP (0.25 bar + 0.5 % of the peak pressure + piston-speed terms, Chen–Flynn-like); **an electric dynamometer (Pendelmaschine)** for the load: on the bench it holds the speed (first order, 0.3 s; it brakes, and drives the engine without fuel), free it is the starter (120 N m at the crank, 350 rpm, an overrunning clutch) | The plan left brake vs. starter open: one machine does all three, as on real test benches, and gives the **motored loop** for free (Abstellen on the bench). The 60 N m starter of the first try could not crank the diesel through its compression (≈ 240 J to TDC at ε = 18). |
| **Free running: an idle governor** (850 rpm) sets the throttle or the fuel from the mean speed (two first-order filters of 0.15 s, PI with derivative action 0.3 s) | With the instantaneous speed the diesel fuelled every other cycle (its ripple of ±5 % hits the sampling at the start of injection); without the derivative the petrol engine surged with the plenum's lag. Starts in ≈ 0.6 s, settles in ≈ 5 s. |
| **RK4 in time, the step ≤ 0.1 ms and ≤ 0.25° crank angle** (`NextStep`); events (spark, start of injection, ignition, knock, valve closing) between steps; cycles closed at every 720° (interpolated), with the energy integrals in the state | Halving the step changes the efficiency by < 0.002 (tested). The energy balance per cycle holds to round-off. ≈ 48 k steps per simulated second at 2000 rpm, 1.1 µs each in .NET; the teaching tabs run at 0.005–0.1×. |
| **Air-standard cycles** (`CombustionIdealCycle`): κ = 1.4, the same ε, mass at BDC and heat per cycle; Otto (heat at constant volume) or Diesel (at constant pressure) by the fuel | The helper "Idealer Prozess" and the HUD's "ideal" efficiency. The heat makes the ideal loops' peaks much higher than the real ones (Otto ≈ 125 bar against 58): the real loop sits small inside, which is the point. |
| **Oscilloscope** (`CombustionScope`, the Stirling's): XY over 720°, fading over 1.3 cycles; **two scales, linear and log p – log V** (the plan's "at most one extra mode"); a dim dashed 1 bar line; the stroke named in Viertakt; the ideal cycle's name and η at the top right | Log, not p(θ): only on the log scale does the pumping loop at ≈ 1 bar open up, which the Teillast tab is about; compression and expansion become nearly straight lines. |
| **Flame from a record of the cycle per degree** (`CombustionController.Moment`): the pictures read the angle they show, not the physics' present | Slowed (36° per frame, the Stirling's limit) or strobed, the parts show an angle the physics passed; the flame and the charge must match the piston there. |
| **The Otto front** (`CombustionFlame`): particles on a wrinkled sphere about the plug, cut by liner, piston and head, its radius holding the burnt *volume* share (two-zone rendering: the burnt gas hotter at the same pressure); faint blue-violet, a faint fill behind; the spark 1.5 ms; the knock a white flash in the far end gas | The radius from the k-th nearest of 2000 points spread through the chamber, so the sphere's cut volume needs no formula. Particles, not a shader: no new shader to get wrong on the Web. |
| **The diesel flame**: six spray plumes (75° from the axis) by Hiroyasu's penetration (800 bar, 0.2 mm holes), parcels evaporating in 0.7 ms; the soot flame along them, its luminosity from the fuel burnt (decaying in 1.5 ms), its colour the black body at the burnt gas temperature; the light ∝ the soot | Yellow-orange, the warm accent of roadmap §5; it dies out during expansion as soot burns out. |
| **The charge** (`CombustionCharge`, the Stirling's motes): count ∝ the mass in the cylinder (900 at 0.55 g), entering at the intake valve and streaming into place over 50° crank angle, leaving through the open valve nearest first, colour by temperature (behind the petrol front the burnt gas's) | The throttled engine visibly draws fewer; the residual gas stays. |
| **Instruments planned from the start** (the Stirling's lesson): twin dial `CombustionDial` (the exhaust thermocouple lagging 2 s), the pressure transducer in the head and the crank angle encoder cabled to the scope; cables along the apparatus and the floor | |
| Shared editor code: `NoirBuild` (Assets/Shared/Editor) with the Stirling setup's parts, meshes and materials, plus extruded outlines (gears, cams, crank webs) and helices (valve springs) | The plan suggested moving shared parts to `Assets/Shared` when needed twice. The runtime scripts (scope, dial, blur, views, sound) are adapted copies (`Combustion…`): they read a different controller; the Stirling's setup and scripts were left as they were (uncommitted work there). |

Physics notes (tests in `Assets/Combustion/Tests/EditMode`, also with `dotnet test` as in section 11):
- 2000 rpm, full load: petrol ε = 10: IMEP 11.7 bar, η 40 % (air-standard Otto 60 %), 58 bar at 13° after TDC, 7.7 kW
  at the brake, exhaust ≈ 965 °C; diesel ε = 18: IMEP 10.5 bar, η 45 % (Diesel 59 %), 71 bar at 9°, 6.8 kW, ≈ 670 °C.
- Part load 0.3: petrol η 33 % (plenum 0.55 bar, pumping −27 J against −12 J), diesel 44 % (λ ≈ 4.8). Motored at
  ε = 10: −0.6 bar IMEP, 23 bar peak at TDC, the machine drives with 1.2 kW.
- With an air-standard gas, closed valves, no wall heat and the burn within ±2° of TDC, the model gives
  1 − ε^(1−κ) to 2 × 10⁻³ (tested); the ideal cycles' loop integrals equal η Q.
- Idle (free, governed): 850 ± 10 rpm, ±5 % speed ripple within a cycle (diesel), the petrol plenum ≈ 0.25 bar.

Scene: `CombustionScene.unity` started as a file copy of the Stirling's scene (own GUID), the build profile *Web -
Combustion - Release* as a text copy of the Stirling's (scene list, product name "Verbrennungsmotor", new productGUID,
version 1.0.0). Everything else comes from the menu steps (*Combustion → 1 Build engine* removes the Stirling's
objects). Own materials only for glass, screen, graticule, phosphor, flame, motes, energy arrows, blur, dial, label.

The page (`combustion/`): tabs Viertakt (free, idling, 0.02×, the stroke named), Otto und Diesel (bench 2000 rpm, full
load, 0.05×, the ideal cycle), Verdichtung (ε, and the spark for petrol), Teillast (the load, the log scale, the energy
arrows); *Versuch*: Kraftstoff [Benzin | Diesel] on every tab (it keeps the tab and restarts, ε back to the fuel's
usual), the tab's sliders; *Anzeige*: chips Ladung, Idealer Prozess, Energiefluss, Stroboskop and the oscilloscope's
scale [p – V | log p – log V]; toolbar pause, Neustart, Starten / Abstellen (red primary), Tempo 0.005 … 1, sound; the
stage button for the oscilloscope's close view; HUD per tab (free: Drehzahl, Takt, Druck, Gas, Leistung; bench:
Drehzahl, Verdichtung, Leistung with the brake's, Wirkungsgrad with the ideal's, Spitzendruck; Teillast: Saugrohr with
the flap's angle, Kraftstoff with λ); notices for knock, misfire, no start, standing, lagging.
