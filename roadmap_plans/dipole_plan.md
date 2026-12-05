# Plan — Hertzscher Dipol und Lecher-Leitung

Handoff for the Claude session that builds it. Written 2026-12-04 at Carlo's request (roadmap 3.25, Elektrodynamik,
Experimentalphysik 2). **Status 2026-12-04: draft. Ask Carlo the questions of §9 first** (each has a
recommendation), then build. Nothing is built yet. Once built, the decisions move to a section in `design_notes.md`,
which then supersedes this plan.

Read first: `README.md`, `design_notes.md` (§4 the noir look, §5 the bridge contracts, §6 the site, §8 adding a
simulation, §9 pitfalls, §12–§13 the latest examples: `NoirBuild`, instruments, the glowing coil), `roadmap.md` §1,
§2b and §5. Template: `Assets/Stirling/` and `Assets/Combustion/` (scene setup on `NoirBuild`, physics assembly,
tests), `Assets/Shared/Shaders/LightShaft.shader` (a custom URP shader that works on Web).


## 1 Why this experiment, and what the simulation adds

The lecture shows electromagnetic waves with a decimetre-wave kit: a transmitter feeds a half-wave dipole, a second
dipole with a small lamp lights up in front of it — only when it is parallel (polarisation), brighter when closer;
a metal plate behind it makes a standing wave; on a Lecher line (two parallel wires) a sliding lamp finds the nodes,
λ/2 apart, and gives c = λ f. Everything that matters is invisible: the field itself, the wave detaching from the
antenna, the standing wave's pattern. The simulation shows:

- **The field lines of the radiating dipole**, computed exactly and slowed down by about 10⁹ (stated on the page):
  near the antenna they belong to it and snap back; from about λ/4 on they close into loops and travel away. The
  picture Hertz drew in 1889, here moving.
- **Near field and far field**: the 1/r³ … 1/r terms, the far field's sin²θ pattern (no radiation along the axis).
- **Polarisation**: turning the receiver dims its lamp as cos² of the angle; at 90° it is dark.
- **The standing wave** in front of a reflector: nodes and antinodes of E, the field lines no longer travelling.
- **The Lecher line**: voltage and current as standing waves along the wires, their envelopes drawn over the line;
  short-circuited vs. open end; the wavelength measured with the lamp and a ruler, c = λ f.


## 2 The apparatus (estimated; "Maße geschätzt")

A lecture kit at **f ≈ 434 MHz** (the ISM band such kits use; λ = c/f ≈ 69 cm), on one long black table in the spot:

- **The transmitter**: a dark box with a dial and the dipole on top (two rods, ≈ 2 × 16 cm, i.e. a half-wave dipole
  slightly shortened), fed in the middle; a small red pilot lamp is the palette's red marker, if wanted.
- **Receiving dipoles** on stands: a half-wave dipole with a small incandescent lamp in its middle, turnable about the
  line of sight (polarisation), movable along the table; a short probe dipole for mapping the field.
- **A reflector**: a large dark metal plate on a stand (dark steel, matte: a large surface).
- **The Lecher line**: two parallel wires (≈ 4 cm apart, ≈ 1.6 m long, more than two wavelengths) on insulating
  posts, coupled to the transmitter by a small loop; a sliding short bar with a lamp in it (lights at current maxima)
  and a sliding lamp across the wires (lights at voltage maxima); a ruler along the line.
- The lamps glow like the Stirling's coil (`CoilGlow`: black-body colour from the filament temperature): the warm
  accent of the page.

Tabs show and hide parts of the kit (one scene, one WebGL load).


## 3 Physics

Plain C# assembly `DipolePhysics`, double, tested with `dotnet test`. Everything here is closed-form or nearly: the
work is in the drawing, not the solver.

- **The half-wave dipole's exact field** for the usual thin-antenna assumption (a sinusoidal current along the rods):
  Schelkunoff's closed form for H_φ, E_ρ and E_z in terms of the distances R₁, R₂ to the rods' ends and r to the
  feed point (any antenna textbook, e.g. Balanis ch. 8 / King). It is exact everywhere outside the wire for that
  current, near field included. The **Hertzian (short) dipole** as a second, simpler case (the textbook's formulas;
  a switch or the first tab) — its picture is the classic one.
- **Field lines**: the fields are axisymmetric and TM, and ∇ × H = ε₀ ∂E/∂t gives ∂E/∂t = ∇(ρH_φ) × φ̂ / (ε₀ρ). So
  **the E-field lines in a meridian plane are the contour lines of the stream function ψ = Re(ρ Ĥ_φ e^{iωt} / (iω))**
  (ρH_φ a quarter period shifted; careful: contours of ρH_φ at the same instant are the lines of ∂E/∂t): no
  integration of field lines, no seeds to place, and the lines close into the detaching loops by themselves. B-field
  lines are circles round the axis, their strength ∝ H_φ.
- **Power**: the Poynting vector, the far field's sin²θ (Hertzian) or cos²(π/2 cos θ)/sin²θ (half-wave) pattern,
  the radiated power and the radiation resistance (≈ 73 Ω for λ/2) as checks.
- **The receiver**: the open-circuit voltage from the incident E along the receiving dipole (its effective length),
  the lamp's power into its resistance, its filament temperature (a thermal time constant of ≈ 0.1 s), so turning it
  dims it as cos²; brightness ∝ 1/r² in the far field. The receiver doesn't disturb the field (stated).
- **The reflector**: an infinite conducting plane by an image dipole (exact for a large plate far from its edges):
  standing waves, E's tangential part zero at the plate, the first maximum λ/4 in front of it.
- **The Lecher line**: a transmission line with c (air), a small loss so that nodes are deep but not black, fed at
  one end, ended open or by the short bar at a chosen place: V(z) and I(z) as standing waves (reflection factor ±1);
  the lamps' power from V across or I through them; resonance when the line's length fits.

Tests (EditMode + `dotnet test`):
- The field formulas satisfy Maxwell numerically: div E = 0 and the curl relations off the antenna (finite
  differences, to 10⁻⁶ relative).
- Far field: |E| ∝ 1/r and the angular pattern; along the axis no radiation; the time-averaged Poynting flux through
  spheres of different radii is the same (energy conserved), and gives R_rad ≈ 73 Ω for λ/2 (≈ 80 π² (l/λ)² for a
  short dipole).
- Field lines: ψ is constant along E (E · ∇ψ = 0 at every phase), and the drawn loops match E from the formulas.
- Reflector: tangential E vanishes on the plane; the standing wave's nodes at multiples of λ/2 from it.
- Lecher: nodes λ/2 apart; with a short, current maximum and voltage node at the short, the opposite for open; c = λ f.
- Receiver: lamp power ∝ cos² of the angle and ∝ 1/r² far out.


## 4 The look

1. **The field lines** — the shot: drawn by a **custom URP shader on transparent planes through the dipole's axis**
   (meridian half-planes, two to four of them, turnable): the fragment computes ψ from the closed form and draws a
   thin glowing line wherever it crosses a multiple of a step (fwidth for constant width), fading with distance and
   at the planes' edges; additive, like `LightShaft`. Cheap, crisp at any zoom, animated for free, WebGL2-safe. The
   time in the shader is the slowed-down phase from the controller.
2. Option: a horizontal plane (the equatorial plane) showing the B-field circles or the wave fronts as rings
   travelling outwards (|E| as a faint glow).
3. **The Lecher line's helpers**: envelopes |V(z)| and |I(z)| as glowing curves above the wires, the instantaneous
   values as a moving pattern; optionally E across and B round the wires in a cross-section.
4. **The lamps** glow with their filament temperature (the Stirling's `CoilGlow`), the only warm light.
5. **Slow motion**: the factor ≈ 10⁹ is not a Tempo setting but the page's premise: the wave is shown at 0.2 – 1
   cycles per second (a slider "Zeitlupe" in cycles per second), stated in the text with the real frequency.
6. Light: a long, flat apparatus on a table: a soft spot from the side plus the table's black; the field lines are
   self-lit and carry the picture.


## 5 Scenarios, controls, helpers (German UI, formal "Sie", short texts, no apparatus numbers)

| Tab | Content |
|---|---|
| **Abstrahlung** | The dipole alone, the field lines detaching (Hertzian ↔ λ/2 as a switch, or Hertzian first); near and far field. |
| **Polarisation** | The receiver turned about the line of sight; its lamp as cos²; moved away: 1/r². |
| **Stehende Welle** | The reflector behind the receiver; the probe moved along: nodes and antinodes; the field lines standing. |
| **Lecher-Leitung** | Short bar or open end; the sliding lamp; the envelopes; the wavelength read on the ruler, c = λ f. |

Panel *Versuch*: the tab's controls (receiver angle and distance, reflector distance, the bar's position, the lamp's
position, short | open). *Anzeige*: Feldlinien E, Magnetfeld B, Wellenfronten, Spannung und Strom (Lecher),
Abstrahlcharakteristik (the polar pattern as a faint surface). Toolbar: pause, Neustart, Zeitlupe slider (cycles per
second shown), no sound (or a faint transmitter hum: §9).

HUD: Frequenz, Wellenlänge, the receiver's lamp power (relative), angle, distance; in the Lecher tab the lamp's
position and the measured node spacing.


## 6 Bridge (draft; document as a §5 table in design_notes when built)

`DipoleBridge`, `source: "dipole"`. Commands: `ApplyPreset {antenna: "hertz" | "halfwave", receiverAngleDeg,
receiverDistance, reflector, reflectorDistance, lecherEnd: "short" | "open", barPosition, lampPosition, cyclesPerSecond,
paused, show}`, `SetHelpers {eLines, bLines, fronts, lecherEnvelopes, pattern, labels}`, the tab's setters, `SetPaused`,
`SetView`, `Restart`. State ~10 Hz: `phaseDeg, frequencyMHz, wavelength, receiverPower, receiverAngleDeg,
receiverDistance, lampPower, nodeSpacing, paused`.


## 7 Building it, in milestones

1. Physics assembly + tests (closed forms, checked against Maxwell numerically).
2. The field-line shader on one plane with the closed form ported to HLSL (keep C# and HLSL in step: a test can sample
   the C# side; the shader's look checked on screenshots); screenshots to Carlo early — it is the page.
3. The kit (transmitter, dipoles, lamps, reflector, Lecher line), the light; screenshots.
4. Page `dipole/`, start-page row (Elektrodynamik: a topic heading on the start page once the list grows, design
   notes §6), thumbnail `assets/thumbs/dipole.svg` (greyscale: the loops detaching), build profile, `SimBuild` item.
5. `design_notes.md`: §1, §2, §5 table, a new section; README; roadmap status.

Unity: `Assets/Dipole/` with `DipoleScene.unity` (a file copy of `StirlingScene.unity`), `Physics/` (asmdef
`DipolePhysics`), `Scripts/`, `Shaders/DipoleField.shader`, `Tests/EditMode/`, `Editor/DipoleSceneSetup.cs` on `NoirBuild`.


## 8 Lessons to carry over (Stirling, Verbrennungsmotor)

- Serialized values on components override script defaults: tuning changes belong in the setup script.
- Chrome on small parts facing the camera blooms into white dots: dark steel there (the dipole rods are the exception
  worth testing: thin bright rods are the apparatus).
- Cables along the apparatus and the table, never in arcs through the air.
- Labels drawn on top hide together with what they label.
- Physics tested first, the look in screenshot rounds.


## 9 Questions for Carlo (ask before building; recommendations first)

| Question | Recommendation |
|---|---|
| Field-line colours | **E white (glowing), B a faint yellow** (as L on the Kreisel), each its own chip; or both in greys, told apart by shape (loops in planes vs. circles round the axis). |
| Which dipole | **Both: the Hertzian dipole in Abstrahlung (the textbook picture), the half-wave dipole of the kit everywhere else** (a switch in Abstrahlung). |
| The slow-motion statement | **"Eine Milliarde Mal langsamer"** in the text, the real frequency in the HUD; no Tempo slider in the usual sense. |
| Wave fronts in the equatorial plane | **Yes, as a chip** (rings travelling out make the "wave" obvious from above). |
| Lecher line on the same page | **Yes, as the fourth tab** (the roadmap's combination): it shares the transmitter and the wavelength. |
| Sound | **None** (a transmitter makes no sound; the lamps don't either). |
