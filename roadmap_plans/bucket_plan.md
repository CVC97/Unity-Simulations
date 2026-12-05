# Plan — Newtons Eimer (the fifth simulation)

Handoff for the Claude session that builds it. Written 2026-12-04 after Carlo picked it as the next simulation
(roadmap 3.16). **Status 2026-12-05: written** (milestones 1–5); the decisions are in `design_notes.md` §14, which
supersedes this plan. Carlo's answers to §9 (2026-12-04): dark ink with the rheoscopic helper; the liquid-mirror tab
and the frame switch Labor ↔ Eimer; no glycerol; Newton vs. Mach in one short paragraph; no sound.

Read first: `README.md`, `design_notes.md` (§4 the noir look, §5 the bridge contracts, §6 the site, §8 adding a
simulation, §9 pitfalls, §11 Foucault: the frame switch and the light from above, §12 Stirling and §13
Verbrennungsmotor: the latest examples, instruments, `NoirBuild`), `roadmap.md` §1 and §5. Template:
`unity-simulations/Assets/Stirling/` and `Assets/Combustion/` (scene setup on `NoirBuild`, physics assembly, tests,
dial instruments), `foucault/` and `Assets/Foucault/` (the rotating root for a frame switch).


## 1 Why this experiment, and what the simulation adds

Newton's argument for absolute rotation (Principia, Scholium): a bucket of water is set turning. At first the bucket
turns and the water doesn't: the surface stays flat. Then the water takes up the rotation and its surface curves into
a paraboloid. Stop the bucket: the water keeps turning, and its surface stays curved while the bucket stands. **The
curvature belongs to the water's rotation, not to its motion relative to the bucket.** Mach answered that it is
rotation relative to the fixed stars, i.e. the rest of the universe. In the lecture this sits at VL 7–8 (rotating
frames: centrifugal force, the surface perpendicular to g + centrifugal) and VL 14 (Hydrostatik: pressure in a
rotating liquid).

The real demonstration works but is slow, and its point is easy to miss. The simulation shows:

- **The four stages**, with the water's rotation made visible (tracers, the flow made visible) next to the bucket's:
  that is what the eye can't separate in the hall.
- **The spin-up front**: the water near the wall and the bottom turns first, the core lags for tens of seconds; a dye
  line winds into a spiral. Zeitraffer makes it watchable.
- **Both frames**: the lab and the bucket's own (the room turns around the standing bucket, as on the Foucault-Pendel):
  in the bucket's frame the curved surface is perpendicular to g + centrifugal acceleration.
- **The paraboloid quantitatively**: z = ω²r²/2g against a dashed ideal; the centre sinks as much as the rim rises.
- **A liquid mirror**: the paraboloid focuses light at f = g/(2ω²) (rotating mercury telescopes use it); the focus is
  sharp only once the water turns rigidly.


## 2 The apparatus (estimated; "Maße geschätzt")

- **A glass cylinder** (inner Ø 20 cm, 28 cm tall, the Stirling's glass material), filled 12 cm deep, standing on
- **a turntable**: a heavy cast-iron disc on a vertical shaft in a bearing column, driven by **a motor and belt**
  below (the Stirling's motor and belt, reused); the motor ramps the speed over a few seconds (a real controller,
  and it keeps the model valid: no sloshing, see §3).
- **The liquid**: dark (ink, neutral black-grey, the palette: no blue), its glossy surface the shot; see §9.
- **Instruments** (planned from the start, the Stirling's lesson): a **tachometer dial** for the turntable (the
  Combustion's `CombustionDial` / the Stirling's `Thermometer` pattern) and a **small float at the centre** with a
  pointer (a classic trick: it shows the water's rotation at the axis against the bucket's).
- **For the liquid-mirror tab**: a lamp high above the axis (the Foucault's oculus pattern) and a small frosted screen
  on a stand that can be moved up and down to find the image.

Size ≈ 45 cm tall; camera ≈ 1.0 m; the shared-palette proportions (floor ≈ 1.4 camera distances, the spot pool ≈ 0.4–0.5).


## 3 Physics

Plain C# assembly `BucketPhysics`, double, tested with `dotnet test`.

- **The flow is axisymmetric**: the state is the angular velocity profile ω(r, t) of the water (on a radial grid,
  ≈ 100 points), plus the bucket's angle and speed (set by the motor, first order).
- **Spin-up and spin-down by Ekman pumping**: in a rotating container the water does not spin up by viscous diffusion
  from the wall (that would take hours: R²/ν ≈ 3 h); a thin Ekman layer on the bottom pumps fluid outwards and draws the
  interior inwards, carrying its angular momentum: the time scale is **τ_E = H / √(ν Ω) ≈ 40 s** for water at
  90 rpm (Greenspan & Howard 1963). For spin-up from rest (a large change, nonlinear) use **Wedemeyer's model** (1964):
  an inviscid interior whose angular momentum is advected inwards by the radial inflow that feeds the Ekman layer,
  which gives a spin-up front moving in from the wall; plus a little radial viscosity (and the sidewall's no-slip
  condition) for smoothness. Derive the transport from Greenspan, *The Theory of Rotating Fluids*, ch. 2, with the
  local depth h(r) (the centre is shallower once the surface curves). Spin-down (the bucket stopped) is the same model
  with the bucket at rest; it is less exact there (the layer on a stationary bottom under a rotating interior is
  unstable in reality), so the page says the times are "about".
- **The surface from the pressure balance**: as long as the flow changes slowly against surface waves (√(gH) ≈ 1 m/s
  crosses the bucket in 0.1 s, against τ_E ≈ 40 s), the surface is in equilibrium with the momentary profile:
  dh/dr = r ω(r)² / g, the level fixed by the volume. Solid-body rotation gives the paraboloid h = h₀ + ω²r²/2g, the
  centre ω²R²/4g below the rest level, the rim as much above it.
- **Limits**: the centre runs dry at ω = √(4gH₀)/R ≈ 22 rad/s (≈ 207 rpm) for 12 cm filling; the slider stops at
  ≈ 180 rpm (the centre still 3 cm deep, the rim 9 cm above the rest level, below the glass's top).
- **Tracers**: floating particles move with ω(r) at the surface; a dye line (a radial row of particles) winds into a
  spiral; in the bucket's frame they move with ω(r) − Ω_bucket.
- **The liquid mirror**: rays from the lamp reflected at the computed surface (analytic normal from dh/dr); for the
  steady paraboloid, rays parallel to the axis meet at f = g/(2ω²) above the vertex (≈ 5.5 cm at 90 rpm, ≈ 50 cm at
  30 rpm). During spin-up the surface isn't a paraboloid and the focus is a blur: that is the point of the tab.
- **Viscosity** (§9, optional): water ν = 1.0 mm²/s; a glycerol solution (ν ≈ 10–50 mm²/s) spins up √(ν) times faster.

Tests (EditMode + `dotnet test`):
- Solid body: the surface equals the paraboloid with the centre drop ω²R²/4g (to round-off).
- Volume conserved at every step, during spin-up and spin-down (to 10⁻⁹).
- Small speed change: the interior relaxes with the Greenspan–Howard time H/√(νΩ) (within a few per cent).
- Spin-up from rest: the outer water turns first (a front moving inwards); the core reaches 1 − 1/e of the bucket's
  speed after about τ_E (order-of-magnitude check against published experiments, stated in the test).
- Spin-down: the water keeps turning after the bucket stops, its angular momentum falls monotonically, the surface
  flattens.
- The bucket's frame: in the steady state the relative velocity vanishes everywhere.
- The mirror: axis-parallel rays meet at g/(2ω²) on the steady surface.


## 4 The look

1. **The surface** — the shot: a radial mesh (rings × segments) rebuilt from h(r) each frame, normals from dh/dr;
   dark, very glossy. The spot (or the lamp above) mirrors in it as a highlight that opens into a ring as the
   surface curves. The palette's warning applies the other way round here: a large glossy surface mirrors the studio
   cubemap — exactly what makes a liquid mirror read, but tune the cubemap intensity on screenshots.
2. **The liquid body through the glass**: a dark, nearly opaque volume (side wall mesh up to h(R), the profile visible
   from the side: the classic lecture view of the parabola); the meniscus at the glass ignored.
3. **The flow made visible** (helper, see §9): either tracer confetti and a dye line on the surface, or a
   **rheoscopic liquid** (silvery flakes that align with the shear and shimmer where the flow shears: the spin-up front
   becomes a bright ring moving inwards). The second is the stronger picture and true to the computed shear; it can be
   a surface texture whose brightness follows the shear rate r dω/dr.
4. **The frame switch** (Labor | Eimer): the Foucault's pattern, the room (floor, lamp, motor stand, spot) as the
   turning root around the standing bucket; the camera stays.
5. **Forces** (helper): at a parcel on the surface, g (down), the centrifugal force (outward, only in the bucket's
   frame) and their sum, perpendicular to the surface; in the lab frame the net force on the parcel, pointing to the
   axis (centripetal), from gravity and the pressure. The Foucault's vector colours: forces red, the rest grey/white.
6. **Light**: the bucket is a compact vertical apparatus like the Kreisel: its soft side spot; for the mirror tab the
   lamp from above. Snow: the shared snow, sparse, or none (it would land in the water).


## 5 Scenarios, controls, helpers (German UI, formal "Sie", short texts, no apparatus numbers)

| Tab | Content |
|---|---|
| **Newtons Eimer** | The four stages: Anlaufen (the bucket turns, the water doesn't yet: flat), Mitdrehen (curved), Anhalten (the bucket stands, the water turns on: still curved), Auslaufen. A red primary button Anlaufen / Anhalten; Zeitraffer. Text: Newton's argument, Mach's answer in one sentence. |
| **Parabel** | Steady rotation, slider Drehzahl; the ideal paraboloid dashed, the heights read off; the centre sinks as much as the rim rises. |
| **Mitrotierend** | The bucket's frame; forces at a parcel on the surface; the surface perpendicular to g + centrifugal. |
| **Anlaufen** | The spin-up in detail: the front from the wall, the dye spiral, the float at the centre lagging. |
| **Flüssigkeitsspiegel** | The lamp above, the rays, the focus at g/(2ω²) on the movable screen; sharp only for rigid rotation. |

Panel *Versuch*: Drehzahl (0 … 180 U/min), Bezugssystem [Labor | Eimer], the liquid if §9 says so. *Anzeige*:
Strömung (tracers or rheoscopic), Ideale Parabel, Kräfte, Geschwindigkeitsprofil (arrows along a radius), Strahlen
(mirror tab). Toolbar: pause, Neustart, Anlaufen / Anhalten (primary), Tempo (0.25 … 20, Zeitraffer for the spin-up),
sound (a quiet motor hum, maybe none).

HUD: Eimer (U/min), Wasser in der Mitte (U/min), Wasser am Rand (U/min), Höhe Rand – Mitte (mm), Zeit; in the mirror
tab Brennweite.


## 6 Bridge (draft; document as a §5 table in design_notes when built)

`BucketBridge` on `WebBridge`, `source: "bucket"`. Commands: `ApplyPreset {rpm, running, frame: "lab" | "bucket",
liquid, mirror, timeScale, paused, show}`, `SetRpm`, `SetRunning` (Anlaufen / Anhalten), `SetFrame`, `SetLiquid`,
`SetHelpers {flow, ideal, forces, profile, rays, labels}`, `SetTimeScale`, `SetPaused`, `SetSound`, `SetView`,
`Restart`. State ~10 Hz: `run, time, bucketRpm, waterRpmCentre, waterRpmRim, heightDiffMm, centreDepthMm,
focalLength, frame, stage ("rest" | "spinup" | "rigid" | "spindown"), timeScale, actualTimeScale, lagging, paused`.


## 7 Building it, in milestones

1. Physics assembly + tests: the spin-up model decides what the page can claim.
2. Look: bucket, turntable, motor, the liquid (surface and body), the light; screenshots to Carlo before the helpers
   (the surface is the risk: plastic, or invisible).
3. Flow visualisation, forces, ideal paraboloid, the frame switch, the mirror tab; screenshots.
4. Page `bucket/` (tabs, panel, HUD), start-page row at its place in the lecture (VL 7–8: after the Foucault-Pendel,
   **renumber the rows after it**, design notes §6), thumbnail `assets/thumbs/bucket.svg` (greyscale), build profile
   *Web - Bucket - Release*, `SimBuild` item → `../bucket/sim`.
5. `design_notes.md`: §1, §2, §5 table, a new section; README; roadmap status.

Unity: `Assets/Bucket/` with `BucketScene.unity` (file copy of `StirlingScene.unity`: a compact apparatus with the side
spot, instruments; take the Foucault's rotating-root idea for the frame), `Physics/` (asmdef `BucketPhysics`),
`Scripts/`, `Tests/EditMode/`, `Editor/BucketSceneSetup.cs` on `NoirBuild` (Assets/Shared/Editor).


## 8 Lessons to carry over (Stirling, Verbrennungsmotor)

- Serialized values on components override script defaults: tuning changes belong in the setup script.
- Chrome on small parts facing the camera blooms into white dots: dark steel there.
- Cables and hoses along the apparatus and the floor, never in arcs through the air.
- Labels drawn on top hide together with what they label.
- Instruments for the quantity that matters from the start (here: the two rotations, the bucket's and the water's).
- Physics tested first, look in screenshot rounds (expect several; the surface first).


## 9 Questions for Carlo (ask before building; recommendations first)

| Question | Recommendation |
|---|---|
| The liquid | **Dark (ink), with a rheoscopic shimmer as the helper "Strömung"** (silvery flakes showing the shear: the spin-up front as a ring); alternative: clear water (only highlights and tracers; harder to read on black), or mercury (a true mirror, but toxic and not in a lecture). |
| The liquid-mirror tab | **Yes**: the strongest picture of the parabola, and it adds optics to the story. |
| The frame switch (Labor ↔ Eimer) | **Yes**, the Foucault's pattern: it is the lecture topic (rotating frames). |
| A second liquid (Glycerinlösung) | **Optional, a segmented control**: the spin-up √ν times faster, the time scale made tangible. Leave out if the panel gets crowded. |
| Newton vs. Mach on the page | **One short paragraph**: Newton's conclusion, Mach's objection, no verdict (it is a question of interpretation; the physics in the frame of the fixed stars is what the simulation computes). |
| Sound | **None, or a quiet motor hum** (off by default as always). |
