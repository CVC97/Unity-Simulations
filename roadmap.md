# Roadmap — simulation ideas

Candidates for the next simulations, collected 2026-11-27 along the Vorlesungsplan Experimentalphysik 1
(WiSe 26/27) and beyond it. One is picked at a time; when one is started it gets a plan in `roadmap_plans/` (as `foucault_plan.md`) and,
once built, a section in `design_notes.md`. Update the status column here.

**Strong visuals have priority** (Carlo, 2026-11-27): we use a game engine, so experiments that look impressive in the
noir look (metal under one spot, glowing traces and particles on black, bloom) come first, as long as the physics is
true and they teach something from the lecture.


## 1 What every simulation should have

Taken from the two built ones (`design_notes.md`):

- **It shows what the hall can't**: a different frame (Erde ↔ Sterne), Zeitraffer or Zeitlupe, settings no real
  apparatus reaches, quantities you can't see (vectors, cones, a live plot).
- **True physics**, no exaggeration (Foucault: real Earth rotation, Zeitraffer instead). An idea that needs faked
  numbers to be visible is marked as such below.
- **Helpers gated by physics**, switches only say what *may* be shown; all switches off = the bare experiment.
- **Several scenarios on one page** (tabs = presets), one WebGL load, one apparatus (or one set of apparatus) per scene.
- The **shared grey metals**, colour only for vectors and the red marker; the **light designed for the apparatus'
  shape**; large surfaces near black.
- Physics in a plain C# assembly, tested with `dotnet test`.


## 2 Overview

Rating: **Visual** ★–★★★ (how strong the picture is in the noir look), **Teaching** ★–★★★ (how central to the lecture
and how much the simulation adds over the real demonstration), **Effort** S / M / L (physics + apparatus + page;
the Foucault-Pendel was an L, mostly for the look).

Sorted by suggested priority (visual weighted first). Numbers refer to section 3.

| Prio | # | Experiment | Lecture | Visual | Teaching | Effort | Status |
|---|---|---|---|---|---|---|---|
| 1 | 3.15b | Verbrennungsmotor (Otto / Diesel) | VL 24–25 | ★★★ | ★★★ | M–L | **written** (04; 2026-11-29, `design_notes.md` §13; not yet run in Unity) |
| 2 | 3.10 | Torsionswellenmaschine | VL 20–21, Blatt 11 | ★★★ | ★★★ | S–M | idea |
| 3 | 3.12 | Chladni-Platten | VL 21 | ★★★ | ★★ | M | idea |
| 4 | 3.14 | Gasmodell (Kugelmodell) | VL 22–25, Blatt 7 | ★★★ | ★★★ | M | idea |
| 5 | 3.11 | Wellenwanne | VL 20–21, Blatt 11 | ★★★ | ★★★ | L | idea |
| 6 | 3.6 | Freie Achsen (Tennisschläger) | VL 12–13 | ★★★ | ★★★ | M | idea |
| 7 | 3.8 | Sandpendel (Lissajous) | VL 18 | ★★★ | ★★ | S | idea |
| 8 | 3.4 | Fliehkraftregler | VL 7–8 | ★★★ | ★★ | S–M | idea |
| 9 | 3.9 | Pohl'sches Rad | VL 19 | ★★ | ★★★ | S–M | idea |
| 10 | 3.3 | Drehscheibe | VL 7–8 | ★★ | ★★★ | S–M | idea |
| 11 | 3.1 | Galton-Brett | VL 2 | ★★★ | ★★ | S–M | idea |
| 12 | 3.5 | Kugelstoßpendel | VL 5–6, 9 | ★★★ | ★★ | M | idea |
| 13 | 3.7 | Pendelhemmung (Ankerhemmung) | Blatt 3 (Aufg. 9) | ★★★ | ★★ | M–L | idea |
| 14 | 3.8b | Doppelpendel (Chaos) | VL 18–19 (fringe) | ★★★ | ★ | S | idea |
| 15 | 3.16 | Newtons Eimer | VL 7–8, 14 | ★★ | ★★ | S–M | idea |
| 16 | 3.9b | Gekoppelte Pendel / Wilberforce | VL 19, Präsenzübung 29 | ★★ | ★★★ | S | idea |
| 17 | 3.13 | Kundt'sches Rohr | VL 21 | ★★ | ★★ | M | idea |
| 18 | 3.2 | Bahnen: Rollen, Zykloide, Looping | VL 4–6, 11, Blatt 4, 6 | ★★ | ★★ | S–M | idea |
| 19 | 3.10b | Stehende Seilwelle (Melde) | VL 21, Blatt 11 | ★★ | ★★ | S | idea |
| 20 | 3.1b | Affenschuss | VL 3–4, 7 | ★★ | ★★★ | S | idea |
| 21 | 3.6b | Maxwell'sches Rad | VL 11 | ★★ | ★★ | S | idea |
| 22 | 3.5b | Luftkissenbahn (Stöße) | VL 9, Blatt 3, 5 | ★ | ★★★ | S | idea |
| 23 | 3.9c | Zungenfrequenzmesser | VL 19, Blatt 10 | ★ | ★★ | S | idea |
| 24 | 3.17 | Kartesischer Taucher | VL 14, Blatt 7 | ★ | ★★ | S | idea |
| – | – | Foucault-Pendel | VL 7–9 | | | | **built** (01) |
| – | – | Vorlesungskreisel | VL 11–13 | | | | **built** (02) |
| – | – | Stirling-Motor | VL 24–25 | | | | **built** (03; 2026-11-29, `design_notes.md` §12) |

Not recommended, with reasons: section 4.


## 3 The ideas, in lecture order

Each entry: the **shot** (the one picture the page is remembered by), what the simulation adds, scenarios (tabs),
helpers (Anzeige), physics, reuse, risks. Folder names are suggestions.

### Messen und Statistik (VL 2)

#### 3.1 Galton-Brett — `galton/`
- **Shot**: thousands of chrome balls pour through a field of steel pins and pile up into a Gauss curve; the spot
  glints on every ball.
- **Adds**: as many balls and rows as wanted, fast; a bias the real board can't have.
- **Tabs**: Normal; Wenige Reihen ↔ Viele Reihen (width ∝ √n); Schief (tilted board, p ≠ ½); Kleine Stichprobe
  (20 balls: how far from the curve?).
- **Helpers**: Gauss curve over the bins, mean and σ, bin counts.
- **Physics**: 2D disc collisions with the pins (own solver, restitution < 1), or per-pin left/right with p and a
  ballistic hop between pins: the second is honest for the statistics and much cheaper. Decide in the plan.
- **Risks**: thousands of balls on phones (GPU instancing needed); the only fit for the first weeks.

#### 3.1b Affenschuss — `monkey-shot/` (naming: maybe "Zielscheibe" instead of a monkey)
- **Shot**: in slow motion a bullet flies its parabola while the target drops from its holder; they meet.
- **Adds**: a switch to the **free-falling frame**: there the bullet flies straight at a floating target. This
  links Wurf (VL 3–4) to Bewegte Bezugssysteme (VL 7).
- **Tabs**: Langsam (meets low), Schnell (meets high), Ohne Schwerkraft, Fallendes Bezugssystem.
- **Helpers**: velocity vectors, g arrows, trace, the line of sight.
- **Physics**: trivial. Effort is the apparatus and the slow-motion staging.

### Massepunkte, Erhaltungssätze (VL 3–6)

#### 3.2 Bahnen: Rollen, Zykloide, Looping — `tracks/`
One apparatus kit of steel rails; the tabs swap the track (one WebGL load).
- **Shot**: balls race side by side on glowing rails; the winner surprises.
- **Tabs**: Rollwettbewerb (solid/hollow cylinder, sphere, ring down one slope: Aufg. 17 Trägheitsmoment);
  Brachistochrone (straight, circle, cycloid: Aufg. 10 Zykloidbewegung); Tautochrone (balls released from different
  heights on a cycloid arrive together); Looping (minimum height, 2.7 R for a rolling ball).
- **Helpers**: energy bars (potential / translation / rotation), velocity vector, stop clock per ball.
- **Physics**: 1D along a parametrised track with rolling constraint; contact loss in the looping.
- **Adds**: predict first (a "Tipp abgeben" step on the page?), then race; Zeitlupe at the finish.

#### 3.5 Kugelstoßpendel (Newton's cradle) — `cradle/`
- **Shot**: five chrome balls on V-shaped wires, the purest chrome-under-spotlight object there is.
- **Adds**: Zeitlupe into the collision (the pulse travelling through the touching balls); why exactly one ball
  flies out (momentum *and* energy); what changes with unequal masses or a soft ball.
- **Tabs**: 1 / 2 / 3 Kugeln; Ungleiche Massen; Inelastisch (one soft ball); Mit Spalt vs. Berührend.
- **Helpers**: momentum and energy bars per ball, contact force.
- **Physics**: Hertz contact (F ∝ δ^1.5) with tiny substeps; the real cradle's slow drift to "all swing together"
  comes out of it. Getting it right is the effort.

#### 3.5b Luftkissenbahn (Stöße) — `air-track/`
- **Shot**: gliders on a long steel profile; modest.
- **Adds**: a **Schwerpunktsystem** switch (the collision looks symmetric there); Teilchenexplosion (Aufg. 8);
  elastic/inelastic (Aufg. 13/14) at any mass ratio.
- **Physics**: trivial. Low visual; maybe as tabs of 3.5 instead of its own page.

### Bewegte Bezugssysteme (VL 7–9)

#### 3.3 Drehscheibe — `turntable/`
- **Shot**: a puck glides straight across a turning disk while its trace on the disk curls into a spiral; switching
  the camera into the disk's frame makes the room turn instead.
- **Adds**: the Foucault idea in seconds, at room scale: Labor ↔ Drehscheibe switch, centrifugal and Coriolis
  forces appear only in the rotating frame.
- **Tabs**: Gleiten (puck from the centre outwards); Zuwerfen (a ball thrown to a partner on the edge misses);
  Pendel auf der Drehscheibe (the lab-sized Foucault pendulum); Rollende Kugel (see risks: a surprise tab).
- **Helpers**: F_Z, F_C (red, as on Foucault), velocity, traces in both frames at once.
- **Physics**: simple. **Risk**: a *rolling* ball on a turning table does not go straight in the lab: it circles
  at 2/7 Ω. Use a gliding puck (air cushion) or a thrown ball for the main tabs; the rolling ball is a good puzzle.

#### 3.4 Fliehkraftregler — `governor/`
- **Shot**: two steel balls swing out on their arms as the spindle speeds up, the sleeve rises, a lever closes a
  valve; motion blur and glints on the spinning parts.
- **Adds**: a co-rotating camera (centrifugal force balances g and tension) vs. the lab (centripetal force bends the
  path); the threshold ω² = g / l below which the balls hang.
- **Tabs**: Hochfahren (slow ramp); Regelung (load changes, the governor holds the speed); Mitrotierend.
- **Helpers**: forces at a ball in both frames, ω.
- **Physics**: conical pendulum + motor with a load; S. The apparatus is the work, and it is a beautiful one.

#### 3.16 Newtons Eimer — `bucket/`
- **Shot**: a dark liquid surface curving into a paraboloid that mirrors the spot as a growing ring (a liquid mirror).
- **Adds**: spin-up and spin-down (the water lags); co-rotating view (the surface is perpendicular to g + centrifugal).
- **Physics**: the steady surface z = ω²r²/2g is exact; the spin-up needs a simple viscous model, honest only
  qualitatively. Liquid stays neutral black/grey (no blue).
- Also fits Hydrostatik (VL 14).

### Starre Körper (VL 10–13)

#### 3.6 Freie Achsen / Tennisschlägertheorem — `free-axes/`
- **Shot**: a steel block tumbling end over end in the black void, flipping every few seconds, while its L arrow
  stands perfectly still.
- **Adds**: a real throw lasts a second; here it lasts forever, without gravity (a free-falling frame) and with the
  Poinsot construction: the polhode drawn on the inertia ellipsoid, body cone rolling on space cone (non-circular
  cones: new pictures next to the Kreisel's).
- **Tabs**: Größte Achse (stable), Mittlere Achse (the flip), Kleinste Achse (stable), Mit Dissipation (a flexible
  body slowly moves from the smallest to the largest axis: Explorer 1, 1958).
- **Helpers**: L (yellow), ω (white), the ellipsoid, polhode, cones.
- **Physics**: Euler's equations with quaternions, RK4 (the Kreisel's `GyroscopeModel` is a symmetric top in Euler
  angles and can't be reused for the body; the helpers and arrows can).

#### 3.6b Maxwell'sches Rad — `maxwell-wheel/`
- **Shot**: a heavy steel wheel spins down its two threads and climbs back, with a jolt at the bottom.
- **Adds**: energy bars translation ↔ rotation; the thread tension spike at the turning point; a slider for the
  wheel's moment of inertia.
- **Physics**: S. Could be a tab of 3.2.

#### 3.7 Pendelhemmung (Ankerhemmung) — `escapement/`
- **Shot**: a steel escape wheel ticks forward tooth by tooth while the anchor rocks with the pendulum; close-ups of
  gears are where a game engine shines.
- **Adds**: Zeitlupe into one tick (the impulse that keeps the pendulum going); remove the escapement and watch it
  decay; energy flow from the weight to the pendulum.
- **Tabs**: Uhr, Zeitlupe, Ohne Hemmung, (Graham vs. Rückfallende Hemmung?).
- **Physics**: pendulum + escape wheel with impulsive contacts on profiled teeth; M–L for the geometry. Aufg. 9.
- Would want the tick as sound (section 5).

### Schwingungen (VL 18–19)

#### 3.8 Sandpendel / Lissajous — `sand-pendulum/`
- **Shot**: a thin stream of white sand falls from a swinging funnel and draws a slowly closing Lissajous figure on
  the black floor; the stream glints in a shaft from above.
- **Adds**: the figure builds in Zeitraffer; the frequency ratio as a slider; drift when it's slightly off.
- **Tabs**: 1 : 1 (phase → ellipse), 1 : 2, 2 : 3, Verstimmt (the figure turns over).
- **Physics**: Y-pendulum (Blackburn): two pendulum lengths in two directions, ratio √(L₁/L₂); with damping. Reuses
  Foucault's light (oculus shaft), trace and floor.

#### 3.8b Doppelpendel (Chaos) — `double-pendulum/`
- **Shot**: five steel double pendulums released almost identically, on top of each other; after a few swings they
  fan out, each tip drawing its own glowing trace.
- **Adds**: sensitivity to the start made visible; small angles (two normal modes) vs. large (chaos).
- **Physics**: S. Not in the plan as a topic; a crowd-puller, low priority on teaching.

#### 3.9 Pohl'sches Rad — `pohl/`
- **Shot**: the wheel and its pointer, the eddy-current brake's magnet; a resonance curve growing point by point next
  to it. Modest as a picture, the classic as a lecture experiment.
- **Adds**: a sweep that takes 20 min in the hall done in seconds; amplitude *and* phase at once.
- **Tabs**: Frei (damping slider), Erzwungen (drive frequency), Resonanzkurve (automatic sweep), Chaos (extra mass
  on the wheel).
- **Helpers**: the curve, the phase as an angle between drive and wheel pointers, Zeigerdiagramm.
- **Physics**: S. The wheel is copper in reality, grey here (palette).

#### 3.9b Gekoppelte Pendel / Wilberforce — `coupled-pendula/`
- **Shot**: two steel pendulums with a spring; energy wandering back and forth. Wilberforce: a steel spring
  bobbing and twisting in turns, a strong tab.
- **Adds**: start the normal modes exactly (tabs); the beat as a plot; coupling slider. Präsenzübung 29.
- **Physics**: S. Reuses pendulum code.

#### 3.9c Zungenfrequenzmesser — `reed-meter/`
- **Shot**: a row of steel reeds, only one sways. Modest; maybe a tab of 3.9. Aufg. 28.

### Wellen (VL 20–21)

#### 3.10 Torsionswellenmaschine — `wave-machine/`
- **Shot**: a long row of steel rods on a torsion wire; a pulse runs along it, the spot glinting off each rod as it
  turns. A whole row of moving metal in the light.
- **Adds**: Zeitlupe; a stroboscope mode; the envelope of a standing wave as a glowing line.
- **Tabs**: Festes Ende / Loses Ende (reflection with and without phase jump); Stehende Welle (Aufg. 31);
  Übergang (two sections of different rod length, partial reflection); Anpassung (a matching section, no reflection);
  Grenzfrequenz (the discrete chain stops passing waves).
- **Helpers**: envelope, wave speed marker, incoming/reflected parts separately.
- **Physics**: N coupled torsion oscillators, symplectic integrator; S. Apparatus: a few hundred instanced rods.

#### 3.10b Stehende Seilwelle (Melde) — `standing-string/`
- **Shot**: a white string vibrating in the shaft; under the stroboscope it freezes or crawls slowly.
- **Adds**: stroboscope frequency slider; the modes as the drive is tuned. Aufg. 31. Could be a tab of 3.10.

#### 3.11 Wellenwanne — `ripple-tank/`
- **Shot**: a lamp above shines through the rippling water onto the floor: bright and dark rings of a caustic
  (shadowgraph), exactly as the real ripple tank projects them. Moving the source makes a Mach cone.
- **Adds**: source speed beyond the wave speed; frozen frames; any obstacle.
- **Tabs**: Punktquelle; Doppler (Aufg. 32); Machscher Kegel; Interferenz (two sources); Beugung am Spalt /
  Doppelspalt; Reflexion.
- **Helpers**: wavefront circles of the moving source, wavelength, the cone angle sin α = c/v.
- **Physics**: 2D wave equation on a grid, on the GPU. **Risk**: Unity Web is WebGL2 (no compute shaders; WebGPU
  still experimental) → ping-pong render textures with fragment shaders; the caustic render is its own work. Real
  water waves are dispersive; this would be the non-dispersive equation. L, the flagship candidate.

#### 3.12 Chladni-Platten — `chladni/`
- **Shot**: white sand on a black steel plate jumps when a tone sounds, then gathers into sharp nodal figures;
  change the frequency and it scatters and regroups.
- **Adds**: any frequency, any plate; the mode shape as a height map on demand.
- **Tabs**: Quadratisch, Rund, Geigenform (?), Lycopodium (fine powder goes to the *antinodes*: Faraday's surprise).
- **Helpers**: the plate's deflection exaggerated, nodal lines, the frequency vs. the eigenfrequencies.
- **Physics**: plate modes precomputed offline (Ritz or FE in Python, stored as textures), the drive as a sum near
  resonance; grains hop with a kick ∝ local acceleration and settle where it is small. Honest for the pattern.
  10 k grains on the CPU are fine. Wants sound (section 5).

#### 3.13 Kundt'sches Rohr — `kundt/`
- **Shot**: cork dust in a tube forms rows of fine ridges at the antinodes, heaps at the nodes.
- **Adds**: speed of sound from the spacing; another gas.
- **Risk**: a glass tube (palette): render only its edges and the dust. M.

### Hydrostatik (VL 14)

#### 3.17 Kartesischer Taucher — `diver/`
- **Shot**: modest. Pressure on the bottle, the diver sinks. Aufg. 19 Archimedes. Low priority.

### Thermodynamik (VL 22–25)

#### 3.14 Gasmodell (Kugelmodell) — `gas-model/`
- **Shot**: hundreds of steel balls rattling in a flat box under a heavy piston, glints everywhere; a speed histogram
  settling into the Maxwell curve beside it.
- **Adds**: the histogram (impossible in the hall), one tracked ball, temperature as a slider (the shaking floor).
- **Tabs**: Druck und Temperatur (piston height); Maxwell-Verteilung; Brownsche Bewegung (one big ball, its glowing
  random-walk trace); Barometrische Höhenformel (gravity on, no piston: Aufg. 20); Mischung (light and dark balls
  mixing: entropy, VL 25).
- **Helpers**: histogram with the theoretical curve, velocity vectors of a few balls, the tracked ball's path.
- **Physics**: hard spheres, event-driven or small-step with cell lists; a thermal wall instead of a real shaker
  (a shaken granular gas deviates from Maxwell). Glass walls as edges.

#### 3.15 Stirling-Motor — `stirling/`
- **Shot**: the flywheel turning, displacer and piston running out of phase, while the pV loop is drawn in light.
- **Adds**: the cycle as a live pV diagram, the area as work; run it backwards as a heat pump.
- **Tabs**: Motor; Ohne Last / Mit Last; Rückwärts (Wärmepumpe); Ideal vs. real loop.
- **Physics**: Schmidt analysis (isothermal spaces) for p(crank angle), flywheel with friction and load. M.
- **Risks**: glass cylinder (edges only, or a thin dark glass that only shows its rim highlights). The hot end may
  glow (section 5: a selective accent); the cold end stays grey.

#### 3.15b Verbrennungsmotor (Otto / Diesel) — `combustion/`
Carlo, 2026-11-29: one entry with a Benzin / Diesel switch, the neighbour of the Stirling-Motor (external heat, closed
gas ↔ internal combustion, gas exchanged every cycle). Plan: `roadmap_plans/combustion_plan.md`; written 2026-11-29,
`design_notes.md` §13 (which supersedes the plan).
- **Shot**: a single-cylinder four-stroke engine with a glass cylinder (an optical research engine, made for the
  camera; the page says so): in slow motion the valves open, the charge is drawn in and compressed, a flame spreads
  from the spark plug (Otto) or burns from the injector's spray (Diesel), while the oscilloscope draws the loop.
- **Adds**: the four strokes over two turns in slow motion; Otto ↔ Diesel on one engine and one oscilloscope (the
  loop's peak against a plateau); compression ratio and efficiency, the knock limit (Otto) and the ignition limit
  (Diesel); Otto's throttle and its pumping loop against Diesel's quantity control.
- **Tabs**: Viertakt; Otto und Diesel; Verdichtung; Teillast.
- **Physics**: a one-zone, crank-angle-resolved model: real gas exchange through the valves, Wiebe heat release
  (Otto fast, Diesel premixed + diffusion), wall heat loss; knock by a Livengood–Wu integral, Diesel ignition delay
  from a correlation. Not a combustion simulation, but true enough for the loop and the efficiencies.
- **Reuse**: oscilloscope, instruments, crank and flywheel, the 36° picture limit, sound, the Stirling's glass.
- **Colour**: Diesel flame yellow-orange (soot); the Otto flame faint blue-violet as it is — an exception to "no blue"
  (Carlo, 2026-11-29).


## 4 Not recommended

| Idea | Why not |
|---|---|
| Real hydrodynamics (Magnus, Bernoulli, Torricelli jets, Aufg. 23–26) | A real flow simulation is either faked or very expensive. If wanted: analytic potential flow drawn as streamlines, not water. Torricelli jets alone (v = √2gh) would be easy but water rendering on black is hard to make look good. |
| Ostabweichung (Aufg. 11) | ≈ 1.4 cm from a 100 m tower in Göttingen: invisible without exaggeration, against the "true physics" rule. At best a small tab with a magnified inset. |
| SRT (VL 7, Aufg. 12) | No apparatus to put under the spot; better as 2D diagrams. |
| Drehschemel | Needs a person in the scene; without one (stool + weights) it is weak. |
| Balkenwaage, Statik (VL 10, Aufg. 15) | Nothing moves for long; low visual. |
| Atwood-Maschine (Aufg. 7) | Low visual, little to add. |
| Stokes-Fall (Aufg. 25) | Easy but a ball falling slowly in a column is all there is. |
| Steiner / Drillachse | Low visual; possible as a tab of 3.2 or 3.6b. |


## 5 Decisions (Carlo, 2026-11-28)

- **Sound**: allowed where it serves, **off by default** (a toolbar button). The site has none yet: the first
  simulation with sound sets the pattern in `sim.js` (browsers start audio only after a click anyway).
- **Colour beyond vectors**: allowed if it fits the dark noir, "Sin City" style: a single selective accent in a
  grey world (a glowing heater, a flame), not a coloured scene.
- **Combining**: allowed where it serves; decided per simulation. Candidates: 3.2 + 3.6b (tracks, Maxwell wheel),
  3.5 + 3.5b (collisions), 3.9 + 3.9c (resonance), 3.10 + 3.10b (waves on rods and string).
- **Otto flame blue** (Carlo, 2026-11-29): an exception to "no blue" for the Verbrennungsmotor, because a premixed
  petrol flame is blue-violet; everything else keeps the rule.
- **Plots: in the scene, as an instrument** (Carlo, 2026-11-28, with the Stirling-Motor): an oscilloscope with a
  phosphor trace beside the apparatus, not an SVG on the page: more real and more impressive. The pattern for Pohl,
  the gas model and any later plot (`roadmap_plans/stirling_plan.md` §4.7).
