# Plan — Verbrennungsmotor (Otto / Diesel), the fourth simulation

Handoff for the Claude session that builds it. Written 2026-11-29 after Carlo proposed it at the end of the
Stirling-Motor (roadmap 3.15b): "an Otto and a Diesel engine … one Versuchs-entry with a Benzin / Diesel switch?".
**Status 2026-11-29: written** from this plan in the building session; `design_notes.md` §13 now supersedes it
(deviations there: Wolfer's ignition delay instead of Hardenberg–Hase, an electric dynamometer for brake and
starter, log p – log V as the scope's extra mode, particles for the flame). Not yet run in Unity.

Read first: `README.md`, `design_notes.md` (§4 the noir look, §5 the bridge contracts, §6 the site, §8 adding a
simulation, §9 pitfalls, **§12 the Stirling-Motor: the closest relative, most parts are reused**), `roadmap.md` §1 and
§5. Template: `stirling/` (page) and `unity-simulations/Assets/Stirling/` (scene setup, physics assembly, tests,
oscilloscope, instruments, sound).


## 1 Why this experiment, and what the simulation adds

Exp. 1 treats cycles and the second law in VL 24–25; the Otto and Diesel cycles are the textbook examples next to
Carnot and Stirling. The lecture can show a cutaway model, nothing that runs and burns. The simulation shows:

- **The four strokes over two turns**, in slow motion: valves opening and closing, the charge drawn in, compressed,
  burnt, pushed out. Combustion is the event of each cycle (the Stirling-Motor's opposite: there the heat comes in
  through the wall all the time, here inside the gas once per cycle). Each page names the contrast and links to the
  other in its text only (no cross-links, design notes §6).
- **Otto against Diesel on one engine and one oscilloscope**: heat added almost at constant volume (spark, fast burn:
  a sharp peak) against almost at constant pressure (self-ignition, burning while the piston moves: a plateau).
- **Compression ratio and efficiency**: η rises with ε; Otto runs into knocking, Diesel needs a high ε to ignite at all.
- **Part load**: Otto throttles the intake (the pumping loop grows, efficiency falls), Diesel only injects less.
- **The energy balance** per cycle: fuel energy → work, exhaust, cooling; η next to the ideal cycle's.


## 2 The apparatus (estimated, like the others; "Maße geschätzt")

**A single-cylinder four-stroke engine with a glass cylinder** (Carlo, 2026-11-29: "use the glass one, mention it in
the text — educational purposes, so we have this freedom"). It is modelled on the optical research engines (quartz
liner, the flame visible), built for the camera; the page says that real engines are steel and that such glass
engines exist for research. One engine for both modes: the head carries **a spark plug and an injector**; the
Benzin / Diesel switch decides which one acts, and the compression ratio range changes with it (see §3, a movable
cylinder head / head spacer as on research engines and the classic variable-compression test engines, so one
apparatus covers ε ≈ 6–22).

From top to bottom:
- **Head** (dark steel, cooling fins): spark plug in the middle, injector beside it, two valves (intake, exhaust)
  opened by **rocker arms and push rods from a camshaft** turning at half crank speed (timing gears visible): the
  valve train is a strong mechanical picture and shows "two turns per cycle" by itself.
- **Glass cylinder** (bore ≈ 80 mm, stroke ≈ 88 mm, ≈ 440 cm³): through it the piston (light steel, rings), the valve
  heads dipping in when open, the charge, the flame.
- **Intake pipe with a throttle flap** (visible, it turns with the load in Otto mode) and an **exhaust pipe** (dark
  steel). No fuel tank or carburettor detail.
- **Open crankcase** below as on the Stirling (conrod and crank visible), **flywheel**, a **brake** (the Stirling's
  Prony brake or an eddy-current brake disc) for the load, a **starter** (electric motor and belt, as the Stirling's
  motor: it also drives the engine without fuel, "geschleppt", for the motored loop).
- **Instruments**: the Stirling's oscilloscope (§4), a twin dial instrument (exhaust temperature, head/coolant
  temperature), and a tachometer dial if the HUD isn't enough.

Size ≈ 55 cm tall; camera ≈ 1.2 m; the shared-palette proportions (floor 1.4 camera distances, pool ≈ 0.4–0.5).


## 3 Physics (Carlo: "your choice" — this is the choice)

Plain C# assembly `CombustionPhysics`, double, RK4 or RK45 in crank angle at a fixed step (≈ 0.25–0.5° CA), tested
with `dotnet test` like the Stirling. **A one-zone, crank-angle-resolved model** (the standard "0D" engine model):
true enough for the loop, the efficiencies, the pumping loop and the limits, without being a combustion simulation.

- **Cylinder**: one zone of ideal gas (mass m, temperature T, composition as a burnt fraction); V(θ) from the slider
  crank with the compression ratio ε (clearance volume from ε); first law with mass flows:
  d(mu)/dt = −p dV/dt + Q̇_comb − Q̇_wall + Σ ṁ h.
- **Gas properties**: c_p(T) linear (or two-range polynomial) for air and for burnt gas, mixed by the burnt fraction;
  κ falls with temperature (that is what makes the real loop smaller than the air-standard one). Fuel: lower heating
  value ≈ 43 MJ/kg for both; stoichiometric air/fuel 14.7 (petrol) and 14.5 (diesel).
- **Gas exchange through the valves**: the compressible orifice equation (choked or not) with lift curves from the
  cam; intake from the plenum (Otto: after the throttle, its pressure from a throttle-area model; Diesel: unthrottled
  at 1 bar), exhaust into 1 bar. So the pumping loop, the residual gas and the throttling losses come out of it.
- **Combustion: Wiebe functions**, x_b(θ) = 1 − exp(−a ((θ − θ₀)/Δθ)^(m+1)):
  Otto: from the spark (ignition timing a parameter, MBT ≈ 25–30° before TDC), Δθ ≈ 50°, a = 5, m = 2;
  Diesel: start after an **ignition delay** from a correlation (Hardenberg–Hase: depends on T and p at injection, so
  a cold, low-ε engine doesn't ignite), then a double Wiebe (a short premixed spike + the long diffusion part, its
  length growing with the injected quantity).
- **Wall heat**: Hohenberg or a simplified Woschni (h depends on p, T, mean piston speed) against a wall at the
  head's temperature.
- **Knock (Otto)**: a Livengood–Wu integral ∫ dt/τ(p, T) over the unburnt end gas (Douaud–Eyzat ignition delay); when
  it reaches 1 before the burn ends, the cycle knocks: marked (sound, a flash in the end gas, the HUD), not simulated
  chemistry. With the default fuel this puts the knock limit near ε ≈ 10–11 at full load and MBT timing.
- **Shaft**: flywheel, friction (Chen–Flynn-like: a + b·p_max + c·n), brake; starter as on the Stirling (set speed).
- **Ideal cycles for comparison** (helper on the scope): air-standard Otto (two isentropes, heat at constant volume)
  and Diesel (heat at constant pressure, cut-off ratio from the injected heat), same ε, same heat per cycle;
  η_Otto = 1 − ε^(1−κ).

Tests (EditMode + `dotnet test`):
- Motored (no fuel): the loop is closed and its area small and negative (heat loss + pumping); compression peak
  pressure ≈ ε^κ.
- With instantaneous heat release at TDC, no wall heat, no valves (closed cycle): η equals the air-standard Otto
  formula; with release at constant pressure: the Diesel formula.
- Energy per cycle: fuel heat = work + wall heat + exhaust enthalpy − intake enthalpy (to the step's accuracy).
- η rises with ε (Otto and Diesel); Otto knocks above its limit at full load, not below; Diesel doesn't ignite at
  low ε / cold, does at the default.
- Throttling: pumping work more negative, efficiency lower at the same brake power.
- Brake power with a maximum against the load / an idle speed that settles.


## 4 The look

1. **The flame** — the shot. **Otto**: a thin, faint flame front spreading as a sphere from the spark plug, its
   radius from the burnt *volume* fraction (two-zone *rendering* of the one-zone model: burnt gas behind the front,
   unburnt ahead), **faint blue-violet as it really is** (Carlo, 2026-11-29: an exception to "no blue"), a short bright
   spark first. **Diesel**: the spray plumes from the injector (particles), then the yellow-orange luminous soot flame
   along them (the warm accent of roadmap §5), dying out during expansion. Knock: a brief flicker in the end gas.
2. **The charge** made visible (helper, as the Stirling's gas): motes drawn in through the intake valve, compressed,
   coloured by temperature, pushed out through the exhaust; the residual gas stays. The Stirling's `GasMotes` is the
   starting point.
3. **The glass**: the Stirling's (`StirlingGlass`, URP Lit premultiplied). Combustion light should light the inside:
   a point light at the flame (intensity from the heat release rate), no shadows.
4. **The oscilloscope** (the Stirling's): pV, now over 720° per cycle; afterglow over one to two cycles. Consider a
   **log p – log V** mode (compression and expansion become straight lines, the pumping loop becomes readable) and a
   **p over crank angle** mode (how engine labs show it): decide while building, at most one extra mode as a switch on
   the scope. The ideal cycle as a dashed overlay with its temperatures/η.
5. **Speed**: an idling engine turns 800–1500 rpm: the Stirling's 36° picture limit and flywheel blur apply all the
   time at 1×, so the teaching tabs start in deep slow motion (Tempo down to 0.01×, extend the Stirling's range);
   combustion lasts ~ 5 ms, at 0.02× a quarter second: visible.
6. **Sound** (off by default, the Stirling's button): firing once per two turns, the Otto hum against the Diesel's
   hard knock, the intake hiss, real knocking as a metallic ping.


## 5 Scenarios, controls, helpers (German UI, formal "Sie", short texts, no apparatus numbers)

Mode switch **Benzin | Diesel** (segmented, in *Versuch*, on every tab; it keeps the tab and restarts the engine).

| Tab | Content |
|---|---|
| **Viertakt** | Very slow, one engine, the four strokes named on the scope (Ansaugen, Verdichten, Arbeiten, Ausstoßen), valves and flame. |
| **Otto und Diesel** | Real time / slow, both modes at their typical ε: the loop's peak against the plateau; the ideal cycles dashed. |
| **Verdichtung** | Slider ε: η rises; Benzin knocks above the limit, Diesel doesn't ignite below its. |
| **Teillast** | Slider Last: Otto closes the throttle (pumping loop grows), Diesel injects less (no throttle). |

Panel *Versuch*: Benzin | Diesel, the tab's sliders (Verdichtung, Last / Drosselklappe, Zündzeitpunkt maybe on
Verdichtung). *Anzeige* chips: Ladung (motes), Idealer Prozess, Energiefluss, Stroboskop. Toolbar: pause, restart,
Starten (red primary: the starter turns it until it fires), Tempo, Ton.

HUD: Drehzahl, Verdichtung, Leistung, Wirkungsgrad (and the ideal cycle's), Spitzendruck; Klopfen / Zündaussetzer as
notices.


## 6 Bridge (draft; document as a §5 table in design_notes when built)

`CombustionBridge` on `WebBridge`, `source: "combustion"`. Commands: `ApplyPreset {fuel: "petrol" | "diesel",
compression, load, sparkDeg, startRpm, phases, timeScale, paused, show}`, `SetFuel`, `SetCompression`, `SetLoad`,
`SetSpark`, `SetHelpers {charge, ideal, energy, strobe, labels}`, `SetTimeScale`, `SetPaused`, `SetSound`, `SetView`,
`Restart`, `Start`. State ~10 Hz: `run, time, fuel, rpm, crankDeg (0–720), stroke, pressure, volume, tGas, workPerCycle,
power, efficiency, idealEfficiency, peakPressure, knocking, misfire, timeScale, actualTimeScale, lagging, paused`.


## 7 Building it, in milestones

1. Physics assembly + tests (the model decides how the loops look; check them against textbook loops first).
2. Look: engine with valve train, glass, the oscilloscope reused; screenshots to Carlo before the combustion
   visuals.
3. Flame (Otto front, Diesel sprays and soot flame), charge motes, knock flicker; screenshots.
4. Page `combustion/` (tabs, Benzin | Diesel switch, HUD, sound), start-page row 04 (*Thermodynamik ·
   Kreisprozesse*, after the Stirling-Motor), thumbnail `assets/thumbs/combustion.svg` (greyscale, the flame as the one
   light), build profile *Web - Combustion - Release*, `SimBuild` item → `../combustion/sim`.
5. `design_notes.md`: §1, §2, §5 table, a new section; README; roadmap status.

Unity: `Assets/Combustion/` with `CombustionScene.unity` (file copy of `StirlingScene.unity`: its light and
instruments fit), `Physics/` (asmdef `CombustionPhysics`), `Scripts/`, `Tests/EditMode/`, `Editor/CombustionSceneSetup.cs`
(rerunnable steps *Combustion → …*; §9 pitfalls: TMP positions via a parent, no steps in Play mode, values that live
on components set in the setup, not only as script defaults). Reuse by copying from `Assets/Stirling` or, better,
move the Stirling's oscilloscope, instruments, sound and picture limit into `Assets/Shared` when they are needed
twice (keep GUIDs, as the materials' move in design notes §4).


## 8 Lessons from the Stirling-Motor to carry over

- Serialized values on components override script defaults: tuning changes belong in the setup script.
- Chrome on small parts facing the camera blooms into white dots (knobs, posts): dark steel there.
- Leads and cables run along the apparatus and the floor, never in arcs through the air.
- Labels drawn on top (overlay) must hide together with what they label.
- High rpm against the frame rate: the picture limit (`maxDegreesPerFrame`) and the flywheel blur on the true speed.
- Temperature needs instruments (Carlo, 2026-11-28): thermometers and named isotherms were added late on the Stirling;
  plan them from the start here.
- Expect several screenshot rounds for the look; the physics was right first time because it was tested first.


## 9 Decisions (2026-11-29)

| Question | Decision | By |
|---|---|---|
| One entry or two | **One entry**, a Benzin / Diesel switch on one engine | Carlo (proposed), Claude agreed |
| Physics | **One-zone, crank-angle-resolved** model with valve flow, Wiebe combustion, wall heat, knock integral, ignition delay (§3) | Claude (Carlo: "your choice") |
| Otto flame colour | **Faint blue-violet, as real**: an exception to "no blue" | Carlo |
| Glass engine | **Yes**, the optical research engine, mentioned in the text ("educational purposes, so we have this freedom") | Carlo |

Still to decide while building, on screenshots: the extra oscilloscope mode (log p – log V or p(θ)); eddy-current
brake or the Prony brake; flame rendering technique (mesh front with a shader vs particles); whether the starter is
its own tab or only a button.
