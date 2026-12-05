# Plan — Foucault-Pendel (the second simulation)

Handoff for the Claude session that builds it. Agreed with Carlo on 2026-11-23. **Status 2026-11-24: written**
(physics tested with dotnet, Unity scripts compile; not yet run in the editor). Carlo's answers to §6 and all decisions
are in `design_notes.md`, section 11, which supersedes this plan where they differ.

Read first: `README.md` (setup, build, rules), `design_notes.md` (§4 the noir look, §5 the bridge contract of the
Kreisel as the model to follow, §6 the site decisions, §8 adding a simulation, §9 pitfalls). Look at `gyroscope/`
(page) and `unity-simulations/Assets/Gyroscope/` (scene, physics assembly, tests, setup menu) as the template.


## 1 Why this experiment

It is a classic lecture demonstration (rotating frames, Coriolis force). Exp. 1 2026/27 treats *Bewegte Bezugssysteme,
Trägheitskräfte* on 18.11., 20.11. and 25.11.2026 (`Vorlesungsplan_Experimentalphysik1_2026_27.pdf`), so it serves as
review this year and in the lecture next year. The simulation earns its place by showing what the real one can't:

- **Time.** In Göttingen (φ ≈ 51.5° N) the swing plane turns Ω_E·sin φ ≈ 15.04 °/h · 0.783 ≈ **11.8 °/h**, one full turn in
  ≈ **30.6 h** (sidereal day 86 164 s, Ω_E = 7.292·10⁻⁵ rad/s). A lecture sees a few degrees. The simulation can time-lapse
  while the swing stays readable (floor trace).
- **Place.** Pole (24 h per turn, sidereal), equator (no turning), southern hemisphere (opposite sense): the sin φ
  dependence becomes something you see.
- **Point of view.** Earth-fixed: the plane turns. Star-fixed: the plane stays, the Earth turns beneath it. The switch
  is the clearest explanation of the Coriolis force and impossible in the hall.
- **Why the real experiment is hard.** A slightly elliptical swing precesses by itself (Airy precession), easily as
  fast as the Earth effect. Students ask about it; the simulation can show it.

It also continues the Kreisel (precession, rotating frames): cross-link the two pages.


## 2 Physics

Spherical pendulum, suspension at the origin, local frame East–North–Up, in the Earth-fixed (rotating) frame:

    m r̈ = m g_eff + T − 2m Ω × ṙ,     |r| = L,     Ω = Ω_E (0, cos φ, sin φ)

(centrifugal term absorbed in g_eff). Only the vertical component Ω_E sin φ turns the plane for small swings, which
is the key teaching point and should be visible (see helpers, §4).

- **Integrate the full nonlinear equations** (no small-angle Foucault solution): the Airy precession is a nonlinear
  effect. Suggested: Cartesian position on the sphere with the tension as constraint force, RK4, fixed substeps, project
  back onto |r| = L. Spherical coordinates are an alternative (singular at the bottom, where the bob passes every swing,
  so Cartesian is safer).
- **Airy precession** of an ellipse with semi-axes a, b: Ω_A ≈ (3/8) ω₀ a b / L², ω₀ = √(g/L), in the sense the ellipse is
  traversed. Example L = 10 m, a = 1 m, b = 1 cm → ≈ 7.7 °/h, comparable to 11.8 °/h. Verify in a test, don't trust
  this line blindly.
- Released from rest, the Coriolis-induced ellipse is tiny (b/a ~ Ω_E sin φ / ω₀ ~ 10⁻⁴): the honest default swing is
  practically flat. Real ellipses come from imperfect release or suspension, hence the *Ellipse* scenario sets b by
  hand.
- Release mode changes the trace: from rest at the turning point → star of cusps (the classic floor picture); pushed
  through the centre → rosette of narrow loops. Default: from rest.
- **Tests** (plain C# assembly without engine references, `dotnet` like the Kreisel, design_notes §8.4):
  plane rotation rate = Ω_E sin φ (both hemispheres, sign), zero at the equator, Airy rate vs. the formula,
  Ω = 0 → planar pendulum period, conservation of the Jacobi constant (energy in the rotating frame).
- **Parameters.** If Göttingen has a real pendulum, model it (length, bob, place: see §6). Otherwise estimate
  and say so on the page, like the Kreisel's "Massen und Maße sind geschätzt". Panthéon for reference: 67 m, 28 kg.


## 3 Time: the central design problem

The swing takes seconds (L = 10–20 m → T ≈ 6–9 s), the turning takes hours: ≈ 12 000+ swings per turn. The Kreisel's
*Tempo* slider (slow motion) doesn't fit; here it is a **Zeitraffer** (logarithmic, 1× … ~2000×).

- At 1× the turning is invisible, which is honest and worth one sentence on the page.
- At high factors the bob aliases (several swings per frame). Proposal: as the factor rises, fade the bob and wire into
  a translucent "fan" (the swept swing plane, like a motion blur) and let the **floor trace** carry the story. Old
  trace segments fade out.
- Cost: 1000× with dt = 0.01 s means 100 000 RK4 steps per real second. Probably fine in WebGL but **measure early**.
  Fallback for very high factors: averaged (orbit-mean) equations.
- Alternative, only if Carlo prefers it: an "Erde dreht schneller" exaggeration. It distorts the ratio; I recommended
  true physics plus time-lapse.


## 4 Scenarios, controls, helpers (German UI, like the Kreisel)

Tabs (presets, each with a short text: no parameters, short, formal "Sie"):

| Tab | Content |
|---|---|
| Göttingen | φ = 51.5° N, released from rest, the default |
| Pol | φ = 90°: one turn per sidereal day, the cleanest picture, good for the star-fixed view |
| Äquator | φ = 0°: the plane doesn't turn (Ω horizontal, no vertical part) |
| Südhalbkugel | φ = −51.5°: the mirror of Göttingen, turning the other way |
| Ellipse (maybe) | Göttingen with a small b: Airy precession, "warum der echte Versuch so schwierig ist" |

Panel: Breitengrad (slider, the tabs only set it), Amplitude, maybe Pendellänge, Elliptizität (Ellipse tab),
Bezugssystem as segmented [Erde | Sterne]. Toolbar: play/pause, restart, Zeitraffer.

Helpers (one master *Hilfen* switch as on the Kreisel; labels coupled to their vectors; trace on with the master,
no own button):

- **Ω** of the Earth as a vector at the pendulum, split into vertical part Ω sin φ and horizontal part. Colour **white**,
  the same meaning as ω on the Kreisel (angular velocity).
- **Coriolis force** on the bob. **Red**, like D (forces and torques).
- **Swing plane**: a faint vertical plane or floor line plus its starting direction, so the angle turned is readable.
- **Compass rose** on the floor (N, O, S, W).

HUD: Breitengrad, Drehung der Schwingungsebene (°/h), Dauer einer vollen Drehung (h), simulated elapsed time (h:mm),
angle turned so far.

Page vectors: bold italic, no arrows (design_notes §6). The simulation keeps its arrows (Carlo, 2026-11-23).


## 5 Scene (noir, design_notes §4)

A tall dark hall: the wire comes out of darkness above, the bob is a heavy dark brass sphere under a spot, the floor
is dark with a compass rose and maybe the classic ring of small pins that the bob knocks over one by one (nice, optional).
Camera: `OrbitCamera` (Shared, with touch). Start view slightly from above, so the trace reads.

**Star-fixed view: decide with Carlo.** At the pole it is simple: the camera stays, the hall turns about the vertical.
At other latitudes a true inertial view moves the whole hall around the Earth's axis (it tilts too), which is hard to
read. Options: (a) offer *Sterne* only at the pole; (b) an inset globe with the pendulum at its latitude and the
Earth turning; (c) a "rotating with only Ω sin φ" view, which is **not** a real frame, so it has to be labelled as a
picture, not physics. My preference: (a) plus maybe (b) later.


## 6 Open questions for Carlo (ask first)

1. Is there a real Foucault pendulum in Göttingen (lecture collection, physics faculty)? Length, bob, place: model it.
2. Is the *Ellipse* tab in? (Recommended.)
3. Star-fixed view: which option of §5?
4. Pins on the floor: yes or no?
5. Zeitraffer range and the fan visual at high factors, or the "Erde dreht schneller" alternative (§3)?


## 7 Building it (design_notes §8, with names)

- Unity: `unity-simulations/Assets/Foucault/` with a scene copied from `GyroscopeScene.unity` (camera, lights, volume,
  floor), `Physics/` (plain asmdef + `Vec3d`-style maths, copy or move `Vec3d` to Shared), `Scripts/`, `Tests/EditMode/`,
  `Editor/FoucaultSceneSetup.cs` with rerunnable menu steps *Foucault → …*. Reuse Shared: `OrbitCamera`, `VectorArrow*`,
  `VectorLabel`, `SimulationTime`, trail material, noir volume.
- Bridge: a `FoucaultBridge` on a `WebBridge` object, posting through `SimPostToPage` with `source: "foucault"`. Draft
  commands: `ApplyPreset` (JSON: latitude, amplitude, ellipticity, release), `SetHelpers` (partial JSON: Omega, coriolis,
  plane, compass; trace with the master), `SetLatitude`, `SetFrame` (`"earth"`/`"stars"`), `SetTimeScale`, `SetPaused`,
  `Restart`. State ~10 Hz: latitude, simulated time, plane angle, rate. Document it as a new §5-style table in
  `design_notes.md`.
- Build profile *Web - Foucault - Release* (duplicate the Kreisel's) and a `SimBuild` menu item with output `../foucault/sim`.
- Site: `foucault/index.html` + `foucault.js` on `assets/sim.js` (tabs, slider, segmented, switches already exist),
  title "Foucault-Pendel", a card on `index.html`, cross-links with the Kreisel. Update README tree and design_notes §1 table.


## 8 Working with Carlo (carry over)

- Everything on the site and in the simulation is German (an English toggle is on hold). Short texts, no experimental
  parameters in the scenario texts.
- Carlo commits himself: don't commit unless asked. He keeps the Unity editor open: no batch builds; he runs the
  menu build and reports back.
- His screenshots are in `~/Pictures/Screenshots` (newest first), not attached to the chat.
- Headless check of the page: snap Firefox can only write under `~/snap/firefox/common/` (profile and screenshot);
  WebGL doesn't run headless, so only the page around the simulation can be checked that way.
