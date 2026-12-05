# Plan — Stirling-Motor (the third simulation)

Handoff for the Claude session that builds it. Written 2026-11-28 after Carlo picked it from `roadmap.md` (3.15) and
said: "use what looks the most impressive / gives the users the best experience". **Status 2026-11-28: final, all
questions answered (§9). Written the same day (code, scene setup, page; not yet run in Unity): `design_notes.md` §12
now holds the decisions and supersedes this plan.** Once built, the decisions move to a
section in `design_notes.md`, which then supersedes this plan.

Read first: `README.md`, `design_notes.md` (§4 the noir look and its lessons, §5 the bridge contracts, §6 the site,
§8 adding a simulation, §9 pitfalls, §11 Foucault as the latest example), `roadmap.md` §1 and §5 (decisions on sound,
colour, combining, plots). Template: `foucault/` (page) and `unity-simulations/Assets/Foucault/` (scene, physics
assembly, tests, setup menu).


## 1 Why this experiment, and what the simulation adds

Exp. 1 treats the first law, cycles and the second law on 05.02. and 10.02.2027 (VL 24–25). The hot-air engine is the
lecture's standard demonstration of a heat engine: heated on top, cooled with water below, it runs after a flick of
the flywheel; driven by a motor it becomes a refrigerator or a heat pump. The simulation shows what the hall can't:

- **The gas.** In the real engine the working gas is invisible. Here it is made visible (§4, the signature): you see it
  shifted between hot and cold, compressed, expanded.
- **The cycle.** The pV loop drawn live, its area = the work per turn, next to the ideal Stirling cycle.
- **Slow motion.** At 300–600 rpm nobody sees which piston leads; at 0.05× everyone does.
- **The energy balance** Q_H = W + Q_C per turn, and the efficiency next to Carnot's.
- **Running it backwards**: the same machine cools its head below 0 °C (frost) or heats it.


## 2 The apparatus (estimated, like the Kreisel and the Foucault)

**Choice: the lecture's glass hot-air engine, built for the camera** (Carlo: the most impressive / best experience). A
beta engine: displacer and working piston in **one vertical glass cylinder**, which is what makes it the best stage of
all candidates: you look into the machine. An all-metal model hides its inside; a low-temperature-difference engine is
elegant but slow and flat.

From top to bottom:
- **Heater head**: a coil of heating wire at the top of the cylinder, inside the glass, **glowing** (the one warm accent,
  roadmap §5); a dark steel cap with terminals above it.
- **Glass cylinder** (bore ≈ 60 mm), the **displacer** inside (dark steel, a loose fit: the gap around it is the
  regenerator), the **working piston** below it (light steel, tight).
- **Cooling jacket**: a second glass shell around the lower half with dark water; thin hoses lead off into the dark.
- **Crank mechanism** beneath, open: two connecting rods to a crankshaft with cranks **90° apart** (the displacer leads),
  bearings on a cast-iron frame.
- **Flywheel**: large (Ø ≈ 25 cm), spoked, cast iron with a chrome rim: the main moving silhouette. A pulley on the
  shaft for the belt to the motor and for the brake.
- **Electric motor** beside it, coupled by a belt for the driven tabs (engaged visibly; in the engine tabs the belt is
  off).
- **Brake**: a friction band on the pulley with a lever and a weight (Prony brake), its weight = the load slider.
- **Measurement**: a thin pressure line from the head and a displacement pick-up on the piston rod, cables into an
  **oscilloscope** on the table beside the engine (§4.7), as the real lecture measures the loop.

Numbers to estimate and tune (keep them in a ScriptableObject like `LectureGyroscope.asset`): bore 60 mm, displacer
stroke 40 mm, piston stroke 30 mm (swept ≈ 85 cm³), dead volume ≈ 60 cm³, mean pressure 1 bar, heater 0–300 W, cooling
water 15 °C, flywheel I ≈ 0.01 kg m², target idle ≈ 400–600 rpm and a few watts on the brake. The page says "Maße
geschätzt", as the others do. No brand names or logos.

Size: ≈ 45 cm tall, flywheel to the side; camera at ≈ 1–1.2 m. The scene's proportions follow the shared-palette rules
(floor ends ≈ 1.4 camera distances out, spot pool ≈ 0.4 across, large surfaces black and matte).


## 3 Physics

Plain C# assembly `StirlingPhysics` (no engine references), `Vec3d` not needed. Double precision, RK4, fixed step
(≈ 0.2 ms; 2000 steps per real second at 1×, measure).

**Gas: Schmidt (isothermal) analysis with three spaces**, the standard model for this engine:

    V_e(θ) = V_de + ½ V_sd (1 + cos θ)                        expansion space (hot, T_H)
    V_c(θ) = V_dc + ½ V_sd (1 − cos θ) + ½ V_sp (1 + cos(θ − α))   compression space (cold, T_C), α = 90°
    V_r    = const                                             regenerator gap, T_R = (T_H − T_C) / ln(T_H/T_C)
    p(θ)   = M R / (V_e/T_H + V_r/T_R + V_c/T_C)

(exact phase convention and the beta overlap of displacer and piston to be worked out; the overlap is what makes a
beta engine's loop fatter than a gamma's.) Heats per turn: Q_H = ∮ p dV_e, Q_C = ∮ p dV_c, W = ∮ p dV = Q_H + Q_C.

- **Why Schmidt**: closed form, exact first law, gives the real engine's rounded loop (not the textbook rectangle),
  cheap. Its weakness: isothermal spaces with a perfect regenerator give Carnot efficiency. So add the losses that make
  a real engine real, each a parameter with a test:
  - **regenerator ineffectiveness** (1 − ε) · M c_v (T_H − T_C) per turn added to Q_H,
  - **heat leak** k (T_H − T_C) through glass and displacer,
  - **friction** τ_f = τ₀ + c ω on the shaft,
  - optional later: **adiabatic spaces** (Urieli's ideal adiabatic model) if the loop or the efficiency look wrong.
- **Mechanics**: I θ̈ = τ_gas − τ_friction − τ_brake, τ_gas = (p − p_buffer) dV/dθ (buffer = air under the piston at
  1 bar). Engine tabs: free shaft, started by a push ("Anwerfen", like the Kreisel's Stoß). Driven tabs: the motor holds
  ±ω (stiff speed controller); the gas torque gives the motor power.
- **Heater head temperature** as a state: C_H dT_H/dt = P_el − Q̇_H − Q̇_leak − h_amb (T_H − T_amb). So the engine warms
  up, slows when loaded, the head cools below 0 °C as a refrigerator (then frost, §4) or heats as a heat pump.
  Presets start warm (no minute of waiting); "Restart" from cold is a slider/option.
- **Coil temperature** for the glow: T_coil = T_H + P_el / (h A)_coil; glow colour from the blackbody (Planck → sRGB,
  as a lookup), intensity ∝ σT⁴ scaled into the bloom. So the glow is physics, not decoration: it dims when the engine
  is loaded hard and the head cools.
- **Ideal Stirling cycle** for comparison: two isotherms (T_H, T_C) and two isochores between the same V_min, V_max and
  the same gas mass; its area and Carnot efficiency 1 − T_C/T_H.

**Tests** (EditMode + `dotnet test`, as Foucault):
- p(θ) against Schmidt's closed form p = p_mean √(1 − δ²) / (1 + δ cos(θ − φ)); W per turn against its closed form.
- First law per turn: W = Q_H + Q_C to 1e-9 (no losses) and with losses (energy bookkeeping of the head).
- No losses, perfect regenerator: η = Carnot. With losses: η < Carnot, and > 0 at the default heater power.
- From rest, warm, with a push: reaches a steady speed; without a push and from a dead point: stays.
- Load beyond the maximum torque: stalls (the "fallen" analogue, the page says so).
- Driven forwards vs. backwards: Q_H changes sign; one direction cools the head below T_amb, the other heats it (which
  is which comes out of the model; check against the lecture's experience).
- Maximum power at an intermediate load (the power curve has a maximum).


## 4 The look: shots and what makes them

Visual priority (roadmap). Each item is a picture to get right on screenshots; the first milestone is the look (§8).

1. **The glowing coil**: orange to yellow-white with temperature, blooming; a **point light** at the coil (small range,
   intensity from the coil temperature) lights the inside of the glass, the displacer's top and the cap from within.
   Sin City: one warm light in a grey world. No shadows for this light (cost); test the URP Web limits on additional
   lights.
2. **Glass that reads on black**: no refraction, a thin dark glass (Fresnel rim, sharp highlights of the spot and the
   coil, near transparent face-on). Glass is the highest risk of the scene: plastic-looking or invisible are the two
   failure modes. Prototype first.
3. **The gas made visible** (helper *Gas*, the signature of this page): a few thousand faint motes inside the cylinder,
   advected with the gas (each space compresses and expands with its volume; motes move through the regenerator gap as
   the displacer shifts the gas), density ∝ local gas density, jitter speed ∝ √T. **Colour by temperature**
   (decided): grey-white when cold, a *faint* tint of the coil's hue when hot, saturation rising with T so that only
   the hot space near the head is warm; tune on screenshots so it never competes with the coil. Warm = hot then means
   the same everywhere on the page (coil, gas), and the frost stays white. Honest as a picture of density and
   temperature; not molecules (the page says so).
4. **The flywheel at speed**: at 5–10 rev/s and 60 fps the spokes alias (wagon-wheel effect: 30° per frame against a
   60° spoke spacing). Needs a rotational motion blur (a blurred-disc overlay that takes over from the spokes with the
   angle per frame, like Foucault's fan), or embrace it: a **Stroboskop** helper that freezes or crawls the engine at a
   chosen phase (lecture practice).
5. **Frost** in the Kältemaschine tab: below 0 °C white crystals grow on the head (a dissolve/noise mask on an overlay),
   melting again when it warms.
6. **Heat shimmer** above the head (screen-space distortion from the opaque texture): optional, only if cheap on Web.
7. **The oscilloscope** (decided, Carlo: more real and more impressive than a page plot): a dark bench instrument
   beside the engine, cables from the pressure line and the piston pick-up, an XY screen (x = volume, y = pressure)
   with a faint graticule. The loop is drawn by a bright spot that runs with the crank, leaving a phosphor trace with
   afterglow (decay over ≈ 1–2 turns at 1×, so the loop stays closed but changes show), **white-grey phosphor**, not
   green: the warm accent is the coil's alone. The screen is its own lit source (emissive, below the bloom threshold
   except the spot). Overlays on the same screen: the ideal cycle (chip *Idealer Prozess*, dim dashed), the current
   phase name in the Vier-Takte tab. Axis labels p and V on the bezel, no numbers on the screen (the HUD has the
   numbers). Readability: the camera presets frame engine and screen together; a "Bildschirm" camera preset (button or
   double-click) moves close to the screen. The scope is an instrument, not a helper: it stays when the helpers are
   off (as Foucault's degree ring), only the ideal-cycle overlay is a chip. This sets the pattern for later plots
   (the gas model, electrodynamics: roadmap §5).

Light: the apparatus is a compact vertical silhouette like the Kreisel's, so start from the Kreisel's soft side spot
plus rim, dimmer (the coil is the star). Snow: keep the shared snow, sparse; flakes passing close to the head could
vanish (optional).


## 5 Scenarios, controls, helpers (German UI)

Tabs (presets; short texts, formal "Sie", no apparatus numbers):

| Tab | Content |
|---|---|
| **Motor** | Heated, warm start, free shaft: flick it (Anwerfen) and it runs up to its speed. Slider Heizleistung. |
| **Vier Takte** | The same engine at 0.1× with the ideal cycle overlaid and the current phase named (Erwärmen, Expandieren, Abkühlen, Verdichten). Honest: in the real engine they overlap; the label follows the dominant one, and the text says so. |
| **Mit Last** | The brake on: slider Last; power = loop area × frequency, with a maximum at medium load; too much load stalls it. |
| **Kältemaschine** | Heater off, the motor drives it: the head cools below 0 °C, frost forms. Slider Motordrehzahl. |
| **Wärmepumpe** | Heater off, the motor drives it the other way: the head warms. Slider Motordrehzahl. |

Kältemaschine and Wärmepumpe are **two tabs** (decided, Carlo's preference): the outcome differs (frost vs. warmth),
each tab's text has one thing to see, and the scenario list reads as the lecture's story (Motor → Last → reversed). The
direction is fixed per tab; no direction control.

Panel *Versuch*: only the current tab's sliders (Heizleistung, Last, Motordrehzahl). *Anzeige* chips: **Gas**,
**Idealer Prozess** (on the scope), **Energiefluss** (arrows Q_H in at the head, Q_C out at the jacket, W to the
flywheel, widths ∝ power), **Stroboskop** (if §4.4 goes that way). Labels follow the master switch. All off = the bare
experiment with its instruments (scope, the brake's scale).

Toolbar: pause, restart, **Anwerfen** (red primary, engine tabs only), **Tempo** slider 0.05× … 1× (as the Kreisel);
**Ton** button (§6). Thermal transients (cooling to 0 °C takes minutes) may need more than 1×: a Zeitraffer up to ≈ 20×
with the motion blur, or a "Vorspulen" button. Decide after measuring the real time constants in the model.

HUD: Drehzahl (U/min), T heiß, T kalt, Arbeit pro Umlauf (J), Leistung (W), Wirkungsgrad vs. Carnot; in the driven
tabs Motorleistung and Leistungszahl instead.


## 6 Sound (first simulation with sound, roadmap §5)

Off by default; a toolbar button (speaker icon) toggles it; the page remembers the choice per viewer (localStorage,
in try/catch). Browsers start audio only after a user gesture; the button is one.

- **In Unity, synced to the crank**: a soft mechanical knock per turn (at the piston's reversal), a gas hiss through the
  regenerator ∝ flow, a low hum of the heater, the motor's whine in the driven tabs, pitch and volume from the state.
  Unity Web plays `AudioClip`s through Web Audio but has **no `OnAudioFilterRead`**: so short clips (synthesised in C#
  with `AudioClip.Create` at start, or CC0 recordings) triggered and pitched per event. Check `AudioClip.Create` on Web
  early.
- Command `SetSound` (0/1); the page's button lives in `assets/sim.js` as a reusable builder for later simulations.


## 7 Bridge (draft, document as a §5 table in design_notes when built)

`StirlingBridge` on `WebBridge`, `source: "stirling"`.

| Command | Value | Effect |
|---|---|---|
| `ApplyPreset` | JSON `{mode: "engine" \| "driven", heaterW, load, motorRpm, direction: "forward" \| "backward", warm, phases, timeScale, paused, show}` (`phases`: the Vier-Takte labels on the scope) | restart |
| `SetHelpers` | partial `{gas, ideal, energy, strobe, labels}` | live |
| `SetHeater`, `SetLoad`, `SetMotorRpm` | number | live |
| `SetTimeScale`, `SetPaused`, `SetSound` | number / 0–1 / 0–1 | |
| `Restart`, `Push` | — | Push = Anwerfen |

State ~10 Hz: `run, time, rpm, crankDeg, tHot, tCold, tCoil, pressure, volume, workPerTurn, power, qHot, qCold,
efficiency, carnot, motorPower, cop, mode, stalled, paused`. The loop itself stays in Unity (the scope); the page
only shows numbers.


## 8 Building it, in milestones

1. **Look first** (visual priority, and Foucault needed five rounds): static apparatus with the shared materials, the
   glass, the glowing coil with its light, the spot. Screenshots to Carlo before any physics is wired.
2. Physics assembly + tests (`dotnet test`), then the controller animating the parts from θ.
3. The oscilloscope (§4.7), then the helpers: gas motes, energy arrows, ideal-cycle overlay, stroboscope/motion blur.
4. Page `stirling/` (tabs, panel, HUD, sound button), start-page row (*Thermodynamik · Kreisprozesse*, number after the
   Kreisel), thumbnail `assets/thumbs/stirling.svg` (4:3, **greyscale** line drawing like the others, coil included:
   Carlo, 2026-11-28), build profile *Web - Stirling - Release*, `SimBuild` menu item → `../stirling/sim`.
5. Sound.
6. `design_notes.md`: §1 table, §5 bridge table, a new section "The Stirling-Motor"; README tree; roadmap status.

Unity: `Assets/Stirling/` with `StirlingScene.unity` (file copy of the Kreisel's scene: its light suits a compact
vertical apparatus better than Foucault's hall), `Physics/` (asmdef `StirlingPhysics`), `Scripts/`, `Tests/EditMode/`,
`Editor/StirlingSceneSetup.cs` with rerunnable steps *Stirling → …* (and the §9 pitfalls: TMP positions via a parent,
no steps in Play mode). Materials from `NoirEditor.LectureMaterials()`; own materials only for glass, coil glow, water,
motes, frost.


## 9 Decisions (2026-11-28)

| Question | Decision | By |
|---|---|---|
| Apparatus | The glass hot-air engine (beta, one cylinder), built for the camera (§2) | Carlo: "most impressive / best experience" |
| pV plot | **Oscilloscope in the scene** (§4.7), not on the page: more real, more impressive; the pattern for later plots | Carlo |
| Kältemaschine / Wärmepumpe | **Two tabs**, direction fixed per tab (§5) | Carlo's preference, Claude agreed |
| Gas motes | **Coloured by temperature**, faint, warm only near the head (§4.3) | Claude (Carlo left it open) |
| Real apparatus to measure | **Estimate** (§2), as for the Kreisel and Foucault; page says "Maße geschätzt". Replace with measured values if anyone measures the lecture's engine later | Claude (Carlo left it open) |
| Thumbnail | **Greyscale**, like the others | Carlo |

Still to decide while building, on screenshots or measurements (not questions for Carlo up front): motion blur vs.
stroboscope for the flywheel (§4.4); heat shimmer (§4.6); a Zeitraffer above 1× for the thermal tabs (§5, after
measuring the head's time constants); whether Urieli's adiabatic model is needed (§3).

Everything visual is a first guess to be tuned with Carlo on screenshots; expect several rounds (Foucault needed five).


## 10 Working with Carlo (carry over)

- German, formal "Sie", short texts, no apparatus numbers in the scenario texts.
- Carlo commits himself: don't commit unless asked. He keeps the Unity editor open: no batch builds; he runs the menu
  steps and the build and reports back.
- His screenshots are in `~/Pictures/Screenshots` (newest first).
- Headless page check: snap Firefox writes only under `~/snap/firefox/common/`; WebGL doesn't run headless.
