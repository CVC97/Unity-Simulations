# Plan — Elektromotor und Generator

Handoff for the Claude session that builds it. Written 2026-12-04 at Carlo's request (roadmap 3.22, Elektrodynamik,
Experimentalphysik 2: Lorentzkraft, Induktion). **Status 2026-12-04: draft. Ask Carlo the questions of §9 first**
(each has a recommendation), then build. Nothing is built yet. Once built, the decisions move to a section in
`design_notes.md`, which then supersedes this plan.

Read first: `README.md`, `design_notes.md` (§4 the noir look, §5 the bridge contracts, §6 the site, §8 adding a
simulation, §9 pitfalls, §12–§13: `NoirBuild`, the oscilloscope, dial instruments, the motor and belt, the picture
limit for fast rotation, sound), `roadmap.md` §1, §2b and §5. Template: `Assets/Stirling/` and `Assets/Combustion/`.


## 1 Why this experiment, and what the simulation adds

Lorentz force and induction are two sides of one machine: a current in a magnetic field feels a force (motor), a
conductor moved in a field gets a voltage (generator), and the generator's current brakes it (Lenz). The lecture
shows it with a conductor swing and a demonstration machine whose parts can be swapped; the motor runs, the
generator lights a lamp. What the hall can't show:

- **The force on each conductor** as a vector, the field it sits in, the current's direction in every part of the
  winding — and the commutator reversing the current at the right moment, in slow motion.
- **One machine, both ways**: the back EMF that grows with the speed and limits the current (why a motor draws a large
  current when it starts), and the generator that gets harder to turn as soon as it delivers current.
- **The voltage over time** on the oscilloscope: alternating with slip rings, pulsing direct with the commutator.


## 2 The apparatus (estimated; "Maße geschätzt")

- **The conductor swing (Leiterschaukel)**: a horizontal rod hanging on two flexible leads between the poles of a
  large horseshoe magnet; a power supply with a switch and a polarity switch; it swings in or out.
- **The demonstration machine** (one machine, parts swapped by the tab, as the real lecture kit): a stator with two
  pole shoes on a permanent magnet (or an electromagnet: §9), a rotor with one coil (a few turns, visible) on a
  shaft, and either **a commutator** (two half rings) **or two slip rings** with carbon brushes; a hand crank or a
  drive belt from a motor on the other end (the Stirling's motor and belt); a small flywheel.
- **The circuit**: a power supply (voltage dial), a switchable load (a lamp and a resistor), **meters**: an ammeter
  and a voltmeter as dial instruments with a centre zero (they swing both ways: the generator's AC), and the
  **oscilloscope** (the Stirling's, with a new **y–t mode**: voltage over time, and current as a second trace).
- **Magnet colours**: the north pole marked red, the south pole grey (the classic marking, and the palette's red
  marker); windings dark copper → grey (§9).


## 3 Physics

Plain C# assembly `MotorPhysics`, double, RK4 with a fixed step, tested with `dotnet test`.

- **The conductor swing**: a pendulum of length l with the force F = I L × B on the rod (B from the magnet, uniform
  between the poles, falling off at their edges), gravity and a little air damping; in equilibrium tan α = I L B/(m g).
  Moving, the rod induces a voltage v L B, so a swing with the circuit closed is braked (Lenz) — a tab's "Probieren
  Sie".
- **The machine**: a coil of N turns, area A, at angle φ in the stator's field. Two field shapes: **uniform** (flux
  Φ = B A cos φ: sinusoidal EMF, torque ∝ sin φ, dead points) or **radial pole shoes** (the real machine's: constant
  torque over most of the turn, a trapezoidal EMF). Flux linkage λ(φ) as a function, so torque = I dλ/dφ and EMF =
  ω dλ/dφ come from the same function: energy is conserved by construction.
- **Commutator / slip rings**: the commutator reverses the coil's connection when the brushes cross the gap (a
  switching angle and a short overlap where the coil is shorted by the brush: the commutation); slip rings never
  switch. The circuit: U = R I + L dI/dt + EMF (with the switching sign), the lamp a nonlinear resistor (its
  filament heats: the Stirling's `CoilGlow` for its glow).
- **The shaft**: J dω/dt = torque − friction − load torque; as a generator driven at a set speed (the motor and belt)
  or by a hand crank with a limited torque (it slows down when the load is switched on: Lenz you can feel).
- **Sparks at the commutator**: when the brush leaves a segment while current flows, the coil's ½ L I² goes into a
  spark: a small flash ∝ that energy (a picture of where the energy goes, stated as such).

Tests (EditMode + `dotnet test`):
- Energy per turn: electrical power in = mechanical power out + R I² + d(½ L I²)/dt (to the step's accuracy); the
  torque constant equals the EMF constant (k_t = k_e in SI).
- Motor: no-load speed ≈ U/k (minus friction), starting current U/R, the current falls as the speed rises.
- Generator: EMF amplitude N B A ω (uniform field, slip rings); with a load, the braking torque × ω = the electrical
  power; the commutator rectifies (the mean voltage ≈ 2/π of the peak for a single coil in a uniform field).
- Swing: equilibrium angle tan α = I L B/(m g); polarity or field reversed → the other side; closed circuit damps.
- Commutation: the coil current reverses each half turn; no torque reversal over a turn (the motor turns on).


## 4 The look

1. **The rotor in the field** — the shot: a coil turning between dark pole shoes, the brushes on the commutator, a
   faint spark at every reversal, the oscilloscope beside it drawing the voltage.
2. **Current made visible** (helper): small glowing dots moving along the conductors in the current's direction,
   their density ∝ the current (a picture, not the drift speed: the page says so); reversing at the commutator.
3. **Forces** (helper): red arrows F = I l × B on the coil's sides (the Foucault's red for forces), the torque about
   the axis; on the swing, the force on the rod.
4. **The field** (helper): field lines between the poles (a few, glowing faintly), B as a vector (§9 colour).
5. **Fast rotation**: motors run at thousands of rpm: the Stirling's picture limit (`maxDegreesPerFrame`), the
   flywheel blur and the stroboscope; the demonstration machine is slow (a few hundred rpm), and the teaching tabs
   start in slow motion.
6. Light: the Kreisel's side spot; the magnet and the machine are compact; the red north pole is the colour accent.
7. **Sound** (off by default): the motor's whine with its speed, the commutator's crackle, the lamp's silence.


## 5 Scenarios, controls, helpers (German UI, formal "Sie", short texts, no apparatus numbers)

| Tab | Content |
|---|---|
| **Leiterschaukel** | Switch on: the rod swings out; reverse the current or the magnet: the other way; open circuit vs. closed: swinging it by hand is braked when closed (Lenz). |
| **Gleichstrommotor** | Commutator; the voltage slider; start: the large current falls as the back EMF grows; load: slower, more current. |
| **Generator** | Slip rings ↔ commutator (a switch): AC ↔ pulsing DC on the oscilloscope; the lamp lights with the speed. |
| **Motor und Generator** | One machine: driven by the belt, switch the lamp on: the drive has to work harder (the power at the shaft = the lamp's + losses); free: as a motor. |

Panel *Versuch*: the tab's controls (current, voltage, load, speed, commutator | slip rings, uniform | radial field
if §9 says so). *Anzeige*: Strom, Kräfte, Magnetfeld, Stroboskop. Toolbar: pause, Neustart, Einschalten (red
primary), Tempo (0.01 … 1), sound.

HUD: Spannung, Strom, Drehzahl, Leistung (electrical, mechanical), Gegenspannung (EMF).


## 6 Bridge (draft; document as a §5 table in design_notes when built)

`MotorBridge`, `source: "motor"`. Commands: `ApplyPreset {apparatus: "swing" | "machine", rings: "commutator" |
"slip", field: "radial" | "uniform", mode: "motor" | "generator", voltage, current, load, driveRpm, timeScale, paused,
show}`, `SetHelpers {current, forces, field, strobe, labels}`, the tab's setters, `SetSwitch` (Einschalten),
`SetTimeScale`, `SetPaused`, `SetSound`, `SetView`, `Restart`. State ~10 Hz: `run, time, voltage, current, emf, rpm,
torque, electricalPower, mechanicalPower, swingAngleDeg, lampPower, timeScale, actualTimeScale, lagging, paused`.


## 7 Building it, in milestones

1. Physics assembly + tests (swing, machine with both ring types and both field shapes).
2. Look: magnet, swing, the machine with its swappable parts, meters, oscilloscope (y–t mode); screenshots.
3. Helpers: current dots, forces, field lines, strobe; sparks; screenshots.
4. Page `motor/`, start-page row (Elektrodynamik heading, design notes §6), thumbnail `assets/thumbs/motor.svg`
   (greyscale), build profile, `SimBuild` item.
5. `design_notes.md`: §1, §2, §5 table, a new section; README; roadmap status.

Unity: `Assets/Motor/` with `MotorScene.unity` (a file copy of `StirlingScene.unity`), `Physics/` (asmdef
`MotorPhysics`), `Scripts/`, `Tests/EditMode/`, `Editor/MotorSceneSetup.cs` on `NoirBuild`. The oscilloscope's y–t
mode belongs in the shared copy if the oscilloscope has moved to `Assets/Shared` by then (it is now on three pages).


## 8 Lessons to carry over (Stirling, Verbrennungsmotor)

- Serialized values on components override script defaults: tuning changes belong in the setup script.
- Chrome on small parts facing the camera blooms into white dots: dark steel there (brushes, terminals, knobs).
- Cables along the apparatus and the table, never in arcs through the air (the swing's flexible leads are the one
  exception, and they hang).
- Labels drawn on top hide together with what they label.
- Fast rotation against the frame rate: the picture limit and the blur on the true speed.
- Physics tested first, the look in screenshot rounds.


## 9 Questions for Carlo (ask before building; recommendations first)

| Question | Recommendation |
|---|---|
| Barlow-Rad | **Leave out**: it needs mercury; the conductor swing shows the same force more cleanly. Alternative: a Faraday disc (homopolar) as a fifth tab. |
| Field shape | **Radial pole shoes by default, uniform as a switch in Generator** (the sine wave is the textbook's, the real machine is radial). |
| Copper | **Grey** (palette; the Pohl wheel would have been grey too), unless Carlo wants copper as an accent here. |
| Magnet | **A permanent magnet**, north pole red. An electromagnet (field current as a slider, the shunt/series motor) only if the page should go further than the lecture. |
| B colour | **Faint yellow** (as L on the Kreisel and B on the dipole page, if decided so there), forces red. |
| Leiterschaukel on this page | **Yes, the first tab** (the roadmap's combination): it introduces F = I L × B before the rotor. |
| Sound | **Yes, off by default**: the whine and the commutator's crackle are characteristic. |
