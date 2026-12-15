# Design notes — Physikversuche (engine simulations)

What was built and why: the decisions behind the site and its simulations, for anyone (or any Claude session) who
extends it or adds the next simulation. **How to** set up, build and publish is in `README.md`.

Built privately by Carlo von Carnap (who works in Physik und ihre Didaktik, Universität Göttingen) with Claude, from
2026-11-18: not a project of the university or of the group. Claude writes all code and editor scripts (not a single
line is written by hand); Carlo checks in the editor and decides the look.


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
| Simulations | `gyroscope/` (Vorlesungskreisel), `foucault/` (Foucault-Pendel, from 2026-11-24, section 11), `stirling/` (Stirling-Motor, from 2026-11-28, section 12), `combustion/` (Verbrennungsmotor, from 2026-11-29, section 13), `bucket/` (Newtons Eimer, from 2026-12-04, section 14), `motor/` (Elektromotor und Generator, from 2026-12-05, section 15), `galton/` (Galton-Brett, from 2026-12-05, section 16), `dipole/` (Hertzscher Dipol und Lecher-Leitung, from 2026-12-06, section 17), `cradle/` (Kugelstoßpendel, from 2026-12-10, section 18), `ginix/` (GINIX-Experiment, Röntgenholographie, from 2026-12-11, section 19), `cloud-chamber/` (Nebelkammer, from 2026-12-11, section 20), `thin-films/` (Seifenhaut und Newtonsche Ringe, from 2026-12-11, section 21) |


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
  Shaders/                  LightShaft (a visible beam: soft at its silhouette, additive), Line (unlit lines and
                            marks, additive or opaque, optionally drawn on top; Newtons Eimer, 2026-12-04)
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
unity-simulations/Assets/Bucket/        Newtons Eimer: the same parts (section 14)
unity-simulations/Assets/Motor/         Elektromotor und Generator: the same parts (section 15)
unity-simulations/Assets/Galton/        Galton-Brett: the same parts; balls drawn instanced, no GameObject per ball (section 16)
unity-simulations/Assets/Dipole/        Hertzscher Dipol und Lecher-Leitung: the same parts, the field drawn per pixel by its own shader (section 17)
unity-simulations/Assets/Cradle/        Kugelstoßpendel: the same parts; the physics in two time scales with a Zeitlupe of its own (section 18)
unity-simulations/Assets/Ginix/         GINIX-Experiment: the same parts; nothing moves in time, the pictures are computed on change in stepped jobs (section 19)
unity-simulations/Assets/CloudChamber/  Nebelkammer: the same parts; tens of thousands of droplets in one ring-buffer mesh, aged on the GPU (section 20)
unity-simulations/Assets/ThinFilm/      Seifenhaut und Newtonsche Ringe: the same parts; the films' colours computed per pixel from a colour table and Airy's formula (section 21)
unity-simulations/Assets/WebGLTemplates/Noir   loading screen of the full-window version (<sim>/sim/index.html)
assets/                     the site: noir.css (its colours include `--current`, the copper of the Strom dots and
                            the scope's current trace, since 2026-12-05), sim.js, fonts/ (Bebas Neue, Inter; SIL OFL), thumbs/ (start page)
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
| **Vectors drawn from the pivot; L⃗ and ω⃗ lengthened by the rod** (`VectorDisplay.lead`, 0.81 m to the spike; the part beyond it ∝ the vector; a dimmed second pass, depth test Greater, shows the part inside the rod and behind the disk) | All three are taken about the pivot and ω⃗ is the axis through it: only from there does L⃗ stand on the force-free cones' axis and ω⃗ on the line where they touch. Drawn from the spike (until 2026-12-10), L⃗ slid round the Rastpolkegel (Carlo). Purely proportional arrows would end mid-rod (L⃗ 0.36 m at 300 rpm) or be metres long at 1000 rpm. |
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

### Newtons Eimer

Same mechanics, `BucketBridge` (with `SimulationTime`, `BucketViews` on `WebBridge`):

| Command | Value | Effect |
|---|---|---|
| `ApplyPreset` | JSON, complete state `{rpm, running, settled, frame: "lab" \| "bucket", mirror, screenCm, timeScale, paused, show}` (missing keys → defaults of `BucketPreset`) | restart; `settled`: the liquid already turning rigidly at `rpm` (with `running`), else at rest |
| `SetHelpers` | JSON, partial `{flow, ideal, cut, forces, profile, rays, labels}` | live |
| `SetRpm` | number, U/min (0–180) | the motor's set point; the turntable ramps there (3 rad/s²) |
| `SetRunning` | 0–1 | Anlaufen (the motor drives) / Anhalten (it brakes to a stop) |
| `SetFrame` | `"lab"` / `"bucket"` | the room turns about the standing bucket, or stands; back to the lab freezes the room where it is |
| `SetScreenHeight` | number, cm above the liquid's bottom (4–38) | the mirror's screen; kept 4 mm above the surface |
| `SetTimeScale` | number, the Tempo (0.25 … 20) | live; *not* Unity's time scale |
| `SetPaused` | 0–1 | |
| `SetView` | `"start"` / `"top"` | the camera glides to the view from above and back |
| `Restart` | — | the tab's start state again |

Simulation → page: `{source: "bucket", type: "ready" | "state", …}`; state ~10 Hz real time, also paused: `run, time,
running, rpm (the set point), bucketRpm, waterRpmCentre (the float's), waterRpmRim (at 0.9 R), heightDiffMm (rim −
centre), idealDiffMm (the paraboloid's at the bucket's rate, ω²R²/2g), centreDepthMm, focalLengthMm (g/2ω₀² at the
vertex; −1 while the liquid there stands), screenCm, spotMm (the light's rms radius on the screen; −1: none on it),
spotShare, frame, stage ("rest" | "spinup" | "rigid" | "spindown"), displaySlowed, timeScale, actualTimeScale, lagging,
paused`. Rates in U/min, counter-clockwise from above positive.

The tachometer, the float, the rings on the glass and, in the mirror tab, the lamp, the screen and the light on it are
not helpers (they stay with all switches off).

### Elektromotor und Generator

Same mechanics, `MotorBridge` (with `SimulationTime`, `MotorViews`, `MotorSound` on `WebBridge`):

| Command | Value | Effect |
|---|---|---|
| `ApplyPreset` | JSON, complete state `{apparatus: "swing" \| "machine", circuit: "supply" \| "open" \| "short" \| "lamp", rings: "commutator" \| "slip", field: "radial" \| "uniform", switchOn, voltage, current, reversed, flipped, brake, load, drive, driveOn, driveRpm, settle, timeScale, paused, show}` (missing keys → defaults of `MotorPreset`) | restart; `settle`: the machine starts running, settled out of sight (3 s simulated); the camera goes to the start view when the apparatus changes |
| `SetHelpers` | JSON, partial `{current, forces, field, strobe, labels}` | live |
| `SetSwitch` | 0–1 | the supply's output (Einschalten / Ausschalten) |
| `SetVoltage` | number, V (0–12) | the supply for the machine |
| `SetCurrent` | number, A (0–5) | the supply for the swing (a current source) |
| `SetReversed`, `SetFlipped` | 0–1 | the swing: the supply poled the other way; the magnet turned over (south pole above) |
| `SetCircuit` | `"supply"` / `"open"` / `"short"` / `"lamp"` | what the terminals are connected to (open: only the voltmeter; short: the copper bridge, the swing) |
| `SetRings` | `"commutator"` / `"slip"` | the parts swapped on the shaft and the brushes with them |
| `SetField` | `"radial"` / `"uniform"` | curved pole shoes with the iron armature / flat poles with the coil on a board |
| `SetLoad` | number, N m (0–0.3) | the brake's torque on the flywheel |
| `SetDrive`, `SetDriveRpm` | 0–1; number, U/min at the armature (0–1200) | the belt on (the drive running) / off; its set speed |
| `Push` | — | Anstoßen: the swing gets 0.15 m/s |
| `SetTimeScale` | number, the Tempo (0.01 … 1) | live; *not* Unity's time scale |
| `SetPaused`, `SetSound` | 0–1 | |
| `SetView` | `"start"` / `"scope"` | the camera glides to the oscilloscope's screen and back |
| `SetCamera` | JSON `{yaw, pitch, distance, x, y, z}` | a test hook for screenshots (any pose); the page doesn't use it |
| `Restart` | — | the tab's start state again |

Simulation → page: `{source: "motor", type: "ready" | "state", …}`; state ~10 Hz real time, also paused: `run, time,
apparatus, circuit, switchOn, driveOn, voltage, current (now: what the meters get), voltageMean, voltageRms,
currentMean, currentRms (over the last turn, or half a second standing or slow), emf, emfRms (the coil's, at the
terminals), rpm (mean over the last turn), rpmNow, torque (electromagnetic, mean), electricalPower (U I at the
terminals, into the machine > 0), mechanicalPower (converted: motor > 0), sourcePower (out of the supply; < 0 it takes
energy), lampPower, drivePower, lampKelvin, sparkMj (the last spark), swingAngleDeg (into the magnet > 0),
swingForceMn, swingEmfMv, swingFieldMt, strobe, displaySlowed, timeScale, actualTimeScale, lagging, paused`. The
current is positive into terminal A (motor sense), the voltage is A − B.

The meters, the oscilloscope, the supply's display, the lamp and the sparks are not helpers (they stay with all
switches off).

### Galton-Brett

Same mechanics, `GaltonBridge` (with `GaltonViews`, `GaltonSound` on `WebBridge`; `SimulationTime` on an object of its
own, see section 16):

| Command | Value | Effect |
|---|---|---|
| `ApplyPreset` | JSON, complete state `{rows, p, balls, rate, samples, sampleSize, model: "bernoulli" \| "collisions", tilt, gate, timeScale, paused, show}` (missing keys → defaults of `GaltonPreset`) | a fresh run, no turn-over; the start view re-frames for the rows |
| `SetHelpers` | JSON, partial `{curve, pascal, path, stats, errors, counts}` | live |
| `SetRows` | number (4–32) | a new run: the board turns over (at once if nothing was released) |
| `SetBias` | number, p (0.05–0.95; the page 0.1–0.9) | likewise |
| `SetBalls` | number (capped by the bins: `maxBalls`) | likewise |
| `SetSampleSize` | number (the page 5–100) | likewise |
| `SetTilt` | number, ° (±3; the page ±2), collisions only, + = right side up | likewise |
| `SetRate` | number, balls per second (the page 5–100) | live |
| `SetGate` | 0–1 | Loslassen / Anhalten; in the sample tab: samples one after the other, closing lets the running one finish |
| `DropOne` | — | Eine Kugel (red with "Ein Weg"); in the sample tab: eine Stichprobe |
| `SetTimeScale` | number, the Tempo (0.05 … 10) | live; *not* Unity's time scale |
| `SetPaused`, `SetSound` | 0–1 | |
| `SetView` | `"start"` / `"pins"` (also `"close"`) / `"bins"` / `"rail"` | the camera glides to the tab's detail and back |
| `SetViewAt` | JSON `{"x","y","detail"}`: the canvas point, 0…1 from the bottom left | a double-click: the close view under the point (pins around it, bins or rail); `detail` if it misses the board |
| `SetCamera` | JSON `{yaw, pitch, distance, x, y, z}` | a test hook for screenshots (any pose); the page doesn't use it |
| `Restart` | — | Neustart: the board turns over, the balls run back into the hopper |

Simulation → page: `{source: "galton", type: "ready" | "state", …}`; state ~10 Hz real time, also paused: `run, time,
model, rows, p, total (balls at the start; in the sample tab one sample), maxBalls, released, landed, inFlight, remaining,
counts[] (per bin; the running sample's), mean, sd, stdError (measured, of k), expectedMean, expectedSd, expectedStdError,
samples, sampleSize, sampleLanded, lastSampleMean, samplesMean, samplesSd, expectedSamplesSd (σ/√N), pathText (the red
ball's decisions so far, "RLRR…"), pathBin, gate, flipping, railFull, tilt, timeScale, actualTimeScale, lagging, paused`.
JSON has no NaN: undefined values (a mean of no balls) come as −1.

The scales on the glass (bin numbers, counts), the gate, the slide and the beads are not helpers (they stay with all
switches off).

### Hertzscher Dipol und Lecher-Leitung

Same mechanics, `DipoleBridge` (with `SimulationTime`, `DipoleViews` on `WebBridge`; no sound):

| Command | Value | Effect |
|---|---|---|
| `ApplyPreset` | JSON, complete state `{tab: "radiation" \| "polarisation" \| "standing" \| "lecher", antenna: "hertz" \| "halfwave", transmitter: "steady" \| "switchOn" \| "off", receiverDistance, receiverAngleDeg, reflector, reflectorDistance, lecherEnd: "short" \| "open", barPosition, lampPosition, cyclesPerSecond, paused, show}` (missing keys → defaults of `DipolePreset`) | the tab's parts shown, the phase back to 0; `steady`: on since long ago, `switchOn`: switched on now (the field spreads from the antenna); the antenna is λ/2 outside Abstrahlung |
| `SetHelpers` | JSON, partial `{eLines, glow, bField, fronts, pattern, lecher, labels}` | live |
| `SetAntenna` | `"hertz"` / `"halfwave"` | Abstrahlung only |
| `SetTransmitter` | 0–1 | Ausschalten / Einschalten: the antenna's oscillation dies or grows within a cycle, the field follows at c |
| `SetReceiverDistance` | number, m from the transmitter (0.3–1.6; with the plate up to 5 cm before it) | live |
| `SetReceiverAngle` | number, ° about the line of sight (the page 0–180; 0 = parallel) | live (not in Stehende Welle) |
| `SetReflector`, `SetReflectorDistance` | 0–1; number, m (0.8–2) | the plate in Stehende Welle |
| `SetLecherEnd` | `"short"` / `"open"` | the bar on the wires, or the open end |
| `SetBarPosition`, `SetLampPosition` | number, m from the coupling loop (bar 0.05–1.55, lamp 0–1.55) | live |
| `SetCyclesPerSecond` | number, the Zeitlupe (0.1 … 1, the page's steps) | live; Unity's time scale stays 1 |
| `SetPaused` | 0–1 | |
| `SetView` | `"start"` / `"top"` | the tab's start view, or from above (the equatorial plane) |
| `SetCamera` | JSON `{yaw, pitch, distance, x, y, z}` | a test hook for screenshots (any pose, offset from the feed point); the page doesn't use it |
| `Restart` | — | the tab's start again (Abstrahlung: switched on anew) |

Simulation → page: `{source: "dipole", type: "ready" | "state", …}`; state ~10 Hz real time, also paused: `run, tab, antenna,
phaseDeg, frequencyMHz, wavelength (m), cyclesPerSecond, slowdown (the real frequency / the shown), transmitterOn
(heading on), transmitterLevel (its oscillation now, 0 … 1), receiverDistance, receiverAngleDeg, receiverPower (mW, the
lamp's now, with the switching on its way), receiverPowerSteady, receiverPowerParallel (the same place, parallel),
receiverKelvin, reflector, reflectorDistance, receiverToPlate, lecherEnd, lecherLength (to the bar or the wires' end),
barPosition, lampPosition, voltageLampPower, barLampPower (mW), voltageLampKelvin, barLampKelvin, nodeSpacing (λ/2),
paused`.

The lamps, the ruler, the angle scale and the pilot lamp are not helpers (they stay with all switches off).


### Kugelstoßpendel

Same mechanics, `CradleBridge` (with `CradleViews`, `CradleSound` on `WebBridge`; `SimulationTime` on an object of its
own, as on the Galton-Brett):

| Command | Value | Effect |
|---|---|---|
| `ApplyPreset` | JSON, complete state `{balls, liftLeft, liftRight, angleDeg, contact: "touching" \| "gap", gapMm, oddMaterial: "steel" \| "aluminium" \| "carbide" \| "lead", oddPlace: "end" \| "middle", slowMotion, released, timeScale, paused, show}` (missing keys → defaults of `CradlePreset`) | a new row, lifted at once and held; `released`: swinging at once (Abklingen) |
| `SetHelpers` | JSON, partial `{momentum, force, energy, labels}` | live |
| `SetBalls` | number (2–7) | a new row; lifted again (drawn, 0.8 s) and held |
| `SetLiftLeft`, `SetLiftRight` | number (the page 0–4; together at most the balls) | likewise |
| `SetAngle` | number, ° (10–45) | likewise |
| `SetContact` | `"touching"` / `"gap"` (1 mm) | likewise |
| `SetOddMaterial`, `SetOddPlace` | `"steel"` / `"aluminium"` / `"carbide"` / `"lead"`; `"end"` (the left one) / `"middle"` | likewise |
| `SetSlowMotion` | 0–1 | Zeitlupe beim Stoß, live |
| `Release` | — | Loslassen (not `Start`: Unity calls that itself) |
| `SetTimeScale` | number, the Tempo (0.05 … 10; the page 0.05 … 1, Abklingen up to 10) | live; *not* Unity's time scale |
| `SetPaused`, `SetSound` | 0–1 | |
| `SetView` | `"start"` / `"contact"` (also `"close"`) / `"scope"` | the camera glides to the struck contact (low, from the side) or the oscilloscope's screen and back |
| `SetViewAt` | JSON `{"x","y","detail"}`: the canvas point, 0…1 from the bottom left | a double-click: the screen if it points there, else the contact nearest along the row; `detail` if it misses both |
| `SetCamera` | JSON `{yaw, pitch, distance, x, y, z}` | a test hook for screenshots (any pose, offset from the view target); the page doesn't use it |
| `Restart` | — | Neustart: the balls lifted again (drawn) and held |

Simulation → page: `{source: "cradle", type: "ready" | "state", …}`; state ~10 Hz real time, also paused: `run, time (s since
the release), stage ("rest" | "lifted" | "swinging" | "impact"), balls, liftLeft, liftRight, angleDeg, contact, oddMaterial,
oddPlace, angles[] (°), velocities[] (m/s along the row), contactForces[] (N, per contact), slowdown (the Zeitlupe's
factor: 1 = none, 8 · 10⁻⁵ = 12 500 × slower), slowMotion, lastImpact {valid, incomingSpeed, durationUs[] (per
contact, its longest single contact), peakForceKn, maxCompressionUm, velocitiesAfter[] (of the incoming speed),
energyLoss (share)} (the last finished impact), impact {the same, the one running now; valid false between impacts}, firstImpact {the
same, the run's first finished impact}, impacts, energy,
energyCommon, energyStart (J), momentum, timeScale, actualTimeScale, lagging, paused`. Balls are numbered from the left.

The oscilloscope and the scale arcs are not helpers (they stay with all switches off); the arrows' labels follow the
master switch only.

### GINIX-Experiment

Same mechanics, `GinixBridge` (with `GinixViews` on `WebBridge`; the controller, the apparatus and the monitors on the
Lab object; no `SimulationTime`, no sound, no pause, no Tempo: nothing runs in time). Lengths in metres from the source
(the focus), the energy in keV.

| Command | Value | Effect |
|---|---|---|
| `ApplyPreset` | JSON, complete state `{tab: "fresnel" \| "both" \| "carpet" (also "lattice", "object": no longer on the page), energyKeV, source: "kb" \| "waveguide", sourceFwhmNm (0 = the default), detectorZ, lattice: {on, z, material, period, duty, thickness, inverse}, object: {on, z, image: "tiger" \| "custom", material (a table key or "custom"), delta, beta (the custom material's), thickness, width, invert}, carpet: {mode: "object" \| "lattice", at: "object" \| "detector", from, to}, objectMonitor: "intensity" \| "phase", bench: {fresnel, kind: "absorbing" \| "phase", strength}, show}` (missing keys → defaults of `GinixPreset`) | the tab's setup; the stages glide there (the page's first preset: at once) |
| `SetHelpers` | JSON, partial `{cone, carpetInBeam, labels}` | live; on the bench `cone` is its parallel beam |
| `SetFresnel` | number, the bench's Fresnel number per pixel F = Δx²/(λz) (2 · 10⁻⁶ … 10; 10 = contact), the picture 256 pixels wide | the bench's picture now (512² while dragging or driving, 1024² at rest); the detector glides there |
| `SetBenchObject` | JSON, partial `{kind: "absorbing" \| "phase", strength}` (absorbed share 0–1, or the phase in rad, 0–2π) | the bench's object anew |
| `SetDrive` | 0–1 | Fahren / Anhalten: F falls by 0.55 decades per second to 0.1 |
| `SetEnergy` | number, keV (6.0–13.8, the instrument's range; the material table covers 5–20) | recomputed |
| `SetSource` | `"kb"` / `"waveguide"` | the waveguide drives into the focus or out; recomputed |
| `SetDetectorZ` | number, m (5.13167–5.33167) | the detector and the tube's end follow; recomputed |
| `SetLattice`, `SetObject`, `SetCarpet` | JSON, partial (the preset's sub-objects) | recomputed; the order is kept (the lattice at least 5 % before the object plane in Gitter and Gitter und Objekt, and in the carpet's object scan); in the carpet tab a change of the scanned element's `z` alone moves only the marker |
| `SetObjectImage` | JSON `{size, data}`: base64 of size² grey bytes, row 0 at the top (16–1024; the page sends 512) | the viewer's picture, kept for the session; used with `object.image = "custom"` |
| `SetObjectMonitor` | `"intensity"` / `"phase"` | the left monitor only, no recomputation |
| `SetDragging` | 0–1 | while 1: a 256² preview (the carpet 96 × 256) at once per change; at 0 the full grid |
| `SetView` | `"start"` / `"sample"` (also `"close"`; the object's stage, the lattice's in Gitter and Talbot-Teppich) / `"monitors"` / `"screen0"` … `"screen2"` / `"detector"` | the camera glides there; in front of the monitors a drag pans along them |
| `SetViewAt` | JSON `{"x","y","detail"}`: the canvas point, 0…1 from the bottom left | a double-click: that screen, the detector, the stage nearest along the beam, else `detail` |
| `SetCamera` | JSON `{yaw, pitch, distance, x, y, z}` | a test hook for screenshots (offset from the focus); the page doesn't use it |
| `Restart` | — | the last preset again (the page's Neustart sends the tab's preset itself) |

Simulation → page: `{source: "ginix", type: "ready" | "state", …}`; state after every finished computation and when
"computing" changes (not at 10 Hz): `run, tab, energyKeV, wavelength, xraySource ("kb" | "waveguide"; `source` is the
sender), sourceFwhm, latticeOn, objectOn, zL, zO, zD, latticeToObject, latticeToDetector, objectToDetector (each `{valid,
M, zEff, fresnelPixel, fresnelFeature, zEffOverTalbot}`; `fresnelFeature` per lattice period, for O → D per object
width / 30), talbot, latticePhase, latticeAbsorption, objectPhase, objectAbsorption, objectDelta, objectBeta (in use: the table's at the energy, or the custom ones), pixelAtObject, fieldOfView,
sourceBlurAtObject, finestFringe, visibilityObject, visibilityDetector (−1: no lattice), carpetMode, carpetFrom, carpetTo,
carpetOrders[], computing, preview, computeMs, customImage, bench {fresnel, regime ("contact" | "edges" | "holographic" |
"farField"), kind, strength, driving, windowWidth (in object widths)}`; on the bench a state after every new picture (at most
ten a second), with `tab: "fresnel"` and the endstation's fields left as they were.

The monitors and the parameter screen are instruments (they stay with all switches off); the object monitor's
Intensität | Phase is an instrument setting outside the master switch.

### Nebelkammer

Same mechanics, `CloudBridge` (with `CloudViews` on `WebBridge`; `SimulationTime` on an object of its own; no sound).
Keyboard capture off (section 9), as on the GINIX page.

| Command | Value | Effect |
|---|---|---|
| `ApplyPreset` | JSON, complete state `{tab, source: "none" \| "am241" \| "ra226" \| "sr90" \| "thoron", sourceIn, absorber: "none" \| "paper" \| "aluminium", field (T at the source, signed, + = up; 0 = no magnet), exposure: "live" \| "long", timeScale, paused, show}` (missing keys → defaults of `CloudPreset`) | the chamber cleared (droplets, exposure, counts, measurement), the holder in or out at once; the time runs on |
| `SetHelpers` | JSON, partial `{labels, ruler, paths, field}` | live |
| `SetSource` | as `source` | the holder shows for am241, ra226, sr90; the mantle for thoron |
| `SetSourceIn` | 0–1 | Quelle einsetzen / entfernen: the rod slides (0.2 m/s); the source acts once it is in, stops at once when pulled |
| `SetAbsorber` | as `absorber` | the sheet round the source's tip |
| `SetField` | number, T (the page 0.02–0.2, signed) | the magnet's map scaled to it |
| `SetExposure` | `"live"` / `"long"` | Langzeit: the picture on the plate collects from now; back to live clears it |
| `SetTimeScale` | number, the Tempo (0.05 … 20; the page 0.1 … 1, Langzeit up to 20) | live; *not* Unity's time scale |
| `SetPaused` | 0–1 | freezes the droplets too (their clock is the simulation's) |
| `PickAt` | JSON `{"x","y"}`: the canvas point, 0…1 from the bottom left | a double-click: measures the track nearest within ≈ 2 % of the canvas height (it turns red and stays), else clears; a state follows at once |
| `SetView` | `"start"` / `"source"` (also `"close"`) / `"top"` | the camera glides there |
| `SetCamera` | JSON `{yaw, pitch, distance, x, y, z}` | a test hook for screenshots (offset from the plate's centre); the page doesn't use it |
| `Restart` | — | Neustart: the chamber cleared |

Simulation → page: `{source: "cloud", type: "ready" | "state", …}`; state ~10 Hz real time, also paused: `run, time, tab,
emitter (the chamber's source setting; "source" is the sender), sourceIn (wanted), sourceActive (in place and acting),
absorber, field, exposure, exposureTime (s simulated), ratesPerMinute {alpha, electron, muon} (tracks with ≥ 1 mm in the
layer, over the last simulated minute), counts {…} (since Neustart), tracksAlive, droplets, picked {valid, kind ("alpha"
| "electron" | "positron" | "muon"), label (α, β⁻, e⁻, e⁺, μ), emitter, lengthCm, whole, energyMeV (−1: not measurable),
radiusCm, momentumMeV (−1: no field), charge (from the curl; 0: no field), fieldT, trueEnergyMeV (the simulation's own,
to compare)}, timeScale, actualTimeScale, lagging, paused`.

The plate, the hood, the holder, the mantle and the light are not helpers; the measured track (red, its fitted circle)
is the measurement's, not a helper.

### Seifenhaut und Newtonsche Ringe

Same mechanics, `ThinFilmBridge` (with `ThinFilmViews` on `WebBridge`; `SimulationTime` on an object of its own; no
sound). Keyboard capture off (section 9), as on the GINIX page.

| Command | Value | Effect |
|---|---|---|
| `ApplyPreset` | JSON, complete state `{tab: "soap" \| "newton" \| "wedge", light: "white" \| "sodium" \| "filter", wavelength (nm, the filter's), screws: [a, b, c] (turns 0–1), gap: "air" \| "water", spacer: "hair" \| "paper", spacerUm (10–150), burstSlowMotion, filmAge (s: the soap film starts this old), timeScale, paused, show}` (missing keys → defaults of `ThinFilmPreset`) | the tab's object in the holder, a new film, the measurement cleared, the start view |
| `SetHelpers` | JSON, partial `{thickness, spectrum, ruler, rays}` | live |
| `SetLight` | `"white"` / `"sodium"` / `"filter"` | the light box's lamp; the key light tinted with it |
| `SetWavelength` | number, nm (400–700) | the filter's centre |
| `SetScrews` | JSON `{a, b, c}` (or `{screws: [a, b, c]}`), turns 0–1; missing ones keep theirs | the Newton glass's force, contact and tilt |
| `SetGap` | `"air"` / `"water"` | the Newton glass's and the wedge's gap |
| `SetSpacer` | JSON `{spacer: "hair" \| "paper", spacerUm}` | the wedge's spacer |
| `SetBurstSlowMotion` | 0–1 | Zeitlupe beim Platzen (2000 × slower at Tempo 1) |
| `NewFilm`, `Pierce` | — | Neue Haut (the ring dips, 1.6 s), Anstechen (the needle, 0.6 s, then the burst from the film's right edge) |
| `SetTimeScale` | number, the Tempo (0.05 … 20; the page 0.1 … 10, soap tab only) | live; *not* Unity's time scale |
| `SetPaused` | 0–1 | freezes the drainage, the burst and the dip |
| `PickAt` | JSON `{"x","y"}`: the canvas point, 0…1 from the bottom left | a double-click: on the monitor (while shown) its view or back; else measures the film there (a red ring, kept) or clears |
| `SetView` | `"start"` / `"close"` / `"monitor"` | the camera glides there (close: the film's middle, the rings' centre, the wedge's touching edge) |
| `SetCamera` | JSON `{yaw, pitch, distance, x, y, z}` | a test hook for screenshots (offset from the object's centre); the page doesn't use it |
| `SetFilmAge` | number, s | a test hook: the soap film as it is at that age (its burst drawn anew); the page doesn't use it |
| `Restart` | — | Neustart: a new film (just dipped), the screws loose |

Simulation → page: `{source: "thinfilm", type: "ready" | "state", …}`; state ~10 Hz real time, also paused: `run, time,
tab, light, wavelength, gap, film {ageS, stage ("film" | "bursting" | "burst" | "dipping" | "piercing"), topNm, bottomNm
(along the middle, inside the Plateau border; −1 without a film), blackFraction, blackDepthMm, burst {valid, atS,
progress, slowdown}}, newton {forceN, contact, contactRadiusMm, centreGapNm, approachNm, contactOffsetMm, firstRingMm
(sodium, thin-gap limit, in the gap's medium)}, wedge {spacerUm, spacingMm, spacingWavelength (the filter's λ, else
589 nm), fringes}, picked {valid, thicknessNm, order (2nd / 589 nm), x, y (mm in the film's frame), cosAngle},
burstSlowMotion, timeScale, actualTimeScale, lagging, paused`.

The monitor (Dicke, Spektrum, Strahlen) and the rulers are helpers: with all of them off the monitor goes too. The
measured point (red) is the measurement's.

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
  01, Kreisel 02), not by topic. Hover as on the navigation: a red bar grows in on the left, the number turns red.
- **Topic headings** (Carlo, 2026-12-05, at six rows): the rows grouped by field under headings *Mechanik*,
  *Thermodynamik*, *Elektrodynamik*, since 2026-12-05 *Statistische Physik* (h2 `.topic-heading`, Bebas, with a short red bar as on a hovered row; one
  bordered list per field, each in a `<section class="topic">`; the row titles are h3). The tag above a title names
  only the chapter ("Bewegte Bezugssysteme", "Kreisprozesse", "Lorentzkraft und Induktion", "Messen und Statistik"),
  the field is the heading. The Galton-Brett (VL 2) went to its own field at the end as 07 (Carlo, 2026-12-05), not to
  Mechanik as 01 as its plan proposed: no renumbering. The Hertzscher Dipol (tag "Elektromagnetische Wellen") came in
  as 07 after the Elektromotor (2026-12-06), the Galton-Brett became 08. The Kugelstoßpendel (tag "Erhaltungssätze",
  VL 4–6) came in as 01 under Mechanik (Carlo, 2026-12-10: in the lecture's order, before the Foucault-Pendel's VL 7);
  every row after it moved up by one (02–09). The GINIX-Experiment (tag "Röntgenoptik") came in as 09 under the new
  heading *Optik* (2026-12-11), between Elektrodynamik and Statistische Physik (roadmap §5); the Galton-Brett became 10.
  The Nebelkammer (tag "Strahlung und ihr Nachweis") came in as 10 under the new heading *Kern- und Teilchenphysik*
  (2026-12-11), after Optik; the Galton-Brett became 11. Seifenhaut und Newtonsche Ringe (tag "Interferenz") came in as
  09 under *Optik*, before the GINIX-Experiment (2026-12-11: interference before holography); GINIX became 10, the
  Nebelkammer 11, the Galton-Brett 12.
  **The numbers run on through all fields** (01–09), in the lecture's order (Experimentalphysik 1, then 2); a new row
  goes to its place in its field and the rows after it are renumbered (section 8). A new field (Optik, …) gets its
  own heading. Careful: `.field` is taken by the control panel's rows (`sim.js`), hence `.topic`.
- **Thumbnails** `assets/thumbs/<name>.svg`, 4:3: greyscale line drawings of the apparatus in its spot pool (written
  by hand/script, no build step). They may be replaced by a greyscale still from the simulation later; keep 4:3.
- **No cross-links between simulation pages** (Carlo, 2026-11-25): the forced "Weitere Versuche" links don't scale;
  the way to another experiment is the overview (header and footer).
- Open: English as the main language with a header toggle was asked for and then put on hold (2026-11-20) – the
  simulation itself stays German (D for the torque) in any case.
- **Sound** (the Stirling-Motor's, the first; roadmap §5): off by default, a speaker button at the end of the toolbar,
  `soundButton()` in `sim.js` (keeps the viewer's choice in `localStorage`, every access in try/catch, works without
  it). A later simulation with sound uses the same builder and a `SetSound` command.
- **Lines in a panel's segmented control** (2026-12-12): the lines between the options are the group's background seen
  through 1 px gaps (`noir.css`), not borders of the single buttons: those left gaps as soon as the options wrapped (the
  Elektromotor's Kurzschluss alone in a half-empty second row). Three options stand in one row if their names fit
  (Licht: Weiß, Natrium, Filter), else the third fills the second row.
- **Hidden buttons**: `.button` and `.icon-button` set `display`, which beat the `hidden` attribute, so a button hidden
  by a page stayed visible (the Stirling's Anwerfen in the wrong tab). Since 2026-12-05 `noir.css` has
  `.button[hidden], .icon-button[hidden] { display: none; }`.
- **Footer and credit** (Carlo, 2026-12-10): every page's footer says `Carlo von Carnap · Physik und ihre Didaktik,
  Universität Göttingen · 100 % vibe-coded` (a non-breaking space in "100 %"; no brackets, Carlo). Until then it said
  only "Physik und ihre Didaktik · Universität Göttingen", as if the group had made it: it is a private project, the
  group is where Carlo works, so it follows his name. Unity's `companyName` is "Carlo von Carnap": in `sim.js`, in
  each build profile's player settings and so in the generated `<sim>/sim/index.html`. A new simulation's page and
  profile take both over.


## 7 Build and deploy

- `SimBuild` builds a simulation's profile straight into its site folder (`../gyroscope/sim`, `../foucault/sim`,
  `../stirling/sim`, `../combustion/sim`, `../bucket/sim`, `../motor/sim`, `../galton/sim`, `../dipole/sim`, `../cradle/sim`, `../ginix/sim`, `../cloud-chamber/sim`, `../thin-films/sim`); the folder name gives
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
- **`SendMessage` reaches every component of the WebBridge object**, private methods included: no component there
  (views, sound, `SimulationTime`) may have a method named like a bridge command, or the page's command runs it too.
  This squared the Tempo on five pages until 2026-12-06 (section 10).
- Batch mode needs the editor closed for that project (lock file).
- **Text fields on a page**: Unity's Web player takes every key on the page by default (`WebGLInput.captureAllKeyboardInput`),
  so typing into an input reached nothing (the GINIX page's number fields, 2026-12-11). `GinixBridge.Start` turns it off:
  Unity then hears keys only while the canvas has the focus. A page with inputs needs the same. A test that sets
  `input.value` from script doesn't notice; type with real key events (Marionette's ElementSendKeys).
- **NaN in a shader becomes a white blob**: bloom spreads one NaN pixel over the whole screen. `pow(0, 0)` is NaN on
  the GPU: `Noir/LightShaft` with `_FadePower` 0 on a mesh without UVs (the GINIX bench's beam, 2026-12-11) did it.
  The shader now clamps v away from 0. Guard every `pow`, `log`, `sqrt` and division in a shader the same way.
- The TMP font assets get re-serialized by TextMeshPro now and then; don't commit those changes by accident.
- **`NoirBuild.StoreMesh` keeps only triangles** when it overwrites an existing mesh asset: a line mesh (`MeshTopology.Lines`,
  a ruler) comes out of a rerun of the setup empty ("Failed getting triangles" in the log) and without its vertex
  colours. Seifenhaut und Newtonsche Ringe stores its rulers anew each run (`ThinFilmSceneSetup.StoreLines`); the
  Nebelkammer's `Ruler` mesh goes through `StoreMesh` and is hit by this on its second setup run (not fixed there).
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
  start page already lists row 04 (done: built after round 1, live since `site-v1.0.5`). Everything visual is a first guess, expect rounds as with the Stirling. To look at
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
- **Newtons Eimer** (section 14): written 2026-12-04/05 from `roadmap_plans/bucket_plan.md`. Set up (*Bucket → Set up
  everything*) and built (*Bucket → Build web version*) in batch mode with the editor closed; the tests pass in Unity
  and with `dotnet` (12). Seen only in a headless Firefox (software WebGL, a low frame rate, so "Bild verlangsamt"
  shows early there): screenshots of every tab, the view from above, the HUD and the state messages. Not yet seen in
  the editor, on a phone or by Carlo. **Before the next `site-v*` tag** commit the build (`bucket/sim/`): the start
  page already lists row 02 (done, 5ba1c91). Fixed on the way: the dashed lines (`BucketLines.Polyline`) could loop forever on a
  rounding remainder and froze the page in the Parabel tab. Everything visual is a first guess; to look at first: the
  key light's highlight on the curved ink (a bloom blob in Parabel and from above), the glass from above (its inner
  wall milky at grazing angles, `BucketGlass` is the Stirling's), the flakes (1.6 mm, base 0.12, glint 1, material
  × 1.5) and whether the spin-up front reads as a ring, the dye spiral, the tachometer's size, the rays (1.2) and the
  spot on the screen (gain 0.012, × 3), the forces' labels (0.16), the start view (0.68 m, 20°).
  **Round 1** (Carlo's screenshots of the page, 2026-12-05): the key light's highlight on the ink bloomed into a white
  blob over the forces (smoothness 0.95 → 0.85); the turntable's top and the motor's pulley and cap glowed white in the
  spot (black now, the pulley's key dark steel); the flakes read as square confetti close up (7000 of 1.1 mm at base
  0.1 instead of 4000 of 1.6 mm at 0.12); the rings still a cage (0.2 → 0.11). Needs *Bucket → Set up everything* and
  *Bucket → Build web version* again (the editor was open, so not run in batch mode), then new screenshots. (The setup and the build were rerun after these changes, 2026-12-05; Carlo's look at them is
  open.)
  **Round 2, Carlo's look** (2026-12-06, two screenshots of Parabel at 165 U/min): not the most appealing page. The
  liquid looks flat and the paraboloid is hidden inside the glass: from the side only the rim line shows, a real
  limit of the experiment. Also the simulation's: the glass reads as a milky grey shell (it keeps its environment
  reflections, which the Galton-Brett's glass had to lose for the same veil) and the centimetre rings make a cage; from
  above the inner wall is white. Carlo chose (2026-12-06) **clear glass** (no environment reflections, a ring every
  5 cm and a strip of centimetre ticks) and **the cut** (the chip Schnitt, section 14); written, compiled outside
  Unity, set up and built in batch mode 2026-12-06 (tests pass), not yet seen: screenshots next. To look at first: the section's grey (0.045) and the cut edges (0.2), whether the
  clear glass still reads as glass (only highlights now), the scale strip, the flakes at the cut.
  **Round 3, a light liquid** (Carlo, 2026-12-11, on a screenshot of Flüssigkeitsspiegel: "much better with a much
  lighter looking fluid", grey, white or Sin City's yellow; chose **grey**): the liquid pearl grey, the flakes
  alpha-blended light and dark, the dye dark, the section grey 0.3, the mirror lamp halved (section 14). The page's
  description says what the liquid is (water with mica platelets, rheoscopic) instead of "mit Tinte geschwärzt", and
  its scale as it is since round 2 (a ring every 5 cm, a centimetre scale), no longer rings a centimetre apart; the
  Strömung chip and the Anlaufen text say "Glimmerplättchen" that shimmer light and dark. Set up, tested (12/12) and
  built in batch mode 2026-12-11; two rounds of headless screenshots (every tab; Anlaufen and Parabel from above): the
  paraboloid now reads as a shaded bowl, from above the spin-up's front as a raised ring with the speckle in the outer
  band, the forces and the dashed ideal curve stay clear over the grey. To look at: whether the flakes show the front
  at full resolution (headless, the bucket is ≈ 160 px across), the grey's brightness in the spot, the mirror tab's
  lit surface, the velocity arrows (white on light grey).
- **Elektromotor und Generator** (section 15): written 2026-12-05 from `roadmap_plans/motor_plan.md`. Set up (*Motor →
  Set up everything*) and built (*Motor → Build web version*) in batch mode with the editor closed; the tests pass in
  Unity and with `dotnet` (24). Seen only in a headless Firefox (software WebGL, a low frame rate): screenshots of every
  tab, the scope view, the helpers and the HUDs. Not yet seen in the editor, on a phone or by Carlo; the sound not
  heard. **Before the next `site-v*` tag** commit the build (`motor/sim/`): the start page already lists row 06 (done, 5ba1c91).
  Everything visual is a first guess; to look at first: the copper (`MotorCopper`: 140/85/60, metallic 0.8, smoothness
  0.45; too orange or too brown are the failure modes), the red north leg against the grey south one in the spot, the
  sparks (count 2–9, 0.7–1.4 mm, `MotorSpark` × 1.6; a white blob in close views was the first failure), the current
  dots (spacing 7 mm, 2.6 mm, × 1.6), the field lines' brightness, the force arrows' scale (1.5 cm per N on the coil,
  0.15 m per N m for the torque, 1.2 m per N on the rod), the meters' readability in the start view (0.68 m, yaw 14°,
  pitch 17°), the swing's view (yaw 40°, into the magnet's opening), the cables' routes.
  **First look** (Carlo, 2026-12-06): good at first glance, to be checked more rigorously later. The sound is a dull,
  constant rustle, "like a motor"; not bad, could be better (ideas: the commutator's click twice a turn, the brushes'
  hiss, a hum at the turn's harmonics, the spark's crackle by its energy).
  Kräfte in Motor und Generator (Carlo's screenshot, 2026-12-06, not liked): at the idle current (≈ 0.1 A) the arrows
  were ≈ 3 mm, shorter than their heads, so only red dots with labels floating 3.5 cm away. Now `MotorForces` draws an
  arrow only from 13 mm on and hides it below 9 mm (its label with it); the tab's text says so. Built 2026-12-06; to look
  at.
- **Galton-Brett** (section 16): written 2026-12-05 from `roadmap_plans/galton_plan.md`. Set up (*Galton → Set up
  everything*) and built (*Galton → Build web version*) in batch mode with the editor closed; the tests pass in Unity
  and with `dotnet` (13). Seen only in a headless Firefox (software WebGL, ≈ 0.9 × real time at 1×): every tab, the close
  view, the turn-over, the helpers. Not yet seen in the editor, on a phone or by Carlo; the sound not heard. **Before the
  next `site-v*` tag** commit the build (`galton/sim/`): the start page already lists row 07 (done, 5ba1c91; the rebuild with the three
  close views of 2026-12-06 is built, not committed yet). Fixed on the way: the
  spot's mirror image in the glass bloomed in the picture's top left and the cubemap in the glass veiled the board in
  grey (now a raking spot from the left, the glass without environment reflections); steel dividers, funnel and gate
  read as white lines and a star at the neck (dark steel now). To look at first: the glints of the pour (balls
  `GaltonBall` 200/202/207, metallic 0.85, smoothness 0.62; the key light 22 at 12° to the board), the pile's deep
  balls (`GaltonBallDeep`, 3 layers under the top), the frame rate on a phone with 3000 instanced balls, the curve's
  brightness (`GaltonGuide` × 1.3), the size of the numbers on the glass, the beads (2.6 mm) in the start view of the
  sample tab, the turn-over's timing (0.8 s + 1.1 s + 0.8 s).
  **Round 1** (Carlo's screenshots of the page, 2026-12-06): the sound is great. The counts (Zählung) were unreadable
  over the piles (now 0.05 instead of 0.032, a black halo, `GaltonCountText.mat`, 8.5 mm above the pile); in the close
  views a drag orbited about the view's centre, so zoomed in on the bins it turned the board away instead of moving
  along it: the close views now **pan** (`OrbitCamera.SetPan`, in Shared: a drag slides the view within the detail's
  area, zoom as before; any `SetView` ends it, so the start view and every other simulation orbit as before). Set up
  and built 2026-12-06; to look at.
  **The glass turned bright** (Carlo, 2026-12-06, after the round-1 build): `GaltonGlass` had lost `_ALPHAPREMULTIPLY_ON`
  while keeping Src = One, so the pane's grey (0.55, alpha 0.05) was added at full strength over the black panel. Cause:
  `NoirBuild.Transparent` set `_Blend` = 1 (Premultiply) for preserved specular; URP's material validation, which runs
  when the editor revalidates the asset (the round-1 setup ran in the editor), clears the keyword for Premultiply. The
  helper (and Stirling's copy) now sets `_Blend` = 0 (Alpha) plus `_BlendModePreserveSpecular`, which the validation
  keeps; `GaltonGlass`, `BucketGlass`, `MotorBulb` patched to match; Galton rebuilt. `StirlingGlass`, `StirlingWater`
  and `CombustionGlass` had lacked the keyword since they were built (the bright variant); set up again, tested
  (Stirling 16/16, Combustion 26/26) and built 2026-12-06 with it, so their glass is now clear too: to look at.
- **The Tempo of the other simulations was squared** (found 2026-12-05 while checking the Galton-Brett): the page's
  `SendMessage("WebBridge", "SetTimeScale", v)` calls the method on *every* component of WebBridge, so besides the
  bridge (the controller's own Tempo) `SimulationTime.SetTimeScale` also sets Unity's time scale to v. Tempo 5 on
  Newtons Eimer ran at 25 ×, 0.1 on the Stirling at 0.01 ×; the Foucault's Zeitraffer 2000 sets `Time.timeScale` to
  2000 (Unity takes at most 100). `SetPaused` also reaches `SimulationTime.SetPaused(bool)` with a float (an error in
  the log, no effect). Affected: Foucault, Stirling, Verbrennungsmotor, Eimer, Motor (the Kreisel's bridge forwards to
  `SimulationTime` on purpose). The Galton-Brett avoids it with `SimulationTime` on its own object. **Fixed in the scripts 2026-12-06** by
  renaming: `SimulationTime.SetUnityTimeScale` / `SetUnityPaused` (no bridge command has these names), the bridges'
  calls with them; no scene change, no setup step to rerun. Rebuilt 2026-12-06 (all seven, cb2b8e4); the Kreisel and the
  Galton-Brett behave as before. The scope was smaller than feared: a tab's preset carries its Tempo to the controller only, so every
  tab *started* at its own Tempo; the squaring began when the Tempo slider was moved, and Unity's time scale then stayed
  at the slider's value through later tab changes until a reload (Stirling: slider to 10, then Vier Takte at 0.1 ran
  at 1 ×). So the tabs' tempi and settle times were not tuned under the bug and keep their values.

- **Hertzscher Dipol und Lecher-Leitung** (section 17): written 2026-12-06 from `roadmap_plans/dipole_plan.md` after Carlo's
  answers to its questions. Set up (*Dipole → Set up everything*) and built (*Dipole → Build web version*) in batch mode
  with the editor closed; the tests pass in Unity and with `dotnet` (15); the shader compiles for the Web (gles3)
  without warnings. **Not seen at all yet**: the headless-browser check (memory note, Marionette) was not run in this
  session (its browser automation was not permitted), so there is no screenshot, and it has not been opened in the
  editor or by Carlo. **Before the next `site-v*` tag** commit the build (`dipole/sim/`): the start page already lists
  row 07. Everything visual is a first guess; to look at first: the field lines (`DipoleFieldPlane`: 3 lines per unit of
  Ψn, 1.7 px, white 1.1; too dense, too sparse or blooming are the failure modes), the Hertzian dipole's lines crowding
  at its centre (faded within 3 cm), the B symbols (grid 10 cm, size ∝ √|B|), the Feldstärke glow in the standing wave
  (0.55, power 1.6), the wave fronts from above (0.5), the pattern's surface (`DipolePattern`, LightShaft 0.035), the
  chrome rods in the spot, the plate (52/53/57, a large surface), the bench and the light (a spot of 34 at 3.4 m,
  64°), the lamps' glow (receiver rated 30 mW, Lecher 50 mW), the start views (Abstrahlung 2.4 m at FOV 60), the
  ruler's numbers, and the frame rate on a phone (with every helper on the plane evaluates Ψ about 13 times a pixel).

- **Kugelstoßpendel** (section 18): written 2026-12-10 from `roadmap_plans/cradle_plan.md` with all its
  recommendations (Carlo's answer the same day). Set up (*Cradle → Set up everything*) and built (*Cradle → Build web
  version*) in batch mode with the editor closed; the tests pass in Unity and with `dotnet` (15). Seen only in a headless
  Firefox (software WebGL, no MSAA there: the wires look dotted): every tab, the Zeitlupe, the close view, the
  oscilloscope. Not yet seen in the editor, on a phone or by Carlo; the sound not heard. **Before the next `site-v*` tag**
  commit the build (`cradle/sim/`): the start page already lists row 01. Fixed on the way (first headless screenshots):
  the scale arcs showed their back face, lit brown by the warm rim light; the balls' highlights were blown discs (own
  chrome 0.93, spot 9 → 5); the top bar bloomed (dark steel); a warm star at every contact (rim 1.4 → 0.8); the tiny
  touches of the row counted as impacts. To look at first: the bloom on the balls in the pool (the plan's main risk), the
  wires (0.6 mm; with MSAA in a real browser), the arrows' sizes in the start view, the energy bars' scale, the
  oscilloscope's readability, the scale arcs' size (they reach beyond the frame at 50°), the snow standing still, the
  sound.

- **GINIX-Experiment** (section 19): written 2026-12-11 from `roadmap_plans/ginix_plan.md` with the plan's
  recommendations for its open questions (one carpet tab with the mode as a switch, no photon noise, one order only,
  no sound) and the tiger's defaults tuned on images (below). Set up (*Ginix → Set up everything*) and built (*Ginix →
  Build web version*) in batch mode with the editor closed; the tests pass in Unity and with `dotnet` (18). Seen only in
  a headless Firefox (software WebGL): every tab, the close views, the upload, the drag preview (21 ms per step in
  WebAssembly, the full picture 0.33–0.4 s). Not yet seen in the editor, on a phone or by Carlo. **Before the next
  `site-v*` tag** commit the build (`ginix/sim/`): the start page already lists row 09. To look at first: the start view
  (yaw 38°, 2.1 m; the stages are small in it, the desk's three screens in the foreground right), the monitors' white
  (0.8) and the parameter screen's legibility (a single screen by double-click), the key light's pool (22°; it caught the
  tank's end, then the tube's start, before it was narrowed), the bright point at the waveguide's holder, the carpet's
  sheet in the beam (`GinixSheet` 0.55: faint, as true to its size), the tiger's look on the membrane in the close view,
  the labels' overlap at the focus. Open from the plan: photon
  noise (the waveguide's lower flux), a monospaced font for the parameter screen (now `<mspace>` on Liberation Sans).

- **Nebelkammer** (section 20): written 2026-12-11 from `roadmap_plans/cloud_chamber_plan.md` with all the
  recommendations of its §9 (taken as they stand, the questions not asked: Carlo asked for the plan to be implemented).
  The physics and its tests pass with `dotnet` (14, ≈ 11 s); the runtime scripts and the setup compile against the
  project's assemblies (C# 9, outside Unity). **Not yet set up, built, run in Unity or seen at all**: the editor was not
  started (batch mode only when Carlo says it's closed). Next: *Cloud → Set up everything*, the EditMode tests in
  Unity, *Cloud → Build web version*, then the headless check. The shaders (`Noir/CloudDroplet`, `CloudStamp`,
  `CloudPhoto`) have never been compiled. **Before the next `site-v*` tag** commit the build (`cloud-chamber/sim/`):
  the start page already lists row 10. To look at first: the mush (the droplets' `_Gain` 0.5, the alpha fan's core, the
  bloom threshold), whether tracks read as fine lines or as noise (the droplets' size 0.34 mm, density 6/cm for a muon),
  the band of light's height, the forward scattering (`_ForwardScatter` 0.6: brighter when looking towards the strip),
  the glass's reflection of the strip, the long exposure's brightness (`stampBrightness`, `_Exposure`) and orientation
  on the plate (the stamp shader's y flip), picking (the threshold), the rates (below) against videos, the frame rate
  with ≈ 30 000 droplets alive (Am-241).

- **Seifenhaut und Newtonsche Ringe** (section 21): written 2026-12-11 from `roadmap_plans/thin_films_plan.md` with the
  recommendations of its §9 (the questions not asked: Carlo asked for the plan to be implemented). The physics' tests
  pass with `dotnet` and in Unity (24). Set up (*ThinFilm → Set up everything*) and built (*ThinFilm → Build web
  version*) in batch mode with the editor closed; seen in a headless Firefox in three rounds (every tab, the close
  views, sodium and filter, the measurement and the monitor, a burst from the needle in its Zeitlupe). Not yet seen in
  the editor, on a phone or by Carlo. **Before the next `site-v*` tag** commit the build (`thin-films/sim/`): the start
  page already lists row 09. The colour strip of milestone 1 (colour against thickness for every light) was rendered
  from the physics but is not in the repository. To look at first: the colours after the shared tone mapping (the
  sequence yellow, purple, blue, green survives in the headless screenshots; not compared with photographs yet), the
  light box's radiance (3: the Newton glass is a bright disc, the soap film's brightest band 0.23), the black film
  (slate grey, its 1/λ² blue), the Plateau border's white rim and the ring's glow, the burst's bright rim (barely
  visible), the monitor's text sizes, the frame rate on a phone (up to eight Airy evaluations a pixel in sodium and
  filter light), the start view (0.36 m), whether the films should keep a little reflection outside the light box.
- Found on the way (2026-12-11): every web build logs "Script error (CloudLabels): Start() can not take parameters":
  `CloudLabels` has a private helper `Start(CloudTrack)`, which Unity takes for its message. Harmless as far as seen;
  a rename would silence it. Not changed (the Nebelkammer's file).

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


## 14 Newtons Eimer: apparatus, physics, display (2026-12-04)

Built from `roadmap_plans/bucket_plan.md` (local note) after Carlo's decisions of 2026-12-04: **dark ink with a
rheoscopic helper** (silvery flakes showing the shear); the **liquid-mirror tab** and the **frame switch Labor ↔ Eimer**;
no second liquid (glycerol); Newton vs. Mach in **one short paragraph** without a verdict; **no sound**. Dimensions
estimated.

Apparatus (`BucketSceneSetup`; y up, the bucket's axis the world's y axis): a glass cylinder, inner Ø 20 cm, wall
4 mm, 28 cm tall on an 8 mm glass floor, filled 12 cm deep (the liquid's bottom at y = 0.158 m); etched rings every
centimetre from the liquid's bottom (all round: the glass turns) and a red ring at the rest level; three clamps on a
cast-iron turntable (Ø 30 cm, six bolts 60° apart) on a bearing column on a black base plate; a vertical motor behind on
the right, its pulley Ø 5 cm level with the turntable's Ø 11 cm (ratio 2.2), a flat belt; the tachometer (0–200 U/min,
`BucketDial`) in front on the right, cabled over the floor; a float Ø 3 cm at the centre with a black pointer and a red
tip. For the mirror tab (`MirrorKit`, switched by the controller): a collimator lamp Ø 23 cm 1.2 m above the axis (a
spot straight down, its beam a faint `Noir/LightShaft` cylinder), a stand behind on the left with the lamp's arm and the
screen's arm at 0.56 m, the frosted screen Ø 24 mm on a rod whose length the controller sets.

| Decision | Why |
|---|---|
| **Axisymmetric: the state is ω(r, t)** on 160 intervals (`BucketModel`), plus the bucket's angle and rate (the motor first order, τ 0.4 s, ramp ≤ 3 rad/s², 0–180 rpm) | The flow the eye can't see is the angular velocity profile; everything shown (surface, flakes, dye, float, forces, mirror) follows from it. |
| **Spin-up by the boundary layer on the bottom (Wedemeyer 1964)**: the interior's radial inflow u = k √(ν/Ω_ref) r (ω − Ω_b) / h(r), which feeds the bottom layer, advects the angular momentum Γ = r²ω inwards (semi-Lagrangian, centred cubic slopes clipped to the interval); k interpolated between von Kármán (0.443, the liquid faster than the bottom), Ekman (0.5) and Bödewadt (0.675, slower); h(r) the local depth; a little radial viscous diffusion r⁻³ ∂_r(r³ ∂_r ω) | Viscous diffusion from the wall would take R²/ν ≈ 3 h; the bottom layer does it in minutes (τ_E = H/√(νΩ) ≈ 39 s at 90 rpm). A front moves in from the wall, as in the experiments. Fritsch–Carlson (monotone) slopes made the front lag in the transport; centred slopes clipped to the interval keep it sharp and free of overshoot. |
| **The surface from the pressure balance**: dh/ds = ω²/2g with s = r², the level fixed by the volume | Waves cross the glass in 0.1 s, the profile changes over tens of seconds: the surface is in equilibrium with the momentary ω(r). In s the solid body's paraboloid comes out exactly (tested to round-off). |
| **Spin-down with the same model** (the bucket braked to rest) | Less exact (the layer under a liquid turning faster than the bottom is unstable in reality): the page says the times there are "ungefähr". |
| **The liquid mirror** (`BucketOptics`): a vertical ray reflected at the computed slope; the light on the screen binned into rings by power per area; the screen shadows its own radius | So the spot is the image a real screen would show: a point at the focus g/(2ω²) above the vertex of a steady paraboloid, a disc or ring out of focus, a blur during spin-up. |
| **The Tempo is the controller's own** (0.25–20 ×), fixed steps of 20 ms; the display slowed above 24° per frame (the bolts are 60° apart), all shown angles (turntable, float, flakes, dye, room) by the same slowed time | The Stirling's rules: the spin-up takes minutes, as in the hall; the turntable at 180 rpm would alias. The readouts stay true, the HUD says "Bild verlangsamt". |
| **The frame switch** (the Foucault's pattern): everything but the camera and the helpers under the `Room` object, which the controller turns by −Ω_b t in the bucket's frame; the key light under the Room too | The bucket stands and the lab turns about it, lit as before; switching back freezes the room where it is (still a correct lab view, from another side). |
| **Helpers in the plane facing the camera, drawn by `BucketLines` into meshes with `Noir/Line`** (a new shared shader: unlit, vertex colours or a plain colour, additive or opaque, depth test Always or LessEqual): the ideal paraboloid and rest level (dashed, on top), the actual profile, the velocity arrows along a radius (in the bucket's frame relative to it), the mirror's rays; the forces as `VectorArrow3D` on top with `VectorLabel`s | The forces point into the opaque ink and the parabola is seen through it from the side: drawn on top, like the lecture's chalk drawing. URP Unlit has no depth-test switch; one small shader covers all of them. |
| **The forces** at a parcel 6 cm from the axis on the surface, per unit mass (0.6 cm per m/s²): G⃗ grey, F⃗_D (the pressure, ⊥ the surface) white; lab: F⃗_zp red (= their sum); bucket: F⃗_zf red, and F⃗_C red while the liquid moves relative to the bucket (shown above 2 % of g) | Lab and bucket frame tell the same balance in two ways; the Coriolis force appears whenever the rate is changed in the bucket's frame. |
| **The flow (Carlo's choice: rheoscopic)** (`BucketFlow`): 7000 flakes (1.3 mm) at the surface turning with ω(r), each tumbling with its own phase at twice the shear rate; since 2026-12-11 alpha-blended (`NoirBuild.VertexAlpha`), white face-on and black edge-on, alpha a faint fixed speckle (0.05) plus a swing growing as tanh(shear / 0.3 s⁻¹) (up to 1); a dark dye line of 160 drops laid towards the camera at each Anlaufen / Anhalten, carried with ω and the interior's u | The spin-up front, where the liquid shears, becomes a shimmering band of light and dark platelets moving in from the wall; rigid rotation an even, still sheen. The dye winds into a spiral. (Additive white glints until 2026-12-11: they only work on black.) |
| **The liquid: pearl grey** (Carlo, 2026-12-11; until then black ink): URP Lit, neutral 0.26, metallic 0, smoothness 0.35 (`BucketInk`, the old asset name); the side wall a tube scaled to the rim's height | A real rheoscopic liquid (mica platelets in water) is pearly grey, and so is mercury, the real liquid mirror; it stays in the collection's greys. The black ink, glossy, showed only highlights, so the paraboloid looked flat; lit and nearly matte, the surface darkens where it tilts from the key light and shows its curve (from above the front of the spin-up shows as a raised ring). The spot gives ≈ 2.9 × albedo on the flat surface: 0.26 stays below the bloom; white would have bloomed into a disc. At smoothness 0.55 the key light's highlight was a hot streak from the side and a white blob from above. The mirror tab's lamp at 2 (4 for the ink). |
| No snow | The flakes are this scene's particles; snow over the liquid read as a second flow. |
| **Clear glass** (Carlo, 2026-12-06): `BucketGlass` without environment reflections (the Galton-Brett's glass); the scale a ring every 5 cm plus a strip of centimetre ticks on one side, turning with the glass | The studio cubemap in the curved glass made a milky grey shell that hid the ink (from above a white inner wall), and the rings every centimetre all round made a cage. |
| **The cut ("Schnitt", a helper chip; Carlo, 2026-12-06)** (`BucketCut` on the Room): the half of glass and liquid towards the camera cut away along the plane through the axis that faces the camera, the plane the guides, arrows and forces are drawn in; the halves of glass, floor, scale and rest mark (axisymmetric: they face the camera instead of turning) and their cut edges (light grey), half the surface and its side wall, a section face from the bottom to the profile (`BucketSurface.SetCut`; unlit grey 0.3, a little darker than the lit surface, so the profile's edge reads; 0.045 for the black ink); the flakes and the dye on the removed half not drawn; the float whole | From the side the paraboloid hides inside the glass, only the rim line shows: a limit of the real experiment, which the textbook's cut-away drawing gets round. On in Parabel, Mitrotierend and Anlaufen; with the ideal parabola on, the dashed curve lies on the section's edge. |

Physics notes (tests in `Assets/Bucket/Tests/EditMode`, 12, also with `dotnet test` as in section 11):
- 90 rpm from rest: the front reaches the float after ≈ 100 s, all turns rigidly after ≈ 230 s; the centre sinks
  22.6 mm (ω²R²/4g). Stopped: the liquid at half its rate after ≈ 23 s, at a tenth after ≈ 125 s.
- A small change relaxes with the Greenspan–Howard time H/√(νΩ) (within 1.5 %; tested to 3 %). With the radial
  viscosity off, spin-up from rest follows Wedemeyer's closed solution (to 0.02 outside ± 6 mm round the front, the
  front's position to 1 mm).
- 180 rpm: rim − centre 181 mm, the centre still ≈ 3 cm deep (dry at ≈ 207 rpm). Volume conserved to round-off.
- Converged in grid and step; 5.4 µs per step in .NET.

Scene: `BucketScene.unity` started as a file copy of the Stirling's scene (own GUID), the build profile *Web - Bucket -
Release* as a text copy of the Verbrennungsmotor's (scene list, product name "Newtons Eimer", new productGUID, version
1.0.0). Everything else comes from the menu steps (*Bucket → 1 Build apparatus* keeps only camera, key light, volume
and snow, and rebuilds the Room). Own materials only for ink, glass, rings, screen, lamp lens and beam, dial, lines,
arrows, flakes, label.

The page (`bucket/`): tabs Newtons Eimer (90 rpm, standing, 5×, the flow), Parabel (rigid at 120 rpm, 5×, the ideal
paraboloid), Mitrotierend (rigid at 90 rpm, the bucket's frame, 1×, the forces), Anlaufen (90 rpm from rest, 2×, flow
and velocity), Flüssigkeitsspiegel (rigid at 60 rpm, the lamp and screen, 1×, the rays); *Versuch*: Drehzahl, the
screen's height (mirror), Bezugssystem [Labor | Eimer]; *Anzeige*: chips Strömung, Ideale Parabel, Kräfte,
Geschwindigkeit, Strahlen (mirror); toolbar pause, Neustart, Anlaufen / Anhalten (red primary, kept in step with the
state), Tempo 0.25 … 20; the stage button "Von oben" (also a double-click); HUD Eimer (with "Bild verlangsamt"), Wasser
Mitte, Wasser Rand, Höhe Rand – Mitte (with the paraboloid's), Zeit (with the stage); in the mirror tab Eimer, Wasser
Mitte, Brennweite (with the focus's height), Schirm, Lichtfleck (Ø and share of the light). Since 2026-12-06 the chip
Schnitt in every tab (on in Parabel, Mitrotierend, Anlaufen).


## 15 Elektromotor und Generator: apparatus, physics, display (2026-12-05)

Built from `roadmap_plans/motor_plan.md` (local note) after Carlo's decisions of 2026-12-05: **no Barlow-Rad** (four
tabs); **radial field by default**, flat poles as a switch; a **permanent magnet**; **dark copper** as the one accent
beside the grey metals (dull, never brass-like); the Leiterschaukel as the first tab, the field faint yellow, the forces
red, the sound off at the start. Dimensions estimated.

Apparatus (`MotorSceneSetup`; y up, the machine's shaft along z at 14 cm, its commutator towards the camera): a horseshoe
magnet lying open upwards, the north leg painted red, the south leg grey (`MotorPaintRed`, `MotorPaintGrey`, both dull),
with curved pole shoes round a double-T armature of soft iron (Ø 9 cm, 9 cm long) carrying one coil of 80 turns, or flat
poles with the same coil on a board; on the shaft a two-segment commutator (gaps ± 5°) or two slip rings, each with
its pair of carbon brushes on posts, a flywheel (Ø 16 cm, five spokes) with a band brake (lever and hanging weight) and a
pulley for a flat belt from a drive motor behind on the right (ratio 1.5). The Leiterschaukel: a copper rod on two
flexible leads from a crossbar on two posts, hanging between the plates of a large horseshoe magnet lying on its side
(the field vertical, north above), fed from two terminal blocks. Around them: a twin meter box (ammeter and voltmeter,
centre zero, sockets for the lamp, the apparatus and the source, outputs to the scope; a copper bridge for the short
circuit), a power supply with its readout and a red lamp, a lamp 12 V / 6 W with a switch lever, and the bench
oscilloscope (the Verbrennungsmotor's housing). Cables run over the floor, never through the air (the swing's leads are
the one exception: they are the apparatus).

| Decision | Why |
|---|---|
| **The machine as one RK4 state** (`MachineModel`): the armature's angle and rate, the coil current with its inductance (10 mH on iron, 2 mH in air), the lamp's filament temperature, plus energy integrals; step 0.1 ms | The commutator's switching, the current's rise against L and the sparks need the electrical time constant (4 ms); the energies let the tests check conservation. |
| **EMF and torque from one function k(φ) = N B A f(φ)**: e = k ω, T = k i; f = sin φ between flat poles, a trapezoid (± 1 under the shoes, linear across the ± 20° between them) for the radial field | k_t = k_e by construction, so the energy balances; the trapezoid gives the flat-topped voltage of a real radial-field machine, the sine the textbook's. |
| **The commutator as a sign s(φ) and open gaps**: s flips at every half turn, across ± 5° about 0 and π the circuit is open, and ½ L i² goes into a spark | Without the gaps there would be no spark and an unphysical step in the coil current; the spark's energy (11–39 mJ under load) sets the drawn spark's size and the sound's crackle. |
| **The outer circuit as a Thevenin source**: the supply (U₀, 0.3 Ω), the lamp (its hot resistance ∝ T^1.2, radiating ∝ T⁴, τ 80 ms) with 0.2 Ω of leads, or open | One form for every tab; the lamp's cold resistance makes the start current visible, its temperature its glow. |
| **The drive as a stiff DC motor**: T = c (ω_set − ω), c = 0.03 N m s, capped at 0.8 N m | It holds roughly its speed, but sags under the lamp's load, as a belt drive does; the drive power on the HUD then shows what the lamp costs. |
| **The swing** (`SwingModel`): a pendulum of 12 cm with a 14 g rod, 5 cm of it in 0.2 T, the field fading over 6 mm at the plates' edges; the supply a current source; open (only the voltmeter) or shorted by the copper bridge (17 mΩ); air damping 0.1 /s; a stop at 42° | At 3 A the force is 30 mN, the rod settles at ≈ 12° (tan α = F/mg). Pushed, it induces a few mV; shorted, the induced current brakes it within a few swings (Lenz), open it swings on. |
| **Tab 4 departs from the plan**: the plan had the machine driven by the belt with the lamp switched on (the drive works harder) and free as a motor. Built instead: the machine on the supply, then the belt on and the drive's speed raised past the no-load speed (≈ 600 rpm): the current reverses, the supply takes energy | The lamp on the belt is already the Generator tab; what only one machine on the supply can show is the change of sign: motor below the no-load speed, generator above, regenerative braking. |
| **The Tempo is the controller's own** (0.01 … 1), as on the Stirling; the armature drawn at most 36° per frame, everything on it (dots in the coil, forces, sparks) from a record of the last turn per degree; the stroboscope flashes once a turn minus 0.15 rev/s (from 90 rpm), so the armature crawls | The machine runs at 600 rpm, faster than the frames; the readouts stay true and the HUD says "Bild verlangsamt". |
| **Instruments, not helpers**: the meters (moving coil, centre zero, damped 0.2 s, auto-ranging 1-3-10 from 1 mA / 1 mV), the oscilloscope (y–t: U white, I in copper; triggered per turn, or the swing's passage through the middle; time base ≈ 2.5 turns, 1-2-5 scales up at once, down after a while; phosphor fade), the lamp's glow (Planck at 580 nm into the bloom), the sparks | They are what the lecture shows; all switches off leaves the bare experiment, as on every page. |
| **Helpers**: Strom (`MotorCurrentDots`: dots along every conductor in the technical direction, their density the ammeter's needle; the coil's own current in the coil, reversing at the commutator), Kräfte (F⃗ on each side, D⃗ along the axis by the right-hand rule, F⃗ on the rod; red, on top), Magnetfeld (`MotorFieldLines`: closed loops through the magnet, faint yellow, radial across the gap or straight with flat poles, plus B⃗), Stroboskop | The plan's four; the dots in the colour `--current` (a copper hue) so they read as the scope's current trace. The page says they are not the electrons. |
| **The copper**: `MotorCopper` (140, 85, 60), metallic 0.8, smoothness 0.45, for the coil, the commutator, the slip rings, the rod and the bridge | Carlo's dark copper: the one warm metal, dull enough not to read as brass. |
| **The sparks** (`MotorSpark`): a burst of 2–9 additive dots (0.7–1.4 mm) thrown along the commutator's surface at both brushes, and a short light | The first version, more and larger, made a white blob in close views. |

Physics notes (tests in `Assets/Motor/Tests/EditMode`, 24, also with `dotnet test` as in section 11):
- Motor at 12 V, radial: no load 596 rpm at 0.12 A; the start peak 3.9 A; 90 % of the speed after 2.7 s. Under
  0.05 / 0.1 / 0.2 / 0.3 N m: 555 / 509 / 419 / 330 rpm at 0.36 / 0.63 / 1.16 / 1.70 A.
- Generator, radial, the drive set to 600 rpm with the lamp: 572 rpm, 9.1 V mean / 9.5 V rms, the lamp 4.2 W at
  ≈ 2460 K, the drive 5.3 W. Flat poles give about 30 % less. At 1000 rpm the lamp would take 9.6 W at 3000 K, so the
  Generator tab's drive slider stops at 800 rpm.
- Motor und Generator: 0 → 601 rpm on the supply; the belt on at 500 rpm brakes the machine; at 700 rpm the current is
  −0.33 A; at 900 rpm the machine runs at 826 rpm, −1.15 A, the supply takes 13.9 W, the drive puts in 20 W.
- Tested besides: the energy balances (electrical and mechanical, both field shapes, the lamp; the swing in every
  circuit) to 10⁻⁶; e and T from one k(φ); the no-load speed U/k̄; with slip rings a DC motor only rocks; the slip-ring
  generator's sine of amplitude N B A ω; the commutator rectifies; the swing's force balance, its reversal, B ℓ v, and
  the closed circuit's braking.

Scene: `MotorScene.unity` started as a file copy of the Stirling's scene (own GUID), the build profile *Web - Motor -
Release* as a text copy of the Bucket's (scene list, product name "Elektromotor und Generator", new productGUID,
version 1.0.0). Everything else comes from the menu steps (*Motor → 1 Build apparatus* keeps only camera, key light,
volume and snow). Own materials for copper, paints, dials, needle, scope screen and phosphor, lamp, sparks, dots, field
lines, arrows, label. `MotorBridge.SetCamera` exists only for screenshot tests (any camera pose from the page's
console).

The page (`motor/`): tabs Leiterschaukel (3 A, off, 1×, the forces), Gleichstrommotor (12 V, the brake fitted, 0.1×,
the forces), Generator (the lamp, slip rings, the drive at 600 rpm, off, 1×), Motor und Generator (12 V, running and
settled, the drive fitted at 900 rpm, the belt off, 1×); *Versuch*: Im Stromkreis [Netzgerät | Messgerät | Kurzschluss],
Stromstärke, Umpolen, Magnet umdrehen (swing); Spannung, Last (motor); Antrieb (0–800), Abnahme [Schleifringe |
Kommutator], Feld [Polschuhe | Flache Pole], Lampe (generator); Spannung, Riemen [Ab | Aufgelegt], Antrieb (0–1200)
(both); *Anzeige*: chips Strom, Kräfte, Magnetfeld, Stroboskop (not on the swing); toolbar pause, Neustart,
Einschalten / Ausschalten or Antrieb ein / aus (red primary, kept in step with the state), Anstoßen (swing only), Tempo
0.01 … 1, sound; the stage button "Bildschirm heranholen" (also a double-click); HUD per tab (Strom, Kraft, Auslenkung,
Induziert; Spannung, Strom, Drehzahl, Gegenspannung, Leistung; Drehzahl, Spannung effektiv or Mittelwert, Strom, Lampe,
Antrieb; Drehzahl, Strom (Motor / Generator), Netzgerät gibt ab / nimmt auf, Antrieb, Gegenspannung); a notice when the
motor stalls under load.


## 16 Galton-Brett: apparatus, physics, display (2026-12-05)

Built from `roadmap_plans/galton_plan.md` (local note) after Carlo's answers of 2026-12-05: **Bernoulli per pin with
drawn hops** for the lecture's tabs **plus a fifth tab "Echte Stöße"** with real collisions; **sound, off by default**;
on the start page **its own field "Statistische Physik" at the end, as 07** (not Mechanik 01). The plan's other
recommendations taken: p shown honestly as the model's parameter (no tilted board in the Bernoulli tabs), Neustart as the
turn-over, one red ball for "Ein Weg". Dimensions estimated.

Apparatus (`GaltonGeometry`; the board's coordinates in metres, x to the right, y up, the origin on the axle; the
Board object's local x-y plane, balls in z = 0): a board 0.52 × 1.00 m inside a cast-iron frame, standing on a column
behind it with its axle 0.64 m above the floor; black back panel, a glass front 4.4 mm in front of it. Pins Ø 2 mm in a
triangular lattice, 13 mm apart in a row, rows 11.26 mm apart, 4–32 rows; balls Ø 3 mm; n + 1 bins 13 mm wide (inside
4.1 balls), 30 cm tall, dark-steel dividers 0.6 mm thick standing right under the last row's pins; guide walls from the
hopper's neck to the outermost dividers, one spacing outside the outermost pins. The hopper: a funnel 13 cm tall,
40 cm wide at the top, its neck 6.2 mm, a slide under it (the gate). Under the bins a floor slide (it opens in the sample
tab), under that the bead rail (sample tab only). Scales on the glass: the bin numbers k under the bins, a count scale
(every 50 balls, from the packing) left of them. The pin field, the hopper and the walls depend on the rows: the bins
stay at the bottom, the field ends above them and the hopper sits above the field, so fewer rows leave the top of the
board empty (`GaltonBoardView` rebuilds them for every run).

| Decision | Why |
|---|---|
| **The lecture's model: a Bernoulli trial at every pin** (`GaltonPaths.Plan`), the decisions drawn first from a seeded PCG32 (`GaltonRandom`), then the motion drawn to match: the ball meets each pin on the side it comes from (35° ± 6° from the top), bounces off that side or rolls over the top (0.25 m/s) to leave at 40° on the other, and flies a parabola to the next pin's contact point; after the last row into its bin's mouth, then a drop onto its place in the pile and one small bounce | The statistics are exactly the binomial (tested by χ² with 2 × 10⁵ balls at n = 4, 16, 32 and p = ½, 0.3); the motion is a picture of them, as the page says. Cheap: 1800 balls in 0.2 s of CPU. The plan's "time per row √(2h/g)" holds within the rolls (tested). |
| **Balls wait rather than meet at a pin**: each pin is taken until 4 ms after the ball ahead left it; a ball arriving earlier waits at its previous pin, the first one in the neck | The plan's remedy for overlaps in a fast stream. The rate through the gate saturates near 75 balls/s at 16 rows. |
| **The pile is packed hexagonally** (layers of 4 and 3 balls, √3/2 d apart); a ball takes a free place in the lowest layer not yet full, chosen when it reaches the bin's mouth (in the order of arrival) | A layer is full before the next starts, so every ball rests on two (tested: no overlaps, inside the bin, the height after m balls as the smoothed layer formula). 403 balls per bin. |
| **The number of balls is capped by the bins** (`GaltonBoard.MaxBalls`): the fullest bin's expectation plus 2.5 of its standard deviations must fit; in hundreds, 100–3000 (16 rows, p = ½: 1800; 32 rows: 2500; skewed p: fewer) | The plan's 2000 at 16 rows didn't fit. The page's slider follows the cap the simulation reports. |
| **Real collisions** ("Echte Stöße", `GaltonMachine.StepFree`): 2D discs on round pins and the guide walls, restitution 0.6, Coulomb friction 0.3 **with the ball's spin** (a solid sphere: friction acts on the contact point's slip), a fixed step of 0.2 ms; no ball–ball collisions in flight; in the bin the same drop and packing | Without the spin, friction held balls balanced on the pins' tops (tan α < μ(1 + e)), where a real ball rolls off. A step moves a ball < ¼ of the contact radius at the largest speed (tested). Cheap: 1500 balls in 0.3 s CPU per 35 s simulated. |
| **What the collisions give**: a bell, **2.2–2.5 × as wide as the binomial** (32 rows: σ ≈ 6.9 against 2.83); the restitution barely matters (e 0.4 → 0.7: the same width); a tilt of 1° shifts the mean by ≈ 1.6 bins. With 16 rows or fewer the bell runs into the guide walls (balls rolling down them pile up in the outer bins), so the tab starts with 32 rows | Explored before the tab was written (pins 2–8 mm, e 0.2–0.8, μ 0.1–0.4): thicker pins and inelastic, rolling balls make it worse (balls run down diagonal channels). The plan expected "near-Gaussian, width depending on e": the width doesn't depend on e here, so the tab has a tilt slider and no restitution slider. The page says why it is wider: a real ball keeps its momentum, skips pins and rolls on in one direction. |
| **The turn-over** (Neustart, and any change of rows, p, balls, sample size, tilt while balls are on the board): the board turns half a turn about its axle (0.8 s), the balls run back into the new run's hopper (1.1 s, an animation in order of the bins, no physics), the other half (0.8 s); the new run's board (rows) is built while it stands upside down. A board with nothing released changes at once | How a real board is reset; it hides the reset honestly, and slider drags don't restart dozens of times (changes during a turn-over are taken at its middle or by one more turn). Real seconds, not the Tempo; the pause halts it. |
| **The sample tab** (`SampleMode`): samples of N balls (5–100) through the gate; when all have landed their mean becomes a bead (Ø 2.6 mm) dropped onto a column of the rail under its mean, then the floor slide opens and the sample falls into the drawer behind it (0.45 s); the hopper is refilled from there (it shows 1200 balls). The gate open = samples one after the other; "Eine Stichprobe" = one. The rail takes 43 beads per column; a full column stops the sampling (the page says so). **The rail is a magnifier**: its scale is stretched 4 × about n p, with its own numbers (`RailX`), so a column is 0.05 bins, the step of a mean of 20 | At the bins' scale a column was 0.2 bins and the means' bell (σ/√20 ≈ 0.45 bins, 6 mm) a tiny cluster in the start view (headless screenshots, 2026-12-05). The plan's tab: the pile far from the curve, the beads piling into a curve of width σ/√N (in the browser: 0.465 against 0.447 after 34 samples). The mean of N binomials is a binomial of nN / N, so the beads' distribution is known exactly; the curve over them is its normal approximation for the samples so far. |
| **Thousands of balls, instanced** (`GaltonBalls`): one icosphere of 80 triangles, `Graphics.RenderMeshInstanced` in chunks of 1023, no GameObject per ball; two materials, lit steel and a darker one for balls more than 3 layers under a pile's top and the hopper's heap but its top rows (they shade each other); the red ball by `Graphics.RenderMesh` with the shared `Marker`; no shadows from the balls | The plan's §4.2. URP's Forward+ (the PC renderer) lights instanced draws per pixel, so the spot reaches them without anything else. |
| **Steel, not chrome** (`GaltonBall`: 200/202/207, metallic 0.85, smoothness 0.62) | The plan's main risk: thousands of chrome glints bloom into a white mush. |
| **Light: one spot raking from the upper left, ≈ 12° to the board's plane** (2.3 m, 44°/22°, intensity 22), ambient 0.05, the rim light 1.2; the glass without environment reflections (only the light's highlights); frame cast iron, pins, dividers, funnel and gate dark steel | First from the front left: its mirror image in the glass bloomed in the picture's top left, the studio cubemap in the glass veiled the black panel in grey, the steel dividers and the funnel's neck read as white lines and a star. Raking, the balls catch highlights on their flanks and the mirror image falls far outside the picture. |
| **Helpers on the glass** (`GaltonGuides`, `GaltonPathView`, `GaltonNumbers`; `GaltonLines` lays ribbons flat in the board's plane, `Noir/Line` additive): Verteilung (the binomial as a tick in each bin at the height its count will reach for all the hopper's balls, the normal approximation dashed; over the beads the means' curve), Streuung (± √(N p_k q_k) bars), Mittelwert und σ (red: measured mean ± σ under the bins; grey: n p ± √(n p q); on the rail the means'), Ein Weg (a red ball now and then, or the one dropped by "Eine Kugel": its trace, the pins it touched as rings, its decisions written beside the field's top as it makes them, then k), Wege (C(r, j) above the pins of rows 0–12, the last three fading), Zählung (the count above each pile) | The plan's §4.3–4.5. Children of the board, so they turn with it; hidden during a turn-over. With collisions the curve is the binomial for p = ½, to compare, and the red ball's path has no decisions to write. |
| **The Tempo is the controller's own** (0.05 … 10), every frame `Time.deltaTime × factor` (at most 0.25 s simulated per frame, "lagging" beyond); **`SimulationTime` on an object of its own** | SendMessage calls a method on every component of its object: on WebBridge, `SimulationTime.SetTimeScale` also set Unity's time scale to the page's Tempo, which came out squared (0.1 ran at 0.01). The other simulations had this bug; since 2026-12-06 `SimulationTime`'s methods have names no command uses (section 10), so the own object is no longer needed but harmless. |
| **Sound** (`GaltonSound`, off by default): a click per pin contact (three tunings, at most 3 per frame), a duller tock per landing, a softer one per bead, and a looped rain of clicks that takes over above ≈ 60 contacts per second | The plan's §4.8; clips synthesised at the start (no `OnAudioFilterRead` on the Web). Not heard yet. |

Physics notes (tests in `Assets/Galton/Tests/EditMode`, 13, also with `dotnet test` as in section 11; 63 s in Unity,
30 s in .NET):
- Bernoulli: χ² against the binomial, mean and variance within their standard errors; the bin is the number of rights;
  Pascal's numbers sum to 2^row; the drawn paths touch each pin on its contact radius, never come closer to one, never
  jump, stay inside the guide walls and enter their bin between the dividers; no two balls at a pin within 4 ms.
- The pile: no overlaps, inside the bins, the heights; the cap keeps the fullest bin within its capacity for 4–32 rows
  and p 0.1–0.5; the hopper holds every capped number (3169 places).
- Samples: means of 20 scatter with σ/√20 (10⁴ samples, within 3 %); the sample mode records a mean per sample, its
  beads lie under their means, the bins hold only the running sample; the same seed gives the same run.
- Collisions: the energy (with the spin) never grows; no ball inside a pin; 32 rows: symmetric, wider than √(n p q) by
  more than 1.5, more than 45 % in the middle third; a tilt of 1° (right side up) moves the mean left by more than half
  a bin.

Scene: `GaltonScene.unity` started as a file copy of the Stirling's scene (own GUID), the build profile *Web - Galton -
Release* as a text copy of the Bucket's (scene list, template scene, product name "Galton-Brett", new productGUID,
version 1.0.0). Everything else comes from the menu steps (*Galton → 1 Build apparatus* keeps only camera, key light,
volume and snow). Own materials only for glass, scale, balls (steel, deep, bead), the guide and path lines. Meshes:
`Ball` (the icosphere) and `CountScale`; pins, dividers, walls and funnel are built at run time.

The page (`galton/`): tabs Galton-Brett (16 rows, 1800 balls, 1×, Verteilung and Ein Weg), Reihen (8 rows, 500 balls,
Wege and Verteilung), Schief (p = 0.3, 1500 balls, 2×, Verteilung, Mittelwert und σ), Stichprobe (samples of 20 at 60
balls/s, 2×, Verteilung, Mittelwert und σ), Echte Stöße (32 rows, 1500 balls, 2×, Verteilung); *Versuch*: Kugeln (up to
the cap), Zufluss, Reihen, Wahrscheinlichkeit rechts, Kugeln je Stichprobe, Neigung des Bretts, as the tab needs;
*Anzeige*: chips Verteilung, Ein Weg, Wege, Mittelwert und σ, Streuung, Zählung (each tab those that can show
something); toolbar pause, Neustart (the turn-over), Loslassen / Anhalten (red primary, kept in step with the gate),
Eine Kugel / Eine Stichprobe, Tempo 0.05 … 10, sound; one stage button whose close view follows the tab (Carlo,
2026-12-06: one button, not one per view, so the stage doesn't fill up with controls): the top rows of pins in
Galton-Brett and Reihen ("Nägel heranholen"), the bins with mean and σ in Schief and Echte Stöße ("Fächer
heranholen"), the bead rail in Stichprobe ("Perlen heranholen"). A double-click brings close what it points at
(`SetViewAt`; Carlo, 2026-12-06: in the first two tabs the statistics could not be brought close): on the pin field
the pins around that spot, below it the bins (in the sample tab the rail); the next double-click goes back. In a close
view a drag slides the view over the whole board (pan) instead of orbiting, so pins and statistics are one drag
apart; HUD Kugeln,
Mittelwert, Standardabweichung (with the expected), Fehler des Mittelwerts, Weg der roten Kugel; in the sample tab
Stichprobe, Stichproben, letzter Mittelwert, Streuung der Mittelwerte (with σ/√N), Mittel der Mittelwerte; notices for
the turn-over, a full rail, lagging.


## 17 Hertzscher Dipol und Lecher-Leitung: apparatus, physics, display (2026-12-06)

Built from `roadmap_plans/dipole_plan.md` (local note) after Carlo's answers of 2026-12-06, all the plan's
recommendations: **E white, B faint yellow** (the Kreisel's L), each its own chip; **the Hertzian dipole in Abstrahlung**
(the textbook picture) **with a switch to λ/2**, the kit's λ/2 dipole everywhere else; **"etwa eine Milliarde Mal
langsamer"** in the text, the real frequency in the HUD, a Zeitlupe in cycles per second instead of a Tempo; **wave
fronts in the equatorial plane as a chip**; **the Lecher line as the fourth tab**; **no sound**. Dimensions estimated.

Apparatus (`DipoleSceneSetup`; y up, the bench along x, its front towards −z): a black bench 5 m × 0.9 m, its top at
0.78 m, on cast-iron legs. The transmitter at x = −0.6 m: a black box 24 × 14 × 18 cm with a tuning dial, a red pilot
lamp (lit while it is on) and "434 MHz" on a dark-steel panel; behind it a mast and an arm hold the feed block, the
dipole's feed point at 1.14 m: two chrome rods of λ/4 = 17.3 cm (the model's h; a real λ/2 dipole is shortened to
resonance), or for the short dipole two 3 cm rods with steel balls on their ends (Hertz's oscillator: the balls' capacity
makes the current uniform). The receiver: the same λ/2 dipole with a bulb at its feed (on the transmitter's side), on an
axle along the line of sight from a bearing on a stand behind it; an angle scale with a tick every 15° and a red pointer.
The reflector: a dark plate 0.9 × 0.7 m, 3 mm, on two cast-iron feet, its front face at the set distance. The Lecher
line: a socket on the transmitter's right side with the coupling loop's short (s = 0), two steel wires Ø 2 mm, 4 cm
apart, 12 cm above the bench, 4½ half-waves long (1.554 m) to an insulating end post; a sliding short bar with a bulb
in its middle and a handle; a lamp carriage (an insulating block on two spring contacts, the bulb across the wires);
a black ruler on the bench in front with a tick per centimetre and numbers every 10 cm. The controller shows what the
tab needs (the dipole or the coupling loop and line; the receiver; the plate).

| Decision | Why |
|---|---|
| **Closed forms** (`DipolePhysics`, `Antenna`): the Hertzian dipole exactly; the thin linear antenna with a sinusoidal current by Schelkunoff's closed form (R₁, R₂ to the rods' ends, r to the feed), near field included; SI, e^{−iωt} | The plan's §3. Exact for that current everywhere off the wire; tested against the vector potential integrated numerically and against Maxwell by finite differences, not only against the textbook. |
| **Field lines = contours of the stream function** Ψ = ρH_φ/(−iωε₀) (E = ∇Ψ × φ̂/ρ, from Ampère in free space), drawn per pixel by `Noir/DipoleField` (Assets/Dipole/Shaders): the levels at the half-integers of Ψn · 3 (Ψn = Ψ over its far-field amplitude on the equator), a constant width in pixels (fwidth), faded where they crowd closer than about two pixels | No seeds and no integration: the loops close and detach by themselves, and equal steps of Ψ are equal steps of flux, so the density is the field strength (in the 3D sense: per surface of revolution). Half-integer levels leave out Ψ = 0, which is the whole axis and the separatrix (a line drawn along the antenna). The plan's custom-shader idea; the HLSL mirrors `Antenna.PsiNormalised`, which the tests check against the exact fields. |
| **One fixed vertical plane through the bench's line of sight** (4.6 × 1.6 m from the bench top), faded when seen edge-on, plus the transmitter's equatorial plane (5.2 m square, fronts only) | The plan suggested several meridian half-planes; one plane through all sources and the receiver is the picture of the lecture and stays a plane in the room (not one turning with the camera). From above it is edge-on, which is when the equatorial plane takes over. |
| **The phase in cycles, slowed** (`cyclesPerSecond` 0.1 / 0.2 / 0.5 / 1; 0.5 at the start, 8.7 · 10⁸ slower); **switching** as a smoothstep envelope over one cycle (`Envelope`: four events, older ones folded in once their front is 12 wavelengths out; the time rebased every 32 cycles for the shader's floats) | Einschalten shows the field spreading from the antenna at c, with none ahead of its front; Ausschalten lets the last wave detach and leave. For the Hertzian dipole exact (a point dipole with any p(t): Ψ = sin²θ [p(t_r)/r + ṗ(t_r)/c]/4πε₀); for λ/2 each of the three contributions (feed, two ends) with its own retarded switching, the ends h/c later: exact in the steady state, a model while switching. Abstrahlung starts switched on just now. |
| **With the reflector no field lines**: the image dipole (opposite current, mirrored) makes the field non-axisymmetric, so there is no stream function; Stehende Welle shows **Feldstärke** instead: \|E\| from both sources (each E from its own Ψ's derivatives), the far field's 1/r compensated | A departure from the plan ("the field lines standing"): contours of Ψ₁ − Ψ₂ would not be field lines. The glow shows what the tab is about: antinodes flashing in place, nodes dark planes parallel to the plate. The page says why the lines are missing. |
| **B as ⊙ / ⊗** on a 10 cm grid in the plane, the size ∝ √\|B\| (1/r compensated), the sign as seen from the camera (B ⊥ the plane by symmetry, also with the image); ρH_φ from ∂Ψ/∂t | The textbook's way of drawing B between the E loops; it also shows that B is a quarter period from E in the near field and in phase far out. Unity is left-handed: φ̂ = (−Δz, 0, Δx)/ρ in its coordinates. |
| **Receiver**: the open-circuit voltage by the induced-EMF method, ∫ E · û w(s) ds over the rods with the receiver's own current shape; the lamp matched to its 73 Ω (a resonant, slightly shortened dipole); each source's wave with its own arrival delay; the filament (rated 30 mW, 2500 K) ∝ T⁴, τ = 0.1 s **in real time** | cos² of the angle and 1/r² far out come out of it (tested), the near field's deviation too. At 0.5 W radiated: 20 mW at 0.4 m, 3.9 mW at 1 m, 1.6 mW at 1.6 m, so the lamp spans bright to barely glowing; the visible brightness falls much faster than the power. The filament's 0.1 s are not stretched (they would be three years). |
| **Lecher line** (`LecherLine`): a transmission line in air (Z₀ = (η/π) arcosh(D/2a) = 442 Ω), 0.05 Np/m, fed at the loop's short by an EMF behind 60 Ω, ended by the bar (Γ = −1) or open (Γ = +1); the lamps don't disturb it and are calibrated to their rating (50 mW) at ℓ = λ; **steady** (the tab hides Einschalten) | Resonances at ℓ = n λ/2 about ± 1.5 cm wide (the bar's slider moves in 5 mm), nodes deep but not black (4–5 % of the antinodes' voltage). The wires are 4½ half-waves long, so the open line resonates too. With Q ≈ 90 the line would ring up over dozens of slowed cycles: shown steady. The HUD gives the frequency but not λ (measuring it is the tab's point; the state carries `nodeSpacing`). |
| **Spannung und Strom** (`DipoleLecherView`): one strip 10 cm over the wires, U white and Z₀ I copper (the Elektromotor's scope colours), each its envelope (dashed) and its value now | One scale for both: in a travelling wave they would coincide; in the standing wave their antinodes alternate by λ/4. |
| **Abstrahlcharakteristik** (`DipolePattern`): the power pattern (sin²θ, or [cos(π/2 cos θ)/sin θ]²) as a surface of revolution, 0.5 m on the equator, `Noir/LightShaft` (fades at its silhouette), and its outline in the plane | A "doughnut" that reads as a volume without hiding the lines; the λ/2 dipole's is visibly narrower. |
| Light: one soft spot from the front left above (34 at 3.4 m, 64°/34°), rim 1.4, ambient 0.04; **no snow**; the bench and the plate dark; chrome only on the antennas' rods | A long flat bench (plan §4.6); the field is self-lit and carries the picture, snow in it read as noise (by analogy with Newtons Eimer, not tried). The plan's §8: chrome on small parts blooms; the thin bright rods are the exception worth testing. |

Physics notes (tests in `Assets/Dipole/Tests/EditMode`, 15, also with `dotnet test` as in section 11):
- λ/2: R_rad = 73.08 Ω ((η/4π) Cin 2π); the Hertzian dipole's 80π²(ℓ/λ)² (within the 0.07 % of η ≠ 120π). The
  time-averaged Poynting flux through spheres of 0.3, 0.7, 7 and 70 m is the radiated power to 10⁻⁵, for both.
- Maxwell by finite differences (div E, both curls) to 10⁻⁶ at 30 points off the antenna, down to 2 cm from a rod's end;
  H against the vector potential integrated numerically to 10⁻⁷; ρH_φ → I(z)/2π at the wire (Ampère); E = ∇Ψ × φ̂/ρ and
  E · ∇Ψ = 0 at every phase; the time-domain Ψn steady equals the closed form; switched on, nothing beyond r = c t.
- Far field ∝ 1/r with the pattern; on the axis only a longitudinal field ∝ 1/r² (λ/2: relative h/r).
- Receiver at 20 λ: P(α)/P(0) = cos²α within 10⁻³, dark at 90°, 1/r², the effective length λ/π within 1 %.
- Reflector: tangential E zero on the plane (10⁻⁹), nothing behind it; at 12 λ from the transmitter the nodes lie at
  n λ/2 from the plate within 2 mm, the first maximum λ/4 in front.
- Lecher: nodes λ/2 apart within 1 mm, c = λ f from them within 0.2 %; voltage node and current maximum at the bar,
  the opposite at the open end; the bar lamp peaks at ℓ = λ/2, λ, 3λ/2, 2λ within 2 mm.

Scene: `DipoleScene.unity` started as a file copy of the Stirling's scene (own GUID), the build profile *Web - Dipole -
Release* as a text copy of the Galton-Brett's (scene list, template scene, product name "Hertzscher Dipol und
Lecher-Leitung", new productGUID, version 1.0.0). Everything else comes from the menu steps (*Dipole → 1 Build apparatus*
keeps only camera, key light, volume and the snow, which it switches off). Own materials for the plate, bulbs,
filaments, pilot lamp, print, the field (two: plane and equatorial plane), the pattern, the lines and the labels.
`DipoleViews` is re-added by *3 Use web bridge* on every run, so its poses come from the script.

The page (`dipole/`): tabs Abstrahlung (the short dipole switched on just now, Feldlinien), Polarisation (the receiver at
70 cm, Feldlinien), Stehende Welle (plate at 1.4 m, receiver at 0.9 m, Feldstärke), Lecher-Leitung (the bar at 69 cm, the
lamp at 50 cm, Spannung und Strom); *Versuch*: Dipol [Kurz (Hertz) | λ/2]; Drehung des Empfängers (0–180°), Abstand;
Spiegel, Abstand des Spiegels, Abstand des Empfängers; Ende der Leitung [Bügel | Offen], Bügel, Lämpchen (5 mm steps);
*Anzeige*: chips Feldlinien, Feldstärke, Magnetfeld, Wellenfronten, Abstrahlcharakteristik, Spannung und Strom (each
tab those that can show something); toolbar pause, Neustart, Ausschalten / Einschalten (red primary, kept in step with
the state; not on the Lecher line), Zeitlupe (0,1 … 1 /s); the stage button "Von oben" (also a double-click; not on
the Lecher line, Carlo 2026-12-06: out of place there, the line has no field to see from above); HUD
Frequenz, Wellenlänge, Zeitlupe ("8,7 · 10⁸-fach"), Sender; Lampe (mW, % of parallel), Drehung (with cos²), Abstand (in
λ); Lampe, bis zum Spiegel (in λ), Spiegel; Lämpchen and Bügel (mW with their positions), Frequenz.


## 18 Kugelstoßpendel: apparatus, physics, display (2026-12-10)

Built from `roadmap_plans/cradle_plan.md` after Carlo's answers of 2026-12-10, all the plan's recommendations: **an
automatic Zeitlupe at each impact** (a switch in every tab, on in Zeitlupe); **same-size balls of other materials**
(aluminium, Hartmetall, lead; all grey); **one lead ball** as the inelastic case, no restitution slider; **the Abklingen
tab only if the tests show the drift** (they do, below); a **linear contact law in the tests only**; **no magnified
inset** of the contact; **the snow frozen** in the Zeitlupe; **no air track**; **sliders + Loslassen** (no dragging);
**sound, off by default**; on the start page **Mechanik 01**, the rows after it renumbered. Dimensions estimated.

Apparatus (`CradleSceneSetup`; y up, the row along x, the balls swinging in the x-y plane at z = 0): a black base plate
62 × 40 cm on four cast-iron feet (a large surface in the spot stays black), two inverted-U ends of dark-steel tube (the
plan's LectureSteel bloomed into a white streak on the top bar under the spot), the top bars along the row at z = ±15 cm with their axes at 53 cm, the pivot line; seven hooks, each a pivot turned about z by
θ carrying its ball (Ø 40 mm, an icosphere of 5120 triangles in `CradleChrome`: the shared chrome's colour, smoothness
0.93 instead of 0.85, so the spot's highlight is a small point; with 0.85 every ball in the pool was a blown white disc
with a halo, the plan's "five white stars"), an eyelet and the bifilar V of two
dark-steel wires 0.6 mm thick from clamps on the bars (rigid in the pivot's frame, so they never need updating); 2–7
balls hang centred, pivots one diameter apart (touching) or 1 mm more (gaps). Behind the outer balls two black scale
arcs (radius 42.6–46.2 cm about the outer hook, just beyond the ball's bottom; a tick every 5°, numbers every 10°) on
posts, moved with the row. The bench oscilloscope (the Verbrennungsmotor's housing) stands on the right, turned to the
start view.

| Decision | Why |
|---|---|
| **Each ball a physical pendulum** (`CradleModel`): θᵢ about its own pivot line, I = m (L² + 2/5 R²), L = 40 cm; gravity, air drag (C_d 0.47) and the neighbours' contact forces along the line of centres as generalised torques; positions in 2D | The plan's §3. Contacts away from the bottom (two sides released, the decay) stay exact. |
| **Hertz + Hunt–Crossley** (`ContactLaw`): F = (4/3) E* √R* δ^{3/2} (1 + α δ̇), α calibrated per pair so the restitution at 1 m/s is the material's (steel on steel **0.98**, Hartmetall 0.97, aluminium 0.85); one dimensionless collision calibrates α, since e depends on α v alone | Hunt–Crossley makes e fall with the speed (steel: 0.996 at 0.2 m/s), as for real balls. The plan named 0.95: with it a touching row lost 14 % of its energy per impact and swung together after 9 impacts, like Hutzler et al.'s sand-filled boules (Fig. 14: ≈ 10 collisions); hard chrome steel is less lossy. 0.98 gives the plan's "dozens of swings". |
| **Lead: Thornton's elastic-plastic contact** (`ContactMemory`: the largest overlap, the dent δ_p, the unloading stiffness from the flattened radius R_p); yield pressure 60 MPa (hard lead, rate-hardened), tuned to e ≈ 0.2 | No fallback needed. At 1 m/s on steel: e = 0.19, 552 µs, 0.54 kN, 0.29 mm deep; the dent stays (the next contact begins δ_p later). |
| **Two time scales in one RK4** with the step chosen before each step: 0.5 ms while all pairs are apart; an approaching pair at most half its time to contact (from the closing speed and acceleration); in contact 1/300 of the local period at the turning point (Hertz: dF/dδ where the contact's energy would stop it), up to 1/40 for touches below ≈ 1 cm/s; plastic memory updated only between steps | ≈ 300–500 steps per impact, ≈ 4000 steps per simulated second over the decay (8.7 ms CPU per simulated second in .NET); the gentle touches of a row swinging together would cost ten times more at 1/300. |
| **The Zeitlupe** (`SlowMotion`): f = clamp(g / (|v| τ), 8 · 10⁻⁵, 1) over the pairs approaching or parting faster than a tenth of the release speed, f_min while a contact that began that fast presses; τ = 0.05 s; f falls at once and rises at most by e per τ | The gap shrinks exponentially in real time: the swing brakes over its last ≈ 5 cm, the contact runs 12 500 × slower (120 µs → 1.5 s), the run-up as smooth as the braking. With gaps each two-ball collision brakes anew: separate clacks. Real time is the Tempo's: at Tempo 0.5 all of it takes twice as long. The touches of a row already swinging together don't start it. |
| **Impacts** (`CradleTally`): from the first contact closing faster than a tenth of the release speed (at least 2 cm/s; the touches of a row swinging together are not impacts: with 2 cm/s the headless check counted 525 in 100 s instead of ≈ 160) until no contact presses (> 1 N) for 0.1 s (with 20 ms the row, broken up after a few swings, gave two or three impacts per half swing); per contact its longest single contact, the peak force, the largest overlap, each ball's velocity as its last contact opened (later the swing changes it), the energy lost | With gaps the whole sequence of two-ball collisions is one impact. A storage record of all contact forces for the oscilloscope (`CradleRecord`, thinned when full). |
| **Lifting is drawn** (0.8 s), every change of balls, angle, lift, contact or material builds a new row and lifts it; Loslassen releases | A held row: nothing swings until the red button, as in the lecture. Presets lift at once; Abklingen starts released. |
| **The oscilloscope** (`CradleScope`): one trace per contact in lanes from the top, F₁₂ …; the time base from the expected duration at the trigger (Hertz's contact time, the pulse's way, the gaps' flights; 1-2-5 per division), widened if the impact runs longer; the force scale from the peak | Touching: overlapping humps along the row in ≈ 0.3 ms; gaps: four separate humps a millisecond apart. In the Zeitlupe the trace is written as slowly as the impact runs. |
| **Helpers** (`CradleArrows`, `CradleEnergyBars`, Noir/Line on top): Impuls white at each ball (0.26 m per kg m/s, a little above the centre), Kraft red pairs at each contact (4 kN → 3 cm, the pair staggered ±3 mm about the line of centres, smaller heads; at the plan's 6 cm the arrows of two contacts crossed inside the ball between them), shown from 13 mm (forces 9 mm) and hidden below 9 mm (6 mm) (the Elektromotor's lesson); Energie: under each hook potential (grey) and kinetic (white), red between the hooks for the contact, the total at the right with a tick at the release's energy (scale: the release's energy 6.5 cm) | The plan's §4.5. The small residual velocities are in the HUD as numbers. |
| **The snow's pace** = Tempo × Zeitlupe (capped at 2): it stops in the air during an impact | The plan's second picture: balls frozen mid-clack under hanging flakes. |
| **Sound** (`CradleSound`): a synthesised clack per impact (loudness ∝ √speed), with gaps a rattle of one click per collision at their real spacing (at the Tempo), lead a dull knock; in the Zeitlupe one clack an octave and more lower | No `OnAudioFilterRead` on the Web. |
| Light: one spot from above, slightly in front (5 at 1.7 m, 44°/20°; 9 blew the highlights out), rim light 0.8 below the horizon (1.4: a warm star at every contact, where two chrome spheres mirror it), ambient 0.05; camera 0.88 m at FOV 45 (the scenes' 60 made the row small), yaw −15°, pitch 11° | Plan §4.2. The bloom stars on the chrome are the main risk; first to look at. |

Physics notes (tests in `Assets/Cradle/Tests/EditMode`, 15, also with `dotnet test` as in section 11; ≈ 2 s):
- Two steel balls at 1.025 m/s: contact 120.1 µs (Hertz 120.1), δ_max 41.82 µm (Hertz 41.82), peak 4.13 kN, contact
  radius 0.65 mm; momentum and energy through the impact to 10⁻⁶; halving the small step changes the outgoing
  velocities by < 10⁻⁴. Aluminium–steel 120 µs, 2.1 kN; Hartmetall–steel 116 µs, 5.7 kN.
- Free swing at 30°: the period 1.2914806 s, the physical pendulum's (elliptic integral) to 10⁻⁶.
- Gaps (1 mm), e = 1: n in, n out for n = 1 … 4, residuals < 2 · 10⁻⁴; aluminium at the end bounces back with
  −0.488 v and sends out 0.512 v, the two-ball formulas to 10⁻³; Hartmetall sends out 1.33, 0.44 and 0.14 v.
- **Touching, Hertz, e = 1, one in**: v/v_in = −0.071, −0.030, −0.015, 0.127, 0.989 (the last ball 97.8 % of the energy;
  the impact 304 µs). Herrmann & Seitz (1982) found balls 1–3 backward and ball 4 with about 12 % of the momentum
  (as quoted by Hutzler et al. 2004); Hinch & Saint-Jean: two balls leave forward for N = 5. Two in: −0.11, −0.04, 0.21,
  0.80, 1.14. Linear springs of the same contact time: −0.13, −0.08, −0.03, 0.30, 0.94 (88.8 %): the law decides.
- **The decay** (touching, one ball at 30°, the calibrated damping, air drag): half the energy in the common swing
  after 14 s (≈ 22 impacts), 84 % after 60 s, 93 % after 120 s; what is left is ≈ 1/5 of the energy, the common mode's
  share at the start (Hutzler et al.'s measured θ_final = θ₀/N), less the air's. The energy falls by ≈ 6 % in the first
  impact. So the Abklingen tab stays. Not compared with the lecture's cradle (no video).
- Energy never grows (10 s with dissipation); the same settings give the same run, bit for bit.
- The Zeitlupe: the first impact 5.2 s of real time after the release (0.35 s simulated), 12 500 × slower at the
  slowest, 4.4 s real from its first contact to its end; a quarter swing later at real time again.

Scene: `CradleScene.unity` started as a file copy of the Stirling's scene (own GUID), the build profile *Web - Cradle -
Release* as a text copy of the Hertzscher Dipol's (scene list, template scene, product name "Kugelstoßpendel", new
productGUID, version 1.0.0). Everything else comes from the menu steps (*Cradle → 1 Build apparatus* keeps only camera,
key light, volume and snow). Own materials for the other balls (aluminium, Hartmetall, lead), the scale, the scope's
screen, graticule and phosphor, the arrows, the bars and the label.

The page (`cradle/`): tabs Kugelstoßpendel (one lifted, Impuls), Zeitlupe (Zeitlupe on, Impuls and Kraft, [Berührend |
Mit Spalt]), Andere Kugel (aluminium at the end, Energie; [Aluminium | Stahl | Hartmetall | Blei], [Außen | Mitte]),
Abklingen (released, 5×, Energie); *Versuch*: Links gehoben, Rechts gehoben (0–4), Kugeln im Gestell (2–7), Auslenkung
(10–45°), Kontakt, Andere Kugel, Platz, Zeitlupe beim Stoß [Aus | Ein], as the tab needs; *Anzeige*: chips Impuls,
Kraft, Energie; toolbar pause, Neustart (lifts again), Loslassen (red primary, greyed while the balls swing), Tempo
0.05 … 1 (Abklingen up to 10), sound; the stage button "Stoß heranholen" (also a double-click, which also brings the
oscilloscope's screen close); HUD per tab (Stöße, Nach dem Stoß in % of the incoming speed, Zeitlupe as "12 500-fach
langsamer"; Stoßdauer, Größte Kraft, Größte Eindrückung; Energieverlust; Energie in % of the start, davon Gleichtakt,
Zeit); a notice when the device can't keep the Tempo.


## 19 GINIX-Experiment: apparatus, physics, display (2026-12-11)

Built from `roadmap_plans/ginix_plan.md` (Carlo's wish, roadmap 3.50; beyond the lecture): the holographic imaging
endstation GINIX at P10, PETRA III, as **a visualisation, not a research tool**. Carlo's decisions (plan, top): the two
planes' pictures on monitors in the scene, lattice and object each switchable and movable along the beam, the tiger
(`~/Pictures/tiger_safe.png`, AI-generated, safe to publish) or one's own picture, materials and thicknesses adjustable,
8 keV, KB focus or waveguide as a switch, the detector fixed (an input field within ± 0.1 m), a window of 2048² binned
pixels, a parameter screen, the carpets as a tab; title "GINIX-Experiment", sub-headline "Röntgenholographie", tag
"Röntgenoptik". The plan's open questions taken as recommended: **one tab "Talbot-Teppich"** with the mode as a switch,
**no photon noise**, **only one order** (the lattice upstream), **no sound**; the source sizes KB 300 nm,
waveguide 20 nm FWHM. Dimensions estimated. **The instrument's figures** (Carlo, 2026-12-12): 6.0–13.8 keV; KB focus
≈ 200–300 nm; waveguides down to below 10–50 nm. The energy is limited to that range (`GinixSetup.MinKeV/MaxKeV`); the
two source sizes lie within theirs and stayed, no longer marked as estimates.

Apparatus (`GinixSceneSetup`, `GinixLayout`; y up, the beam along +x at 1.4 m, the focus at x = 0, so x is the distance
from the source): the KB mirrors' vacuum tank (Ø 45 cm, black: a large surface) with a snout to the exit window just
upstream of the focus, the beam pipe from the dark; the waveguide on a vertical slide above the focus (driven in with
the switch, ≈ 1 s); two dark-steel rails beside the beam from the focus to 4.7 m (the lattice's behind, the object's in
front), each stage a carriage with a post and an arm reaching to the beam, the chip driven out sideways when switched
off; the lattice a 6 mm silicon chip with the mesh in a 1.2 mm window (one period as a texture, repeated, mip-mapped),
the object a 5 mm frame with a membrane carrying the picture at its real width; the flight tube (Ø 20 cm, matte) from
6 cm behind the farther stage (at least 0.32 m) to the detector, on saddles that slide with it; the detector housing on
its stand at 5.23 m; a desk with three 22-inch monitors in the start view's foreground right (placed by projecting the
view: all three screens between the middle and the right edge, below the beam's line). No logos, the names only in the
page's text; snow **on trial** since 2026-12-15 (Carlo: "everywhere", to decide later; it was off as in the Dipol):
the inherited systems fill an ellipsoid round endstation and desk (≈ 40 m³, 40 flakes/s), copies "Snow (bench)" one over
the bench (≈ 6 m³, 12/s), the flake glowing faintly (`GinixSnowflake`, 0.1) as in the Foucault (`GinixSceneSetup.Snow`).
To look at: a flake right before the camera in the close views is a soft blob (the Foucault's starfield).

| Decision | Why |
|---|---|
| **The lattice: a port of the carpet repo** (`GinixLattice`: one period propagated with a periodic FFT, the separable mesh u = t_str + c S(x) S(y), the resolution as a filter per factor, the sampling rule n ≥ 2g/resolution in [2048, 16384], the visibility through a gap's middle, the Talbot positions) | Exact and cheap (1D FFTs); tested against `carpet.py`'s own numbers to 10⁻⁶ (visibilities at both geometries, 8 and 10 keV, three source sizes) and 10⁻⁷ (image pixels). |
| **The object's path** (`GinixHologram`): u·o = u + u(o − 1); u alone to the detector exactly and periodically; u(o − 1) on a grid of 1024² over the window projected to the object plane, a zero-padded 2D FFT over z_eff(O → D); the detector records \|U_D\|² (exact, separable) + 2 Re(U_D* V) + \|V\|² (on the grid, blurred by the grid cell and the projected source) | The plan's §3. No seams from cutting the periodic lattice; the grid is padded (up to 2048, the object tapered across the outer half of the padding) only where the object reaches the window's edge. Tested against a brute-force propagation of u·o on the grid (10⁻⁵) with a whole number of periods in the window, where P[u] on the grid equals the 1D field (10⁻⁹). |
| **Fresnel scaling checked independently**: source → plane 1 → plane 2 → detector in 1D with TF propagators against direct Fresnel integrals of the spherical wave | Both ways to 2 · 10⁻³ in intensity (a test, not the simulation). |
| **The grid cell is the pixel** of the pictures (2 × 2 binned pixels: 60 µm at the detector); the visibilities on the parameter screen use the physical pixel 3.76 µm, as the carpet app reports them | 2048² would cost four times as much; the monitors show ≈ 600 px anyway. The numbers stay comparable with Carlo's app. |
| **The object plane's intensity** = the lattice's exact (blurred) intensity × the pixel's mean of \|o\|²; the phase view shows **arg o, the object's own phase** (without the object: the lattice's field) | A pixel across a pure phase edge would otherwise darken (\|mean o\|² < 1): the carbon tiger has to stay invisible in its plane. arg(u·o) wrapped where the lattice's 0.84 π met the tiger's phase and read as noise. |
| **Materials** (`GinixMaterials`, a generated C# table from xraylib 4.3, `Tools/make_materials.py`, 5–20 keV in 0.1 keV): Si, Au, Ta, W, Ni, C, polystyrene; log–log between table points | A C# table instead of the plan's text asset: the physics assembly runs without Unity in the tests. The page's energy slider moves in 0.1 keV, so the edges stay steps. |
| **The tiger's defaults, tuned on images** (plan §9 recommended Ta 0.6 µm, 0.3 mm): **1 mm wide** in every tab; **Objekt: carbon 3.4 µm** (≈ 1 rad, 0.3 % absorbed); **Gitter und Objekt: tantalum 2 µm** (3.3 rad, 42 %) | 0.3 mm filled a sixth of the 1.77 mm field of view. Ta 0.6 µm absorbs 15 % and is plainly visible in its own plane, against the tab's lesson; carbon is invisible there and draws a sharp hologram. Behind the real lattice (0.84 π, visibility 0.9) a weak object vanished in its pattern; 2 µm of tantalum stands out on both monitors. |
| **Event-driven, stepped computation** (`GinixController`): a change marks the pictures dirty; while a slider is held a 256² preview at once (21 ms in WebAssembly); otherwise the full grid as an enumerator run within 18 ms per frame, a newer change restarting it | WebGL has no threads; the full picture takes ≈ 0.35 s of CPU in WebAssembly (0.2 s in .NET), so a frame never stalls. The carpet likewise (384 × 512, 0.15 s). |
| **The carpet tab** (`GinixCarpet`): the carpet repo's two modes, a column per position (four FFTs per column instead of eight: the filter is real and even, so every factor comes from S_f and (\|S\|²)_f); **a strip of four periods** across, resolved by the physical pixel; its 2D pattern at the marker on the right monitor; the preset the carpet notes' second geometry (lattice 1.733 m, the object plane scanned to 5.2 m: the first Talbot order at 2.761 m, as `carpet.py`) | The window holds 1178 periods per metre of z_L (2041 at 1.733 m), far too many to see; the strip is what a textbook carpet shows, and the monitors state it. |
| **The carpet in the beam** (`GinixCarpetSheet`, `Noir/GinixSheet`): a sheet in the vertical plane through the axis, a column at each object position, spanning the cone; **stretched across** by the stated factor ("quer 510-fach gedehnt") | A departure from the plan's "true geometry": the strip is a wedge with its apex at the source, the same shape as the cone, so stretched it fills the cone exactly; unstretched it would be 80 µm wide. Along z it is true. |
| **Monitors** (`GinixMonitors`, `Noir/GinixScreen`): R8 textures, the white at 0.8; contrast at the 0.5/99.5 % percentiles (the object plane's intensity from 0, so a phase object stays white); a scale bar drawn into the picture, its label and the captions in TMP beside it; the parameter screen (`GinixParameterScreen`) in two monospaced columns (`<mspace>`), a changed value brighter for 1.6 s | Plan §4.4–4.5; a white monitor is the failure mode (the Kreisel's disk). |
| **Light**: a hard spot from above on the stages (22°, 6 at 1.6 m, from slightly downstream), a weaker one on the detector, a soft one on the desk; rim 1.1; camera FOV 45°, the near clip plane at 2 % of the distance to what it looks at | The first spot (34° from upstream) turned the tank's end into a white drum, the second (28°) the tube's start. The close views go down to millimetres in a 6 m scene. |

**Round 1, Carlo's look** (2026-12-11, three screenshots; "Nice!"): in front of the monitors a drag now **pans along
the row of screens** (`OrbitCamera.SetPan`, a box round the three screens) instead of orbiting; the toolbar's close view
is named after what it brings close (**Objekt**, in Gitter and Talbot-Teppich **Gitter**; it was "Probe"); **the carpet
in inferno**, as in Carlo's carpet app (`GinixInferno`, matplotlib's table, on the monitor through `_RGB` in
`Noir/GinixScreen`, its plot, lines and marker grey; the sheet in the beam likewise: a colour accent Carlo asked for);
"Eigenes Bild …" lost its dots (they wrapped under the button); the panel's parameter sets are **cards with a heading**
(Strahl, Gitter, Objekt, Objektebene, Teppich, Detektor; the bare titles didn't read as headings of their settings),
switched off they dim; **every value has a number field** beside its slider for exact input (positions in mm, the
energy in keV, decimal comma); the camera zooms out to 14 m (was 8); the planes' labels hide while the monitors are
looked at (drawn on top, they covered the screens).

**Round 2** (Carlo, 2026-12-11): the number fields took no keys (above, section 9: Unity's keyboard capture, now off);
the object's **Material** has **Eigenes (δ, β)**: δ and β typed or on log sliders (shown in 10⁻⁶ and 10⁻⁸), kept as they
are at any energy, starting from the material chosen before at the current energy; the material moved out of *Mehr*
into the object's card. The parameter screen shows δ · β for it. Tested (a custom material with tantalum's δ and β gives
tantalum's hologram) and typed in a headless Firefox with real key events.

**Round 3: "Vom Schatten zum Hologramm"** (Carlo, 2026-12-11; plan §10): the tabs Gitter and Objekt alone are gone (the
switches in the experiment's tab, now named **GINIX**, do it; their texts merged into its text). A **first tab of its own,
the default**: the artificial tiger, **absorbing or a pure phase object** (a strength slider), in a plane wave, the
detector at a **Fresnel number** only (no metres): since 2026-12-15 **per pixel**, F = Δx²/(λz) with the picture 256
pixels wide, as at the beamline and in the GINIX tab (it was w²/(λz) with w the whole picture, 256² ≈ 65 500 × larger; Carlo:
"direct contrast should be around F = 1"). `GinixFresnel`: the object's
spectrum once per object, one inverse FFT per F (512² while dragging or driving: 12–27 ms in WebAssembly; 1024² at rest:
≈ 80–110 ms); the picture in the middle quarter of the grid, the window its middle half; components that would leave the
window are cut smoothly (on the periodic grid they would wrap round). **Below the picture's own F = 4 (pixel F ≈ 6 · 10⁻⁵) the window grows as √(4/F)** (the
picture resampled, one FFT more): at a fixed window the far field was a blob with a cross from the square cut-off. What
the far field shows is honest and was not the plan's "diffraction pattern": with the plane wave as reference, a small
object makes **in-line (Gabor) rings**, its diffraction pattern only their envelope; the text says so. Regimes on the
HUD, by the pixel's F (the first fringe √(λz) = Δx/√F): Kontakt only at z = 0 (F = 10, the slider's end), Direktkontrast
(0.1–10, fringes up to ≈ 3 pixels: at the beamline every real distance with F ≳ 1 is direct contrast), holographisch (down to the picture's own F = 1, i.e. 256² F = 1), Fernfeld (below). The contrast as a viewer sets it
(0.5/99.5 %, at least 0.1 wide, so the invisible phase tiger stays an even grey; an absolute 0…max scale washed every
picture out). The bench (`GinixBench`, root "Bench" 9 m upstream of the focus, its own spot): the beam from a pipe and a
housing, the tiger 4 cm on a glass pane in a frame (dark when absorbing, faint glass when a phase object), a detector on a
rail whose 12 cm face shows the picture, its place on the rail following log F (not to scale), one monitor with the
picture, its captions and the profile of the middle row (the plane wave's 1 dashed); "Fahren" drives F down by 0.55
decades per second. Views: Übersicht, Detektor (the face from upstream), Monitor. Tests: the contact limit (40 %
transmitted, the phase tiger flat), the fringes further out, the intensity conserved between planes, the regimes.

Physics notes (tests in `Assets/Ginix/Tests/EditMode`, 18, also with `dotnet test` as in section 11; ≈ 3 s): the port
against `carpet.py` (visibilities, image pixels, a profile, the Talbot positions); the four-FFT profile against the
separable one and carpet columns against single positions; the half-Talbot image is the transmission shifted by g/2 in
x and y; the geometry at the defaults (M = 34.9, z_eff = 0.1457 m, F = 0.0329 per pixel, the field of view 1.766 mm,
z_T = 1.29 m, the lattice 0.84 π and 12 %); a bright fringe on the vacuum side of a weak phase edge; the two-step Fresnel
scaling against direct integrals; the object's path against brute force; the intensity conserved (10⁻⁶ without the
lattice; 2 · 10⁻³ with it, the band limit and the pixel-averaged edges); an empty beam flat, a lattice of no thickness
nothing; the carbon tiger invisible in its plane (> 0.99) and in the hologram (contrast > 0.1), its phase −1 rad;
xraylib's values and the Au L3 step; the FFT against the DFT.

Scene: `GinixScene.unity` started as a file copy of the Dipol's scene (own GUID), the build profile *Web - Ginix -
Release* as a text copy of the Dipol's (scene list, template scene, product name "GINIX-Experiment", new productGUID,
version 1.0.0). Everything else comes from the menu steps (*Ginix → 1 Build apparatus* keeps only camera, key light,
volume and the snow, which it switches off). The tiger as 1024² grey bytes (`Textures/tiger1024.bytes`, alpha on white,
a TextAsset). `GinixViews` is re-added by *3 Use web bridge* on every run.

The page (`ginix/`): tabs Gitter (the lattice alone, the object plane as a position), Objekt (the carbon tiger),
Gitter und Objekt (the default), Talbot-Teppich; *Versuch*: Quelle [KB-Fokus | Wellenleiter], Energie (6–13,8 keV),
*Gitter* (a switch in Gitter und Objekt, the position on a log scale 2 mm – 2.5 m; *Mehr*: Material, Periode,
Stegbreite, Dicke, [Netz | Invers]), *Objekt* (the switch, the position 5 mm – 4.5 m, Bild [Tiger | Eigenes Bild …],
Dicke, Breite; *Mehr*: Material, Invertieren), Detektor (a number field), in the carpet tab Es wandert [Objektebene |
Gitter], Fest [Objektebene | Detektor], the interval (Von, Bis) and the marker; *Anzeige*: chips Strahlkegel, Teppich im
Strahl, Beschriftung, the left monitor [Intensität | Phase]; toolbar Neustart and the views [Übersicht | Objekt (Gitter) |
Monitore]; a double-click brings close what it points at (one screen, a stage, the detector), the next goes back; HUD
Quelle, Energie, Vergrößerung, Fresnelzahl or z_eff/z_T, Talbot-Abstand, Rechnung. The upload: the browser draws the
picture letterboxed on white into 512², sends its grey values as base64; nothing leaves the viewer's computer (the page
says so). New controls in `noir.css`: select, number field, the folded group *Mehr*, the sub-headline.


## 20 Nebelkammer: apparatus, physics, display (2026-12-11)

Built from `roadmap_plans/cloud_chamber_plan.md` (roadmap 3.41, the first page of Kern- und Teilchenphysik) with all the
recommendations of its §9: **a large continuous diffusion chamber** (45 × 45 cm); **a real block magnet under the
plate** with its computed field; **Am-241 by default, Ra-226 as a switch**; **Thoron as its own tab**; **long exposure as
a switch in every tab**; **measuring by double-click**, the close view by the stage button only; **the helper Bahn**;
**the forward scattering tried** (a material switch); **no sound**; on the start page **Kern- und Teilchenphysik as
10**, the Galton-Brett 11. Dimensions estimated.

Apparatus (`CloudChamberSceneSetup`, `CloudGeometry`; Unity y up, the plate's top at y = 0, its centre at the origin,
the camera in front at −z): a black cooling housing 53 × 53 × 16 cm with two fan grilles, the black plate flush in its
top; a glass hood 20 cm high (no environment reflections, the Galton-Brett's glass) with dark edge profiles; along the
top of its walls the trough with its grey felt; the clearing wires, two along each edge 1.2 cm over the plate, on posts
in the corners; their supply on the bench (a box with a display, a cable to the housing); the LED strip along the left
wall at 1.9 cm, an emissive bar; the source holder, a rod through a port in the right wall with the capsule on its tip
in the middle of the layer, facing −x, sliding 20 cm out; the absorber sheets (paper 0.1 mm, aluminium 1 mm) as half a
cylinder of 8 mm radius round the tip; the gas mantle in a dish at the back left; the magnet (10 × 10 × 5 cm) in the
housing under the source. No snow.

**The physics' frame is right-handed** (x right, y up, z towards the viewer) and Unity's left-handed: Unity = (x, y, −z)
(`CloudController.ToWorld`), so a curl's sense relative to the field is the real one (the Dipol's lesson, section 17).

| Decision | Why |
|---|---|
| **Stopping powers from NIST** (`Tools/make_stopping.py` fetches ASTAR and ESTAR for air, propane, oxygen, liquid water, amorphous carbon and aluminium and writes `Physics/CloudStoppingTable.cs`); **mixtures by Bragg's additivity** (`CloudMedium`): the gas = dry air + 1.4 % isopropanol by mass (C₃H₈O = propane + oxygen, both gases; 690 Pa, ≈ 3 × saturation at −20 °C) at −20 °C, 1.405 kg/m³ = 1.147 × dry air at 15 °C; paper = cellulose (5 H₂O + 6 C), 0.8 g/cm³ | ASTAR has no alcohol and no paper. ESTAR gives no ranges when extra energies are asked for, so the 1–9 keV points come without (−1) and every range is integrated in C#: S is a power law between the table's points, the range its exact integral, E(R) its exact inverse. NIST's Cloudflare refuses Python's default user agent (the script sends a generic one). |
| **Alphas** (`CloudTransport.Alpha`): straight in 0.5 mm steps (0.2 mm in the last 4 mm), the energy from the residual range, so the deposits add up to the energy exactly; range straggling 1.2 %; in 3 % a kink (10–45°) 1–6 mm before the end, the recoil's energy left on the spot; through an absorber the energy out from its own table | 5.49 MeV: 4.11 cm in dry air at 15 °C (ASTAR's CSDA range to 0.1 %), **3.57 cm in the chamber's gas**; 7.69 MeV (Po-214) 6.05 cm; 4.78 MeV (Ra-226) 2.90 cm. 5.5 MeV stops in 58 µm of paper. No delta rays above the 10 keV cut: an alpha's are below 3 keV. |
| **Electrons by condensed history** (`CloudTransport.Electron`): a step ≤ 5 % of the residual range, ≤ 2 mm, ≤ 8 % of the radius in the field; the CSDA loss split into the radiative share (leaves) and the collision part, of which the local deposit is the part restricted below 10 keV; harder delta rays sampled from Møller's 1/T² (up to T/2), their direction from the kinematics, transported as electrons themselves (three generations); the deflection Highland's Gaussian with its log term at a fixed 1 cm, plus single scatterings (screened Rutherford, Z(Z+1)) beyond three widths of 1 cm; the Lorentz force as half a turn, the move, the other half | Energy is conserved exactly (deposits + radiated + escaped + the children's energy). The mean path to rest is ESTAR's CSDA range within 5 % (50 keV, 300 keV). The single-scattering tail first started at three widths of a *step*: the core came out 11 % wider than Highland (it double-counted what his width holds); from three widths of the reference thickness it matches within 5 %. Ranges in the gas: 10 keV 2 mm, 100 keV 12 cm, 1 MeV 3.5 m: a beta crosses the chamber and leaves the layer long before it stops. |
| **Muons** (`CloudTransport.Muon`): straight through the hood's box (radius 33 m at 1 GeV/c and 0.1 T: no bending drawn), Bethe's mean loss restricted below 10 keV, harder delta rays as electron tracks; momentum from the Bugaev/Reyna sea-level spectrum (0.2–300 GeV/c, median 2.4 GeV/c), μ⁺/μ⁻ = 1.27; through a horizontal surface cos³ θ (intensity cos² θ), 1 per cm² and minute, generated over the plate and a 10 cm margin | 34 per second through the plate (tested). A minimum-ionising track: 2.55 keV/cm in the gas. Visible lengths ⟨h/cos θ⟩ = 4h/3 = 1.33 cm (tested); longer than 5 cm 2.7 per minute, one in ≈ 22 s: the plan's estimate holds. |
| **The rest of the background** (`CloudRates`, estimates): cosmic electrons and positrons above 10 MeV at 15 % of the muons ("indoors under a roof"; PDG's open-air value is ≈ 40 %); 4 Compton electrons per second starting in the layer (K-40, Bi-214, Pb-214, Tl-208 lines and a scattered one, Klein–Nishina); radon-222 at 30 Bq/m³ in the hood's gas, and 4 % of its daughters Po-218 and Po-214 decaying on the plate | Visible per minute without a source: ≈ 2060 muon tracks, ≈ 530 electron tracks, ≈ 12 alphas (one every 5 s; the plan expected 10–20 s; the plate's daughters are the knob). |
| **Sources** (`CloudChamberModel`): Am-241 60/s (5.486, 5.443 MeV), Ra-226 8 chains/s (Ra-226, Rn-222, Po-218, Po-214 alphas; Pb-214 and Bi-214 betas, allowed shapes), Sr-90 12/s with Y-90 (unique first-forbidden shapes, Fermi function); emitted into the half-space in front of the holder from a spot of 3 mm; **thoron** 3 Rn-220 decays per second, each where the gas has carried it from the mantle (its age exponential, a random walk of 1 cm²/s along the plate and 0.05 cm²/s upwards, folded at the plate and the glass), Po-216 at the same point after an exponential time of T½ 0.145 s | Activities chosen for a lively but readable chamber, weaker than school sources (the page says so). Am-241: 60 alpha tracks per second, 15 longer than 2 cm. Every process has its own random stream and events run in time order, so the tracks depend on the seed and the settings, not on the frames (tested). Thoron: ≈ 95 alpha tracks per minute of each member. |
| **The magnet's field** (`CloudField`): the block's two pole faces as charged sheets in closed form (atan and log terms at the corners), scaled so the setting is the vertical field at the source | Tested against brute-force integration of the sheets to 2 · 10⁻³ of the setting; at 8 cm from the source the field is under half. Radii at 0.1 T: 100 keV 1.1 cm, 1 MeV 4.7 cm, an alpha 3.4 m. |
| **Droplets, a visual model** (`DropletModel`): per metre 600 × (dE/dx / mip)^0.55 droplets (≤ 260/cm), each as bright as (dE/dx / mip)^−0.3, a lateral spread growing as (dE/dx)^0.18; only in the layer, weighted by its supersaturation (full to 6 mm, nothing at 10 mm); forming 0.04–0.24 s after the track, living 1.5–2.5 s (one value per track ± 15 %), sinking 2–4 mm/s, drifting with the gas (a few mm/s per track), spreading 0.25 mm/√s; the drizzle 220 droplets/s in the lowest 7 cm, falling 1–2 cm/s | The plan's compression: an alpha's track ≈ 4 × as bright and ≈ 3 × as wide as a minimum-ionising one, instead of 400 ×. To be tuned on screenshots against videos. |
| **The droplets drawn on the GPU** (`CloudDropletRenderer`, `Noir/CloudDroplet`): one mesh of 65 536 camera-facing quads as a ring buffer, each droplet written once (position, birth, life, size, brightness, sink, drift, spread, a seed), its life computed in the vertex shader from the simulation's clock (wrapping at 512 s); lit by the strip's band (full to 1.2 cm, falling off over 3 cm, a little dimmer away from the strip) and optionally by forward scattering (Henyey–Greenstein g = 0.45, capped at 3 ×); additive, faint | Not `RenderMeshInstanced` (the Galton-Brett's): the droplets' own data don't fit an instance matrix and WebGL 2 has no structured buffers. Only the new droplets are uploaded. The pause stops the clock, so the droplets freeze with it; the Tempo slows their growing and fading. |
| **The long exposure** (`CloudExposure`): a 1024² render texture of the plate from above (half floats where available), each new droplet stamped once as a soft dot by a command buffer (`Noir/CloudStamp`, quads straight in clip space, y flipped where textures start at the top), shown on a quad on the plate with 1 − e^−x (`Noir/CloudPhoto`) | A photograph with an open shutter: the alpha source's half-star with its sharp edge, the betas' spread. Langzeit lets the Tempo go to 20 ×. |
| **Measuring** (`TrackMeasurement`): the track nearest the double-click within ≈ 2 % of the canvas height (its points in the layer, projected); its length in the layer; for an alpha that lies wholly in the layer and stops there the energy from its path through the range table; for a track in the field a circle fitted (Kåsa) to its first part in the layer (≤ 4 cm, ≤ half of it) seen from above, p = q B r with the mean field along the fit, the charge from the sense of the curl; the track turns red and stays while measured, the fitted circle dashed in red | Tested: an unscattered 300 keV electron and positron in 0.1 T give p within 2 % and the right charge; an alpha its energy. The HUD shows the simulation's own energy beside the measured one. |
| **Labels, paths, field** (`CloudLabels`, `CloudPaths`, `CloudFieldSymbols`): a pool of 16 small grey labels at fresh tracks long enough to read (alphas 6 mm, electrons 1.5 cm, muons 2.5 cm), none within 2 cm of another, fading with the track; the paths as faint lines (a muon's chord from the hood's top into the plate, the parts of other tracks above the layer), the newest 60; ⊙/⊗ on a 2.5 cm grid, size ∝ √B, hidden below 2.2 mm radius | The Motor's lesson: below a readable size or crowded, a symbol is noise. 34 muons a second would cover the plate with labels; the length limits keep the long ones. |
| Light: the KeyLight stands in for the strip: a spot (80°, 3.5) 30 cm behind the left wall, grazing ≈ 5° down, no shadows, on the Default rendering layer only; the hood's glass on "Light Layer 1", lit by the rim light alone; the LED line Unlit HDR 1.3; rim light 0.7 below the horizon; ambient 0.025; camera 0.95 m at 50°, FOV 45°, yaw 0 | Plan §4.7: the tracks are the picture, lit by their own band; the apparatus dark. **Round 1** (Carlo's editor screenshots, 2026-12-11): the first spot (125°, 0.9) stood 2 cm behind the wall, so the strip's rail and the plate beside it got ≈ 400 × the light of the plate's middle (1/d²) and bloomed into a white ball on the strip; a second ball was its mirror image in the smooth glass of the far wall. A strip 40 cm long can't give a point's 1/d²: the spot moved back 30 cm (near and far edge of the plate now ≈ 15 : 1), and the key light leaves the glass out (its highlight from a line would be a line). |

Physics notes (tests in `Assets/CloudChamber/Tests/EditMode`, 14, with `dotnet test` as in section 11; ≈ 11 s): the alpha
range against ASTAR (1 %), the Bragg peak in the last fifth, the deposits summing to the energy, paper stopping alphas;
the electrons' mean path against ESTAR (5 %), Highland's width after 1 cm (5 %), energy conservation, the circle p/(qB)
(1 %) with the right sense for both charges; the muons' zenith (χ²), their rate through the plate, their visible
lengths; thoron's pairs at one point with Po-216's half-life; the rates over 10⁴ s; the field against integration; the
measurement; determinism, also across different frame lengths.

Scene: `CloudChamberScene.unity` started as a file copy of the Kugelstoßpendel's scene (own GUID), the build profile
*Web - Cloud - Release* as a text copy of the Kugelstoßpendel's (scene list, template scene, product name "Nebelkammer",
new productGUID, version 1.0.0). Everything else comes from the menu steps (*Cloud → 1 Build apparatus* keeps only
camera, key light, volume and the snow, which it switches off). `CloudViews` is re-added by *3 Use web bridge* on every
run.

The page (`cloud-chamber/`): tabs Hintergrund (Teilchen), Alphastrahler (Am-241, Maßstab), Betastrahler (Sr-90,
Teilchen), Thoron (Teilchen), Magnetfeld (Sr-90 over the magnet, 0.1 T, Feld); *Versuch*: Quelle [Eingesetzt |
Entfernt], Präparat [Am-241 | Ra-226], Absorber [Keiner | Papier] or [Keiner | Aluminium 1 mm], Feldstärke (0.02–0.2 T),
Feld [Nach oben | Nach unten], Belichtung [Live | Langzeit], as the tab needs; *Anzeige*: chips Teilchen, Maßstab, Bahn,
Feld; toolbar pause, Neustart, Quelle einsetzen / entfernen (red primary, not in Hintergrund and Thoron), Tempo 0.1 … 1
(Langzeit up to 20); the stage button brings the source close from above (Hintergrund and Thoron: the plate from above);
a double-click measures; HUD alpha, electron and muon tracks per minute, the field, the exposure's time, the
measurement (particle, length, energy from the range or radius and momentum, where it came from, the simulation's own
energy).


## 21 Seifenhaut und Newtonsche Ringe: apparatus, physics, display (2026-12-11)

Built from `roadmap_plans/thin_films_plan.md` (roadmap 3.32, Optik: interference in thin films) with all the
recommendations of its §9 (taken as they stand: Carlo asked for the plan to be implemented): **the films seen directly
in front of a light box behind the camera**; **a sodium lamp and an interference filter** with a λ slider, no laser;
**the burst at its true speed, 2000 × slowed down** (Zeitlupe beim Platzen, on by default); **three screws** on the
Newton glass; **no fourth tab** (Entspiegelung later, if wanted); **no sound**; on the start page **Optik 09**, before the
GINIX-Experiment (tag "Interferenz"). Dimensions estimated.

Apparatus (`ThinFilmSceneSetup`; Unity y up, the bench's top at y = 0, the camera in front at −z): a black bench, a
stand at the left (a cast-iron foot, a dark-steel rod), the object's centre 20 cm above the bench, tilted back by 10°
so it mirrors the light box over its whole face. The light box (a black housing, a diffuser 1.0 × 0.8 m, unlit, its
colour the lamp's × 3) stands 1 m from the object along the camera's start direction mirrored in the tilted face: behind
and above the camera, never in the start view. Three kits, one shown per tab: the wire ring (Ø 8 cm, the wire 1.5 mm,
dark steel) on a slide on the rod over a black trough of soap solution (15 × 6 cm, 11 cm deep, a dark smooth surface;
Neue Haut lowers the slide 13.5 cm), a needle that slides in from the right (Anstechen); the Newton glass (glasses Ø 6 cm
in a dark-steel frame with lips, three blackened screws at 120° on a radius of 33 mm, A at the top, their heads turning
with the slider); two slides 76 × 26 mm on a black holder with four small clips on their long edges, the spacer 70 mm
from the touching edge (a hair, drawn 0.15 mm thick so it shows, or a strip of paper). The monitor (a screen of 24 ×
9.4 cm, 1024 × 400 px) on the bench at the right, turned 28° to the camera. No snow.

| Decision | Why |
|---|---|
| **Airy's formula with Fresnel's coefficients**, both polarisations at the angle, unpolarised average (`Airy`, `Fresnel`, `ThinFilmOptics`); the gaps inside thick glass: the outer faces summed incoherently with the gap (`Airy.Stack`), the incoherent limit the gap's δ-average (numerically: the stack isn't linear in the gap's reflectance) | The plan's §3. Exact for a lossless layer; the phase jump is the sign of r₀₁ against r₁₂. Tested against an independent Airy sum of the transmitted amplitudes (R + T = 1 to 10⁻¹²), the quarter-wave MgF₂ coating (1.26 %), Brewster, the two-beam limit. |
| **Dispersion**: water by Daimon & Masumura (20 °C; their fit gives 1.3333 at the D line), the soap solution + 0.005, BK7 by Schott's Sellmeier | The plan's. |
| **Colorimetry** (`ThinFilmColour`): the CIE 1931 2° observer from the CIE's own CSV (`Tools/make_cie.py` → `ThinFilmCie.cs`, 380–780 nm in 1 nm), the halogen as Planck at 3200 K, XYZ → linear sRGB **white-balanced to the lamp by Bradford** (the lamp → (1, 1, 1)); spectral colours outside sRGB made displayable by adding white | A thick film looks white, as the eye adapted to the lamp sees it; without the balance everything is orange. The page says so in one sentence. |
| **The lights**: halogen; sodium (D₂ : D₁ = 2 : 1); the filter a Gaussian of 10 nm FWHM on the halogen, seven samples across ± 2σ (`ThinFilmColour.Lines`). Each light scaled to the same brightness (its brightest channel 1) | As the eye adapts; stated on the page. The D doublet's beat (visibility falling over ≈ 150 µm) comes out of the two lines. |
| **White light from a table** (`ColourLut`): linear RGB over the thickness (2048 steps, 0–6 µm) and the angle (16 rows, cos θ 1 … 0.25), 201 wavelengths in 2 nm steps; the phase by rotation (no cos per entry); RGBA half floats, alpha the incoherent value's luminance, the mipmaps box-filtered in C# | ≈ 60 ms per table in .NET (three tables: soap, air gap, water gap; the shown one at once, the others a row a frame). Tested against the direct sum (2 · 10⁻⁵). Each pixel averages its range of thicknesses: six samples across it, each at the mip level of its share, so the wedge's fringes don't shimmer; beyond 5.1 µm the shader blends to the incoherent value. **The range comes from the closed forms' gradient times the pixel's size on the film** (distance, field of view, slant), not from the GPU's derivatives: those are taken per 2 × 2 pixels, and the first build showed the bands as steps where the thickness changes fast (Carlo, 2026-12-12: "low resolution"). |
| **Monochromatic lights by Airy per pixel** (`Noir/ThinFilm`, up to 8 lines, the indices per line as globals), each line's cos δ multiplied by sinc(Δδ/2) over the pixel's range of δ (the same analytic range) | A departure from the plan's tables for every light: the formula is exact at any thickness (the wedge's 100 µm, the Newton glass's 90 µm at its rim), cheap for ≤ 8 lines, and the sinc is the box filter of cos δ, so the fringes average to their mean where they are finer than a pixel. |
| **The thickness in the shader**, the same formulas as the C# (`Drainage`, `NewtonGlass`, `Wedge`): no thickness texture; only the burst's arrival times as an RHalf texture (256², ms) written once per burst | A departure from the plan's R16F texture per frame: the drainage, the Hertz gap and the wedge are closed forms. |
| **What the film reflects**: the reflected view ray traced to the light box (an analytic rectangle, soft over 5 cm), times R; what lies behind seen through it, times T = 1 − R (two passes: multiply, then add) | The colours sit where the box is mirrored; from behind (the box behind the film) the transmitted colours, pale and complementary: for that the diffuser seen directly is drawn at 0.9, just below the bloom (as an eye adapting to it), while its reflections use the full 3; at 3 it was a white square and the film in front of it vanished. Outside the box's reflection the film is dark (in the close views of the wedge its far end: real). The box is 1.0 × 0.8 m, not the plan's 50 × 50 cm, so the reflection survives some orbiting. |
| **The drainage** (`Drainage`, a model, stated): h(y, t) = min(h₀, h₀ ((y + y₀)/(v t))²), h₀ = 5 µm, v = 2.3 mm/s, y₀ = 25 mm; below 60 nm the common black film (30 nm); the Plateau border + 4 µm over its last 3 mm | **A departure from the plan's √(K y/t)** (Mysels, rigid surfaces): with it the black edge and the 1 µm band lie a factor (1000/60)² = 280 apart in depth, so a black cap and coloured bands below can't both show on an 8 cm film. The squared profile keeps the plan's "bands of one thickness sink at a steady speed and their spacing grows" (tested) and puts them a factor 4 apart; thicker lower down, the bands crowd towards the bottom, as on photographs. First colours at the top after ≈ 20 s, the black film after ≈ 100 s. No swirls (stated). |
| **The burst** (`Burst`): the moment a model (a hazard 0.25 /s × the black film's share of the disc, seeded; median life ≈ 2½ min, tested 2–3½); the hole's edge at the Taylor–Culick speed √(2σ/(ρh)) (σ = 25 mN/m) through the local thickness, arrival times by fast marching (first-order upwind, 4 neighbours, a binary heap) on a 256² grid; the hole's rim a faint bright edge 0.06 ms wide | Tested: a uniform film's circular front (4 %), the front 4–5 × faster through the black film than through 1 µm. A burst takes ≈ 4–10 ms: 8–20 s in the Zeitlupe (2000 × at Tempo 1, the Tempo scales it); without it the film is gone in a frame. The drainage stands still meanwhile. |
| **The Newton glass** (`NewtonGlass`): R = **20 m** (the plan's 5 m left the rings in the middle 8 mm of the 6 cm glass: further out they are finer than a pixel and average out); with the screws loose a dust grain keeps 500 nm (a model, stated as "ein Staubkorn" in the HUD), pressed flat linearly up to 1 N of the screws' force; then Hertz (E 72 GPa, ν 0.22) with the rest plus the plate's 0.4 N, Hertz's closed-form gap outside the contact; the contact under the resultant of the springs' forces and the weight (the plate tilts until the torques balance); a screw 1 turn = 3.85 N | The rings come out of the centre one per λ/2 of approach (tested at a fixed point), the black spot grows by Hertz (1.5 mm across at 1 N, 3.2 mm at 10 N), one screw alone moves the centre towards it. The first sodium ring at 3.43 mm, white-light colours within ≈ 8 mm. |
| **The wedge** (`Wedge`): d = D x / L, L = 70 mm; the spacer 10–150 µm (the plan: 50–100) | Below 20 µm the white-light colours spread over a centimetre; at 70 µm they fill the first 1.5 mm at the touching edge, which the close view goes to (3.5 cm away). Spacing 0.29 mm at 70 µm in sodium light (the plan's 0.59 mm for 50 µm assumed L = 100 mm). In the close view the sodium fringes curve: the angle changes across the glass and with it 2nd cos θ (real). |
| **Measuring** (`ThinFilmController.PickAt`): the click's ray on the film's plane; the thickness, the order 2nd/589 nm; the spectrum and the path difference at the **angle it was measured at** (kept: looking at the monitor from the side must not change it) | The first version used the current camera's angle: in the monitor view a grazing 70° made the glass reflect 38 %. |
| **The monitor** (`ThinFilmMonitor`, an RGBA32 texture redrawn five times a second, words in a pool of 28 TMP labels): Dicke (the thickness along the object on a log axis 10 nm – 100 µm, the colour of each thickness in this light as a band under the axis, the point red), Spektrum (R(λ) filled with the spectral colours, brighter where the light has more, the light's spectrum dashed, up to three minima named), Strahlen (the cut with the two rays, which face jumps by λ/2, d, 2nd + λ/2, the layer's magnification) | The plan's helpers Dicke, Spektrum and Strahlen in one instrument; Strahlen on the monitor instead of in the scene at the point (readable from any view). Shown only while one of the three is on. |
| **Light**: the key light is the light box (a spot of 0.55 at its place, tinted with the lamp: with sodium the metals turn yellow-grey, the one accent), rim 0.8, ambient 0.02; the stand and the arms dark steel, the trough black, screws, clips and the Newton frame's tab blackened steel (`ThinFilmBlackened`: 46/46/48, metallic 0.6, smoothness 0.32) | With the box right behind the camera every shiny face turned to it mirrors the box: the first build's steel rod, ring wire and screw heads were white streaks and stars in the bloom. |
| **Tone mapping**: the shared volume unchanged | The sequence (white, yellow, orange, purple, blue, green, …) survives the Neutral tone mapping and the contrast of 50 on the headless screenshots. |

Physics notes (tests in `Assets/ThinFilm/Tests/EditMode`, 24, also with `dotnet test` as in section 11; ≈ 0.5 s): the
soap film's luminance (n = 1.338, 3200 K, balanced): 5 nm 0.05 %, 30 nm 1.5 %, 100 nm 7.7 % (the maximum), 200 nm
0.6 % (the minimum), thick 4 %; 150 nm yellow, 250 nm blue, 300 nm green. The CIE chromaticity of 590 nm (0.5752,
0.4242). The colour table against the direct sum. Newton: dark rings at √(m λ R) (0.1 %), Hertz's radius and approach,
continuity at the contact's edge and the far asymptote r²/2R − δ + 3a³/(2πRr), the torques about the contact. Wedge:
the spacing λL/(2D) from the minima (0.2 %). Drainage: bands at a steady speed, the black edge at 60 nm. Burst: the
speeds, a uniform film, the faster black film, the same seed the same burst.

Scene: `ThinFilmScene.unity` started as a file copy of the Nebelkammer's scene (own GUID), the build profile *Web -
ThinFilm - Release* as a text copy of the Nebelkammer's (scene list, template scene, product name "Seifenhaut und
Newtonsche Ringe", new productGUID, version 1.0.0). Everything else comes from the menu steps (*ThinFilm → 1 Build
apparatus* keeps only camera, key light, volume and the snow, which it switches off). Own materials for the film, the
liquid, the glass's edges, paper, hair, blackened steel, the box's diffuser, the monitor's screen, the marker and the
rulers. `ThinFilmViews` is re-added by *3 Use web bridge* on every run.

The page (`thin-films/`): tabs Seifenhaut (the film 30 s old, Dicke), Newtonsche Ringe (the screws loose, Dicke), Keil
(a hair of 70 µm, Maßstab); *Versuch*: Licht [Weiß | Natrium] (soap) or [Weiß | Natrium | Filter], Wellenlänge (filter
only, 400–700 nm), Zeitlupe beim Platzen [An | Aus]; Schraube A, B, C (0–1 U.), Spalt [Luft | Wasser]; Abstandhalter
[Haar | Papier], its Dicke (10–150 µm); *Anzeige*: chips Dicke, Spektrum, Maßstab (Newton, Keil), Strahlen; toolbar
pause, Neustart, Neue Haut (red primary) and Anstechen and the Tempo 0.1 … 10 (soap only: nothing else moves); the stage
button "Heranholen"; a double-click measures (on the monitor: brings it close); HUD per tab (Alter der Haut, Dicke oben
and unten, Schwarzer Film, Geplatzt; Andruck, Mitte (contact Ø and flattening, or the dust gap), Mitte verschoben, 1.
dunkler Ring; Streifenabstand, Haar or Papier, Streifen) and Gemessen; notices for the dip, the needle, the burst in its
Zeitlupe and after it.
