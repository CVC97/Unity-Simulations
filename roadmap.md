# Roadmap — simulation ideas

Candidates for the next simulations, collected 2026-11-27 along the Vorlesungsplan Experimentalphysik 1
(WiSe 26/27) and beyond it; electrodynamics (Experimentalphysik 2) added 2026-12-04 (section 2b, section 3 from 3.18);
**optics, atomic and quantum physics, nuclear and particle physics and solid-state physics** added 2026-12-10 (Carlo:
the roadmap goes beyond the first two semesters; sections 2c–2f, section 3 from 3.26). One is picked at a time; when
one is started it gets a plan in `roadmap_plans/` (as `foucault_plan.md`) and, once built, a section in
`design_notes.md`. Update the status column here.

**Numbering**: the idea numbers (3.1, 3.5b, …) are fixed once given, because plans and design notes refer to them; new
ideas get the next free number and go under their field in section 3, not in numeric order. Only the Exp. 1 plan is in
the repository so far: in the tables 2b–2f the Lecture column names the topic; Carlo may provide the lecture plans
later, then replace it with the VL numbers.

| Field | Overview | Ideas |
|---|---|---|
| Mechanik, Wärme, Statistik (Exp. 1) | 2 | 3.1–3.17 |
| Elektrodynamik (Exp. 2) | 2b | 3.18–3.25 |
| Optik | 2c | 3.26–3.33, 3.50 |
| Atom- und Quantenphysik | 2d | 3.34–3.40 |
| Kern- und Teilchenphysik | 2e | 3.41–3.45 |
| Festkörperphysik | 2f | 3.46–3.49 |
| Across all fields: the strongest next candidates | 2g | |

**Strong visuals have priority** (Carlo, 2026-11-27): we use a game engine, so experiments that look impressive in the
noir look (metal under one spot, glowing traces and particles on black, bloom) come first, as long as the physics is
true and they teach something from the lecture.


## 1 What every simulation should have

Taken from the built ones (`design_notes.md`):

- **It shows what the hall can't**: a different frame (Erde ↔ Sterne), Zeitraffer or Zeitlupe, settings no real
  apparatus reaches, quantities you can't see (vectors, cones, a live plot).
- **True physics**, no exaggeration (Foucault: real Earth rotation, Zeitraffer instead). An idea that needs faked
  numbers to be visible is marked as such below.
- **Helpers gated by physics**, switches only say what *may* be shown; all switches off = the bare experiment.
- **Several scenarios on one page** (tabs = presets), one WebGL load, one apparatus (or one set of apparatus) per scene.
- The **shared grey metals**, colour only for vectors and the red marker; the **light designed for the apparatus'
  shape**; large surfaces near black. Exceptions are single accents decided per simulation (section 5); in optics
  **spectral colours are allowed** (Carlo, 2026-12-10), computed from the wavelengths, not painted.
- **Things too small or too fast to see** (a slit, a nucleus, a contact of 120 µs) are shown with a stated
  magnification or slowdown ("10¹⁴-fach vergrößert", "8,7 · 10⁸-fach langsamer"), never silently scaled.
- Physics in a plain C# assembly, tested with `dotnet test`.


## 2a Overwiev: Mechanik, Wärme (Experimentalphysik 1)

Rating: **Visual** ★–★★★ (how strong the picture is in the noir look), **Teaching** ★–★★★ (how central to the lecture
and how much the simulation adds over the real demonstration), **Effort** S / M / L (physics + apparatus + page;
the Foucault-Pendel was an L, mostly for the look).

Sorted by suggested priority (visual weighted first). Numbers refer to section 3.

| Prio | # | Experiment | Lecture | Visual | Teaching | Effort | Status |
|---|---|---|---|---|---|---|---|
| 1 | 3.15b | Verbrennungsmotor (Otto / Diesel) | VL 24–25 | ★★★ | ★★★ | M–L | **built** (05; 2026-11-29, `design_notes.md` §13; run and built by Carlo, live since `site-v1.0.5`) |
| 2 | 3.16 | Newtons Eimer | VL 7–8, 14 | ★★★ | ★★ | M | **written** (02; 2026-12-05, `design_notes.md` §14; set up and built in batch mode, seen only in a headless browser) |
| 3 | 3.10 | Torsionswellenmaschine | VL 20–21, Blatt 11 | ★★★ | ★★★ | S–M | idea |
| 4 | 3.12 | Chladni-Platten | VL 21 | ★★★ | ★★ | M | idea |
| 5 | 3.14 | Gasmodell (Kugelmodell) | VL 22–25, Blatt 7 | ★★★ | ★★★ | M | idea |
| 6 | 3.11 | Wellenwanne | VL 20–21, Blatt 11 | ★★★ | ★★★ | L | idea |
| 7 | 3.6 | Freie Achsen (Tennisschläger) | VL 12–13 | ★★★ | ★★★ | M | idea |
| 8 | 3.8 | Sandpendel (Lissajous) | VL 18 | ★★★ | ★★ | S | idea |
| 9 | 3.4 | Fliehkraftregler | VL 7–8 | ★★★ | ★★ | S–M | idea |
| 10 | 3.3 | Drehscheibe | VL 7–8 | ★★ | ★★★ | S–M | idea |
| 11 | 3.1 | Galton-Brett | VL 2 | ★★★ | ★★ | S–M | **written** (07, own field "Statistische Physik"; 2026-12-05, `design_notes.md` §16; set up and built in batch mode, seen only in a headless browser) |
| 12 | 3.5 | Kugelstoßpendel | VL 5–6, 9 | ★★★ | ★★ | M | **written** (01, Mechanik, tag "Erhaltungssätze"; 2026-12-10, `design_notes.md` §18; all of the plan's recommendations; set up and built in batch mode, seen only in a headless browser) |
| 13 | 3.7 | Pendelhemmung (Ankerhemmung) | Blatt 3 (Aufg. 9) | ★★★ | ★★ | M–L | idea |
| 14 | 3.8b | Doppelpendel (Chaos) | VL 18–19 (fringe) | ★★★ | ★ | S | idea |
| 15 | 3.9b | Gekoppelte Pendel / Wilberforce | VL 19, Präsenzübung 29 | ★★ | ★★★ | S | idea |
| 16 | 3.13 | Kundt'sches Rohr | VL 21 | ★★ | ★★ | M | idea |
| 17 | 3.2 | Bahnen: Rollen, Zykloide, Looping | VL 4–6, 11, Blatt 4, 6 | ★★ | ★★ | S–M | idea |
| 18 | 3.10b | Stehende Seilwelle (Melde) | VL 21, Blatt 11 | ★★ | ★★ | S | idea |
| 19 | 3.1b | Affenschuss | VL 3–4, 7 | ★★ | ★★★ | S | idea |
| 20 | 3.6b | Maxwell'sches Rad | VL 11 | ★★ | ★★ | S | idea |
| 21 | 3.5b | Luftkissenbahn (Stöße) | VL 9, Blatt 3, 5 | ★ | ★★★ | S | idea |
| 22 | 3.9c | Zungenfrequenzmesser | VL 19, Blatt 10 | ★ | ★★ | S | idea |
| 23 | 3.17 | Kartesischer Taucher | VL 14, Blatt 7 | ★ | ★★ | S | idea |
| – | – | Foucault-Pendel | VL 7–9 | | | | **built** (01) |
| – | – | Vorlesungskreisel | VL 11–13 | | | | **built** (03) |
| – | – | Stirling-Motor | VL 24–25 | | | | **built** (04; 2026-11-29, `design_notes.md` §12) |

Not recommended, with reasons: section 4.


## 2b Overview: Elektrodynamik (Experimentalphysik 2)

Added 2026-12-04 (Carlo). No lecture plan for Experimentalphysik 2 is in the repository yet: the Lecture column names
the topic; replace it with the VL numbers once the plan is there. Same ratings, its own priority order (the
semester comes after Exp. 1). Ideas in section 3, from 3.18.

| Prio | # | Experiment | Lecture | Visual | Teaching | Effort | Status |
|---|---|---|---|---|---|---|---|
| 1 | 3.21 | Fadenstrahlrohr (e/m) und Elektronenstrahlröhre | Lorentzkraft | ★★★ | ★★★ | S–M | idea |
| 2 | 3.23 | Lenzsche Regel: Thomsonscher Ring, Magnet im Rohr, Waltenhofen | Induktion | ★★★ | ★★★ | M | idea |
| 3 | 3.18 | Feldlinienbilder: Grieß in Öl, Eisenfeilspäne | Elektro- und Magnetostatik | ★★★ | ★★★ | M | idea |
| 4 | 3.25 | Hertzscher Dipol und Lecher-Leitung | Elektromagnetische Wellen | ★★★ | ★★★ | M | **written** (07; 2026-12-06, `design_notes.md` §17; set up and built in batch mode, not yet seen in a browser) |
| 5 | 3.19 | Millikan-Versuch | Elementarladung | ★★★ | ★★★ | M | idea |
| 6 | 3.20 | Bandgenerator (Van de Graaff), Spitzenwirkung, Funken | Elektrostatik | ★★★ | ★★ | M–L | idea |
| 7 | 3.24 | Schwingkreis und Tesla-Transformator | Schwingkreis | ★★★ | ★★ | M–L | idea |
| 8 | 3.22 | Elektromotor und Generator (Leiterschaukel, Barlow-Rad) | Lorentzkraft, Induktion | ★★ | ★★★ | M | **written** (06; 2026-12-05, `design_notes.md` §15; set up and built in batch mode, seen only in a headless browser) |


## 2c Overview: Optik (Experimentalphysik 3)

Added 2026-12-10. Light on black is the noir look itself: beams made visible in fog (as in the hall with a fog
machine; `LightShaft` from the Foucault-Pendel), the red HeNe laser as the one accent, and spectral colours where the
physics makes them (section 1). Ideas in section 3, from 3.26.

| Prio | # | Experiment | Lecture | Visual | Teaching | Effort | Status |
|---|---|---|---|---|---|---|---|
| 1 | 3.50 | GINIX: Röntgenholographie im Kegelstrahl (Carlo's wish, 2026-12-11) | Röntgenoptik, Holographie (beyond the lecture) | ★★★ | ★★ | M–L | **built** (2026-12-11, `ginix/`, design notes §19; seen headless only) |
| 2 | 3.29 | Beugung und Interferenz am Laser | Wellenoptik | ★★★ | ★★★ | S–M | idea |
| 3 | 3.28 | Prisma, Spektrum, Regenbogen | Dispersion | ★★★ | ★★ | M | **plan** (2026-12-12, `roadmap_plans/spectrum_plan.md`; effort there M–L) |
| 4 | 3.26 | Brechung, Totalreflexion, Lichtleiter, Luftspiegelung | Geometrische Optik | ★★★ | ★★★ | S–M | idea |
| 5 | 3.32 | Seifenhaut und Newtonsche Ringe | Interferenz an dünnen Schichten | ★★★ | ★★ | M | **built** (2026-12-11, `thin-films/`, design notes §21; seen headless only) |
| 6 | 3.30 | Michelson-Interferometer | Interferometrie, Kohärenz | ★★★ | ★★★ | S–M | idea |
| 7 | 3.31 | Polarisation, Brewster, Spannungsoptik | Polarisation | ★★★ | ★★ | M | idea |
| 8 | 3.27 | Linsen, Abbildung, Abbildungsfehler | Geometrische Optik | ★★ | ★★★ | M | idea |
| 9 | 3.33 | Lichtgeschwindigkeit (Zahnrad, Lichtpuls) | Lichtgeschwindigkeit | ★★ | ★★ | S–M | idea |


## 2d Overview: Atom- und Quantenphysik (Experimentalphysik 4)

Added 2026-12-10. Glow experiments in glass tubes: strong pictures, and what matters (single electrons, energy levels,
probabilities) is invisible in the hall. Glow colours of gases and phosphors are allowed (section 5). Related ideas elsewhere:
Millikan (3.19), Fadenstrahlrohr (3.21). Ideas in section 3, from 3.34.

| Prio | # | Experiment | Lecture | Visual | Teaching | Effort | Status |
|---|---|---|---|---|---|---|---|
| 1 | 3.36 | Doppelspalt, Teilchen für Teilchen | Welle-Teilchen-Dualismus | ★★★ | ★★★ | S | idea |
| 2 | 3.34 | Franck-Hertz-Versuch | Quantisierte Energieniveaus | ★★★ | ★★★ | M | idea |
| 3 | 3.35 | Elektronenbeugungsröhre | Materiewellen | ★★★ | ★★★ | S–M | idea |
| 4 | 3.39 | Spektrallampen, Balmer-Serie, Natriumflamme | Atomspektren | ★★★ | ★★★ | S–M | idea |
| 5 | 3.37 | Stern-Gerlach-Versuch | Spin, Messung | ★★ | ★★★ | M | idea |
| 6 | 3.40 | Röntgenröhre und Bragg-Spektrometer | Röntgenstrahlung | ★★ | ★★★ | M | idea |
| 7 | 3.38 | Photoeffekt (Zinkplatte, Gegenfeldmethode) | Lichtquanten | ★★ | ★★★ | S | idea |


## 2e Overview: Kern- und Teilchenphysik

Added 2026-12-10. Tracks and counts on black: the cloud chamber is perhaps the strongest noir picture of any
experiment on this list. The counting experiments belong with the Galton-Brett's statistics. Ideas in section 3,
from 3.41.

| Prio | # | Experiment | Lecture | Visual | Teaching | Effort | Status |
|---|---|---|---|---|---|---|---|
| 1 | 3.41 | Nebelkammer | Strahlung und ihr Nachweis | ★★★ | ★★★ | M | **built, not yet seen** (2026-12-11, `cloud-chamber/`, design notes §20; physics tested, the scene not yet set up or built) |
| 2 | 3.42 | Rutherford-Streuung (und Potentialberg) | Atomkern, Streuung | ★★ | ★★★ | S–M | idea |
| 3 | 3.45 | Funkenkammer (kosmische Myonen) | Teilchennachweis | ★★★ | ★★ | M | idea |
| 4 | 3.43 | Zerfall und Zählstatistik (Geigerzähler) | Radioaktivität | ★★ | ★★★ | S | idea |
| 5 | 3.44 | Kettenreaktion (Mausefallen-Modell) | Kernspaltung | ★★★ | ★★ | M | idea |


## 2f Overview: Festkörperphysik

Added 2026-12-10. Much of it is abstract (bands, Fermi surfaces); these four have an apparatus worth the spot. A
two-mass chain (acoustic and optical branch) fits as a tab of the Torsionswellenmaschine (3.10), not as its own page.
Ideas in section 3, from 3.46.

| Prio | # | Experiment | Lecture | Visual | Teaching | Effort | Status |
|---|---|---|---|---|---|---|---|
| 1 | 3.46 | Supraleiter: Meißner-Effekt und Flussverankerung | Supraleitung | ★★★ | ★★ | M | idea |
| 2 | 3.47 | Ferromagnetismus: Curie-Rad, Hysterese, Barkhausen | Magnetismus | ★★★ | ★★ | M | idea |
| 3 | 3.48 | Bragg-Reflexion am Mikrowellen-Kristall | Kristallstruktur | ★★ | ★★★ | S–M | idea |
| 4 | 3.49 | Hall-Effekt | Ladungsträger | ★ | ★★★ | S | idea |


## 2g Across all fields: the strongest next candidates

The visual-first rule applied to every table (written 2026-12-10, a suggestion; the plans already open come first):
**Nebelkammer** (3.41), **Beugung und Interferenz am Laser** (3.29), **Torsionswellenmaschine** (3.10),
**Doppelspalt, Teilchen für Teilchen** (3.36: small effort, and the quantum twin of the Galton-Brett),
**Fadenstrahlrohr** (3.21), **Prisma und Regenbogen** (3.28), **Franck-Hertz** (3.34), **Supraleiter** (3.46).
Apart from these, Carlo's own wish: **GINIX** (3.50).


## 3 The ideas, by field and in lecture order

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
- Plan: `roadmap_plans/galton_plan.md` (2026-12-05). Built 2026-12-05 (`design_notes.md` §16): Bernoulli per pin
  with drawn hops, and the fifth tab "Echte Stöße" with real collisions (Carlo); on the start page in its own field
  "Statistische Physik" as 07.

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
- Plan: `roadmap_plans/cradle_plan.md` (2026-12-10): automatic Zeitlupe at each impact (≈ 10⁴ slower), a scope of
  the contact forces, tabs Kugelstoßpendel, Zeitlupe (Berührend | Mit Spalt), Andere Kugel (incl. lead), Abklingen
  only if the physics shows the drift; questions for Carlo in its §9. Built 2026-12-10 with all recommendations; the
  physics shows the drift (half the energy swings together after ≈ 22 impacts), so Abklingen is the fourth tab.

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
Picked 2026-12-04 (Carlo) as the next simulation. Plan: `roadmap_plans/bucket_plan.md`. **Written 2026-12-05**
(`design_notes.md` §14): ink with rheoscopic flakes, the frame switch, the liquid-mirror tab; no glycerol, no sound.
- **Shot**: a dark liquid surface curving into a paraboloid that mirrors the spot as a growing ring (a liquid mirror).
- **Adds**: spin-up and spin-down (the water lags); co-rotating view (the surface is perpendicular to g + centrifugal).
- **Physics**: the steady surface z = ω²r²/2g is exact; the spin-up needs a simple viscous model, honest only
  qualitatively. Liquid stays neutral black/grey (no blue). (The plan refines this: Wedemeyer's spin-up model, the
  surface from the radial pressure balance of the computed velocity profile.)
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

#### 3.9b Gekoppelte Pendel / Wilberforce — `coupled-pendula/`
- **Shot**: two steel pendulums with a spring; energy wandering back and forth. Wilberforce: a steel spring
  bobbing and twisting in turns, a strong tab.
- **Adds**: start the normal modes exactly (tabs); the beat as a plot; coupling slider. Präsenzübung 29.
- **Physics**: S. Reuses pendulum code.

#### 3.9c Zungenfrequenzmesser — `reed-meter/`
- **Shot**: a row of steel reeds, only one sways. Modest; resonance (Pohl'sches Rad is off the list). Aufg. 28.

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


### Elektrodynamik (Experimentalphysik 2; added 2026-12-04)

The same rules as above (section 1). Two things recur here: **glow and sparks** (electron beams, gas discharges,
sparks) are the strongest pictures but are often coloured in reality (violet, blue-green): each needs a colour
decision like the Otto flame's (section 5), and grey-white is often honest enough (sparks, the beam's core); and
**the hidden quantity is the field or the current**, so the helpers draw field lines and current loops computed from
the same physics that moves the apparatus.

#### 3.18 Feldlinienbilder: Grieß in Öl, Eisenfeilspäne — `field-lines/`
One page, two kits that make the same kind of picture: white grains on black.
- **Shot**: semolina grains in a dark oil dish line up into chains between two electrodes the moment the voltage is
  switched on; iron filings on a black plate jump into the rings round a current-carrying wire when tapped.
- **Adds**: the field computed and drawn over the grains (does the picture match?); any electrode or magnet shape;
  switching the field on and off; tapping as a slider.
- **Tabs**: Punktladung, Dipol, Plattenkondensator, Faradayscher Käfig (no chains inside: influence); Stabmagnet,
  gerader Leiter (Ørsted, with compass needles), Spule, Helmholtz-Spulen.
- **Physics**: 2D electrostatics (Laplace on a grid, or point/line charges analytically); Biot–Savart for the
  conductors, dipoles for the magnets; grains as small dipoles (polarised, rotating into the field, attracting each
  other into chains), filings likewise with a "tap" that lets them move. Thousands of grains on the CPU are fine
  (Chladni 3.12 shares the grain code).

#### 3.19 Millikan-Versuch — `millikan/`
- **Shot**: oil droplets glowing like dust in a light beam between two dark capacitor plates, seen through the
  microscope's round field with its scale; one is caught, held still, released.
- **Adds**: many droplets measured in minutes; the histogram of charges falling into steps of e (built as an
  instrument in the scene, as the Stirling's oscilloscope); X-rays (or a radioactive source) changing a droplet's
  charge by one e at a time.
- **Tabs**: Schweben (voltage slider to hold a droplet), Steigen und Fallen (the classic two-speed method), Umladen,
  Statistik.
- **Physics**: Stokes drag with Cunningham's correction, buoyancy, the field, Brownian motion (true at this size,
  and it is why the real measurement scatters). S–M physics, M for the microscope view.
- **Reuse**: the Foucault's light shaft (the illuminating beam), the snow's particle look.

#### 3.20 Bandgenerator, Spitzenwirkung, Funken — `van-de-graaff/`
- **Shot**: a chrome sphere on a column, a belt running inside; a spark jumps to a grounded ball with a crack, its
  branched path white in the bloom.
- **Adds**: the field strength made visible (strongest at the tips: Spitzenwirkung, the "electric wind" blowing a
  candle-like streamer); the voltage building up on an instrument; the spark length against the voltage.
- **Tabs**: Aufladen, Spitzenwirkung, Funkenstrecke, Influenz (a neutral ball pulled near).
- **Physics**: conductors' surface charge (boundary elements, axisymmetric), charging current from the belt, leakage;
  breakdown where the field exceeds ≈ 3 MV/m, the spark's path from a stochastic dielectric-breakdown model (honest as
  a model of the branching, stated on the page). M–L, mostly the spark.
- **Colour**: sparks are white-violet; the glow rule (section 5, 2026-12-10) allows the violet. How much of it shows
  beside the white core: decide on screenshots.

#### 3.21 Fadenstrahlrohr (e/m) und Elektronenstrahlröhre — `electron-beam/`
- **Shot**: a glass sphere between two large Helmholtz rings in the dark; a thin glowing beam leaves the gun and bends
  into a perfect circle; tilting it makes a helix.
- **Adds**: the Lorentz force as a vector on a moving electron (slowed down), the radius from U and I, e/m measured;
  the field of the real coils (Biot–Savart) and its slight inhomogeneity; a second tab with the Braun tube: deflection
  plates and coils writing on a phosphor screen (the instrument of the Stirling and the Verbrennungsmotor explained).
- **Tabs**: Kreisbahn, Schraubenbahn, e/m messen, Braunsche Röhre.
- **Physics**: relativistic-correct (it doesn't matter at 300 V, but costs nothing) motion in E and B, RK4; the glow
  where the beam ionises the gas. S–M. The highest picture-per-effort here.
- **Colour**: the real fine-beam tube glows blue-violet (hydrogen): allowed by the glow rule (section 5, 2026-12-10).

#### 3.22 Elektromotor und Generator — `motor/`
Plan: `roadmap_plans/motor_plan.md` (2026-12-04). **Written 2026-12-05** (`design_notes.md` §15): four tabs
(Leiterschaukel, Gleichstrommotor, Generator, Motor und Generator), no Barlow-Rad; a permanent magnet with curved pole
shoes (radial field) or flat poles; dark copper.
- **Shot**: a rotor coil spinning between dark magnet poles, the commutator sparking faintly, the induced voltage on
  the oscilloscope.
- **Adds**: the torque on each conductor as vectors, the commutator's switching in slow motion; the same machine as a
  generator (crank it: the voltage, AC with slip rings, rectified with the commutator); load on the generator makes
  it harder to turn (Lenz).
- **Tabs**: Leiterschaukel (a swing in a horseshoe magnet: the start), Barlow-Rad, Gleichstrommotor, Generator.
- **Physics**: the coil in a uniform-ish field, the circuit with resistance and inductance, the shaft; S–M physics, M
  apparatus.

#### 3.23 Lenzsche Regel: Thomsonscher Ring, Magnet im Rohr, Waltenhofen-Pendel — `lenz/`
- **Shot**: an aluminium ring shoots up off an iron-cored coil when the current is switched on; a cooled ring flies
  higher; a slit ring stays.
- **Adds**: the eddy currents made visible as glowing loops (the hidden quantity); slow motion of the jump; the
  ring's current and the force on the oscilloscope.
- **Tabs**: Thomsonscher Ring (warm, gekühlt, geschlitzt), Magnet im Kupferrohr (falls slowly, with the current rings
  moving down with it; a glass or cut-away tube), Waltenhofen-Pendel (a plate swinging between poles: braked; a
  slotted plate: free).
- **Physics**: coupled circuits with mutual inductances of coaxial loops (elliptic integrals) for ring and tube
  (the tube as a stack of rings: true and cheap); the plate's eddy currents on a grid (thin sheet, quasi-static).
  The resistivity changes with temperature (the cooled ring).

#### 3.24 Schwingkreis und Tesla-Transformator — `tesla/`
- **Shot**: a Tesla coil's streamers reaching into the dark, a fluorescent tube lighting up in the air nearby.
- **Adds**: the energy swinging between capacitor and coil (bars, the scope); the coupled circuits' beat between
  primary and secondary (the same physics as 3.9b's coupled pendulums: a link in the text); resonance as the coils
  are tuned.
- **Tabs**: Schwingkreis (LC with damping), Gekoppelte Kreise, Tesla-Transformator.
- **Physics**: lumped coupled RLC circuits (true), the spark gap as a switch; the streamers as in 3.20 (a model). M–L.
- **Colour**: streamers are violet: allowed by the glow rule (section 5), tuned on screenshots as in 3.20.

#### 3.25 Hertzscher Dipol und Lecher-Leitung — `dipole/`
Plan: `roadmap_plans/dipole_plan.md` (2026-12-04). **Written 2026-12-06** (`design_notes.md` §17): all the plan's
recommendations (E white, B faint yellow; Hertzian dipole in Abstrahlung with a λ/2 switch; Zeitlupe in cycles per
second; wave fronts; Lecher line as the fourth tab; no sound); in Stehende Welle the field strength as a glow instead of
field lines (with the reflector the field has no stream function). On the start page as 07, the Galton-Brett now 08.
- **Shot**: field lines detaching from a metal dipole rod as closed loops and running out into the dark in glowing
  rings; a small lamp on a receiving dipole lights up when it is parallel, dark when turned.
- **Adds**: the field that can't be seen at all in the hall: the exact near and far field of an oscillating dipole
  (analytic), in slow motion by a factor of 10⁸ or so (stated); polarisation; standing waves on the Lecher line found
  with a sliding lamp.
- **Tabs**: Abstrahlung (the field lines), Polarisation (the receiver turned), Lecher-Leitung (nodes and antinodes),
  Stehende Welle vor einem Spiegel.
- **Physics**: the Hertz dipole's closed-form fields; the Lecher line as a transmission line with a source and a
  short or open end. S–M physics, the field-line drawing is the work.


### Optik (added 2026-12-10)

Three things recur here. **The beam must be seen**: in the hall a fog machine makes it visible, and the simulation does
the same (scattering along the beam, `LightShaft`), so the beam's brightness is the light's intensity. **Glass** (lenses,
prisms, blocks) uses the lesson of the Galton-Brett and Newtons Eimer: no environment reflections, only the light's
highlights and the edges. **Colour from physics**: a wavelength becomes a colour through the CIE matching functions
(white light as a sum over the spectrum), so fringes, spectra and the rainbow have their true colours (section 1).
Lasers: HeNe 633 nm red (the accent), green and blue as switches. The X-ray entry (3.50) is the exception: its beam
is invisible, and its pictures are the holograms on two monitors.

#### 3.26 Brechung, Totalreflexion, Lichtleiter, Luftspiegelung — `refraction/`
- **Shot**: a red laser beam in fog meets a glass half-cylinder on an optical disc with a degree ring; turned past the
  critical angle, the refracted beam fades and the reflected one takes all the light.
- **Adds**: the angle as a slider, Snell's law read off the ring; the brightness of the reflected and transmitted
  beams by Fresnel's equations (true), so total reflection arrives gradually, not with a switch; a beam bent round a
  curve by total reflection, leaking where the bend gets too tight.
- **Tabs**: Brechung (air → glass, glass → air, water); Totalreflexion (critical angle 41,8° for glass); Lichtleiter (a
  bent glass rod, a fibre with a sharp bend); Luftspiegelung (a tank of sugar solution with a density gradient: the
  laser curves down through it, the classic demonstration of a mirage).
- **Helpers**: the normal, the angles with their labels, Fresnel's shares as numbers, the wavefronts (to show why
  the beam bends).
- **Physics**: ray tracing with Fresnel coefficients (both polarisations); the gradient tank by the ray equation
  through n(y). S–M.

#### 3.27 Linsen, Abbildung, Abbildungsfehler — `lenses/`
- **Shot**: on an optical bench, a lit arrow slide, a lens and a screen; a bundle of rays visible in the fog
  converges; the image on the screen sharpens as the screen slides into place.
- **Adds**: the image computed by tracing many rays through the real surfaces, so it blurs honestly out of focus and
  shows the real aberrations: the edge rays focusing short (spherical), coloured fringes in white light (chromatic,
  colours allowed), the stop making it sharper and darker.
- **Tabs**: Sammellinse (object distance as slider, image real/virtual); Abbildungsfehler; Fernrohr (two lenses, the
  angle magnified); Mikroskop.
- **Helpers**: the three construction rays (Mittelpunktstrahl, Parallelstrahl, Brennpunktstrahl), focal points,
  the lens equation with the current numbers.
- **Physics**: sequential ray tracing through spherical surfaces with the glass's dispersion (Sellmeier); the
  screen's image as a Monte Carlo of rays from each object point. M. Teaching-heavy; the picture is quieter.

#### 3.28 Prisma, Spektrum, Regenbogen — `spectrum/`
- **Shot**: a white beam enters a flint-glass prism and fans out into a spectrum on a dark screen; in the rainbow
  tab a sunlit curtain of falling drops in a shaft of light, the bow standing in it, and a dimmer second one outside.
- **Adds**: Newton's experiments (one colour picked out by a slit does not split again; a second prism recombines);
  why a rainbow is at 42° and the second at 51°, with Alexander's dark band between; **the bow moves with the
  camera**: it is not a thing in the room but a direction, which only a free camera can show.
- **Tabs**: Prisma (glass type as switch); Newtons Versuche; Ein Tropfen (a large glass sphere as the drop, rays
  traced through it, the minimum deviation building up the bow); Regenbogen.
- **Helpers**: rays of selected wavelengths through the drop, the angle of minimum deviation, the dispersion curve
  n(λ).
- **Physics**: Sellmeier for glass, the refractive index of water; Descartes' rays with Fresnel weights for the bow's
  brightness (Airy's supernumerary bows as an option); colours by CIE. M.
- **Colour**: the page's purpose; allowed (Carlo, 2026-12-10).
- Plan: `roadmap_plans/spectrum_plan.md` (2026-12-12, at Carlo's request). Its proposals:
  - one dark hall: a bench in thin fog (prism, Newton, the flask) and a rain curtain, the tab choosing the place
  - a water-filled round flask instead of the glass sphere (a glass sphere's bow is at 21°, not 42°), a HeNe laser
    for the single ray
  - the rain lit by sunlight through a high window (parallel, the sun's height a slider); Airy near the bow, checked
    against Lorenz–Mie offline; drop size 0.1–1.5 mm; a polariser
  - the thin films' colour code moved to `Assets/Shared/Physics`
  - effort M–L rather than M

#### 3.29 Beugung und Interferenz am Laser — `diffraction/`
- **Shot**: a red laser in the dark, its beam fanning out behind a slit into a row of spots on a screen metres away;
  a slide changer clicks to a double slit, a grating, a pinhole, a hair.
- **Adds**: slit width and spacing as sliders (the pattern breathing as they change); the **phasor chain** for a point
  on the screen as a helper (the arrows from all parts of the slit adding up, curling closed at a minimum); other
  wavelengths and white light (the grating's spectra, colours allowed); Babinet (hair and slit give the same pattern).
- **Tabs**: Einzelspalt; Doppelspalt; Gitter (lines per mm; white light); Lochblende (Airy rings); Haar (Babinet);
  Nahfeld (the screen moved close: Fresnel's pattern, the Poisson spot behind a disc).
- **Helpers**: the intensity curve over the screen, path differences, the phasor chain (Cornu's spiral in the near
  field), a magnified close view of the slit ("1000-fach vergrößert").
- **Physics**: Fraunhofer in closed form, Fresnel by Fresnel integrals (exact for slits and edges), the round apertures
  numerically; the beam's Gaussian profile; speckle on the screen as an option. S–M. Pairs with the Wellenwanne (3.11)
  and the quantum Doppelspalt (3.36).

#### 3.30 Michelson-Interferometer — `michelson/`
- **Shot**: on a black optical table, a laser, a beam splitter and two mirrors; on the screen a set of red rings that
  spring out of the centre one by one as a micrometer screw moves a mirror.
- **Adds**: the arms' path difference as a helper (magnified, stated), fringes counted into λ; a gas cell filled
  slowly (the refractive index of air); white light, coloured fringes only at zero path difference (coherence
  length); a tilted mirror giving straight fringes. A sentence on LIGO (the same instrument, 4 km arms).
- **Tabs**: Ringe; Wellenlänge messen; Brechzahl von Luft; Weißes Licht.
- **Helpers**: the two beams in different greys, the path difference, the phase at the screen's centre.
- **Physics**: two-beam interference of spherical waves from the two mirror images (exact for the rings), a spectrum
  for the source's coherence. S–M.

#### 3.31 Polarisation, Brewster, Spannungsoptik — `polarisation/`
- **Shot**: a loaded plastic hook between crossed polarisers in white light, its stress showing as bands of colour
  that crowd and shift as the weight grows.
- **Adds**: the field vector as a slowed arrow along the beam; Malus' cos²; the three-polariser surprise (crossed: dark;
  a third one between at 45°: light again); the reflected beam vanishing at Brewster's angle (56° for glass); sugar
  solution turning the plane of polarisation, in white light a coloured helix along the tube.
- **Tabs**: Polarisatoren; Brewster-Winkel; Optische Aktivität; Spannungsoptik (a disc pressed across its diameter, a
  hook, a beam with a notch).
- **Helpers**: the E vector and its components through each polariser, the transmission curve.
- **Physics**: Jones calculus (exact); the disc's stress field in closed form, the other parts' precomputed (FE offline,
  stored as textures); the colours from the retardation integrated over the spectrum. M.

#### 3.32 Seifenhaut und Newtonsche Ringe — `thin-films/`
- **Shot**: a vertical soap film in a wire ring under white light: bands of colour sink slowly as it drains, the top
  turns black just before it bursts.
- **Adds**: the thickness as a helper (a profile beside the film), the colour as a function of thickness, why the
  thinnest film is black (the phase jump at the front face); Newton's rings between a lens and a plate, in white and in
  laser light.
- **Tabs**: Seifenhaut; Newtonsche Ringe; Keil (two glass plates with a hair: straight fringes, the hair's thickness).
- **Physics**: thin-film interference exact (with the phase jumps, both polarisations at the angle); the drainage as a
  simple thinning model of the thickness profile (honest only qualitatively, stated; the swirls of a real film would
  be faked, so none). S–M.
- Plan: `roadmap_plans/thin_films_plan.md` (2026-12-11, at Carlo's request). Its proposals:
  - one station in front of a light box behind the camera, the holder taking the ring, the Newton glass or the wedge
  - the colours by Airy and CIE, white-balanced to a 3200 K lamp
  - monochromatic light from a sodium lamp and an interference filter with a λ slider, not a laser (a laser speckles
    through a diffuser)
  - the Newton glass under three screws, its black spot growing by Hertz
  - the burst at its Taylor–Culick speed, 2000 × slowed down
  - effort M rather than S–M
- Built 2026-12-11 with the plan's recommendations (`design_notes.md` §21, where the departures are recorded: the
  drainage's profile squared, R = 20 m, the monochromatic lights by Airy per pixel, a larger light box).

#### 3.33 Lichtgeschwindigkeit — `speed-of-light/`
- **Shot**: Fizeau's toothed wheel spinning in a beam: the returning light vanishes at one speed and comes back at
  twice that; the lecture's modern version, a light pulse along a long corridor and two traces on the oscilloscope.
- **Adds**: the pulse itself, slowed by about 10⁸ (stated, as on the Dipol page), running out and back while the wheel
  turns on by a tooth; the delay on the scope as the mirror moves away.
- **Tabs**: Zahnrad (Fizeau); Lichtpuls; Drehspiegel (Foucault's method).
- **Physics**: S (kinematics); the look and the slowdown are the work. Reuses the bench oscilloscope.


#### 3.50 GINIX: Röntgenholographie im Kegelstrahl — `ginix/`
Carlo's wish (2026-12-11): the holographic imaging endstation GINIX (Göttingen Instrument for Nano-Imaging with
X-rays) at the P10 beamline of PETRA III, DESY Hamburg. A visualisation, pleasing to look at like the rest of the
site, **not a research tool**. Source of the setup and the physics: Carlo's carpet repository
(`~/Documents/Studium/XRay_Optics_PhD/carpet/`, its `README.md` and `design_notes.md`; a local note, not part of
this repository). Carlo's decisions:
- **No Talbot carpet**: only the holograms, at the **object plane** and at the **detector**.
- They are shown on **two monitors** in the scene, in place of the bench oscilloscope the other pages use (the
  instrument rule of section 5). Images in grey, as in the carpet app.
- **Lattice and object can each be switched off**; when on, each moves along the beam (z).
- **The object is `tiger_safe.png`** (Carlo's picture, a black-and-white tiger) by default; **uploading one's own
  image** if it is not too complicated (see below).

Added 2026-12-11 after Carlo's answers: the tiger is AI-generated (safe to publish); materials and thicknesses of
object and lattice adjustable, the defaults chosen for the look; **8 keV** by default, adjustable; **KB focus or
waveguide** as a switch; the **detector movable only a little** (to match the real distance); a **parameter screen**
(setup, Fresnel numbers, magnifications); **the carpets as an extra tab** after all (proposed: one tab, §9 of the
plan). Plan: `roadmap_plans/ginix_plan.md` (2026-12-11), which supersedes the first proposal below.
**Built 2026-12-11** (`ginix/`, design notes §19): the plan's recommendations for its open questions (one carpet tab,
no photon noise, one order, no sound); the tiger 1 mm wide, carbon in Objekt, tantalum in Gitter und Objekt (tuned on
images). Start page: 09 under the new heading Optik. Then (same day): the tabs Gitter and Objekt merged into "GINIX", and a first tab "Vom Schatten
zum Hologramm" on a small bench of its own (Fresnel numbers only, an absorbing or a phase tiger; plan §10).

Details, the first proposal:
- **Shot**: a long dark endstation: the focusing optics' vacuum tank, the sample stages in a pool of light, a
  flight tube running 5 m into the dark to the detector, and beside it two monitors glowing with the holograms,
  which change as the lattice or the tiger slides along the beam.
- **Setup** (the carpet repo's defaults): 10 keV (λ = 0,124 nm; the notebook used 8 keV), a point source in the
  focus (source size 0 by default, a slider for the real one), the detector at 5,23 m, pixel 3,76 µm with binning 8.
  The lattice: a silicon mesh, period 10 µm, lines 1/3 of it, 8,5 µm thick (almost a pure phase grating, 3 %
  absorption), at 9,07 mm. The object at 150 mm: magnification 35, the field of view there 1,8 mm, the
  back-projected pixel 0,86 µm, Fresnel number 0,04 per pixel (deep in the holographic regime: rich fringes at every
  edge of the tiger). The lattice's period appears as 0,17 mm at the object plane and 5,8 mm on the detector.
- **The monitors**: *Objektebene*: the intensity just behind the object (the lattice's hologram as the object's
  illumination, times the object's absorption), as the detector resolves it (the carpet repo's back-projected pixel).
  A pure phase object is invisible there, which is a lesson in itself; a switch to its **phase** shows the tiger.
  *Detektor*: the hologram of lattice and object, flat-field corrected as at the beamline.
- **Physics**: two Fresnel-scaled propagations (source → lattice → object → detector, each a parallel-beam
  propagation over z_eff = z₁(z₂ − z₁)/z₂ with the lengths scaled by M = z₂/z₁, as in the carpet repo §1). The lattice
  field at the object plane comes from the carpet repo's exact separable unit-cell method; the object's part,
  u (o − 1), has finite support and is propagated with a zero-padded 2D FFT; the detector field is the sum of both
  (the periodic part exact, no seam artefacts: the carpet repo's first lesson). The object's grey value is a
  thickness of a chosen material (δ, β tabulated with xraylib offline: no xraylib in Unity); the source size as a
  Gaussian blur. Lattice before the object only (one ordering, as the carpet app's two-handle slider).
- **Numerics on the Web**: a 2D FFT of 1024² in C# per change (measure: perhaps 0.1–0.2 s in WebAssembly), the
  monitors updating when a slider moves, not every frame; if that is too slow while dragging, a coarser preview grid
  during the drag or an FFT in fragment shaders (WebGL has no compute shaders). Tests against `carpet.py`'s numbers
  (visibilities at the notebook geometry, its design notes §1).
- **Upload**: a file field on the page; the browser reads the image, turns it grey and scales it (a canvas), and
  sends it to the simulation; **nothing leaves the viewer's computer** (the page says so). S; the bridge's string
  message carries a 512² image as base64 (≈ 350 kB), or a `.jslib` call passes the bytes directly.
- **Tabs**: Gitter (lattice only); Objekt (the tiger only); Gitter und Objekt; Eigenes Bild (the upload).
- **Helpers**: the beam cone (X-rays are invisible: a faint helper, not a fog beam), the planes' labels with their
  distances and magnifications, a close view of the sample area with a stated magnification of lattice and tiger.
- **Scale**: millimetres at the sample, metres to the detector: the z sliders on a log scale (as in the carpet app),
  the camera's close view at the stages. No DESY or GINIX logos (names in the text only).
- **Open for the plan**: the energy (8 or 10 keV); the object's material and thickness (a strong phase object gives
  the richest holograms); KB focus or waveguide as the source (a switch with their source sizes?); a movable
  detector; whether `tiger_safe.png` may be published on the site (its origin and licence).


### Atom- und Quantenphysik (added 2026-12-10)

**Honest about quanta**: where an outcome is random (a hit on a screen, a spin up or down), it is drawn from the
quantum mechanical probability, as the Galton-Brett draws from the binomial; **no paths are drawn between source and
screen** where quantum mechanics has none (unlike the Galton-Brett's hops). Glowing tubes and phosphor screens are the
pictures; their colours are a decision per page (section 5).

#### 3.34 Franck-Hertz-Versuch — `franck-hertz/`
- **Shot**: a neon tube in the dark; as the voltage rises, an orange-red glowing layer appears at the grid, moves
  towards the cathode, a second appears, a third; the current's curve with its dips writes itself on the scope.
- **Adds**: the electrons themselves, slowed, gaining energy in the field and losing ≈ 19 eV at an exciting collision:
  the glow layers are where they get there; the dips in the current spaced by the excitation energy; the mercury tube
  as a second tab (in its oven, the light ultraviolet and invisible, only the curve).
- **Tabs**: Neon (the layers); Quecksilber (4,9 eV, the curve); Gegenspannung (the dips deepen).
- **Helpers**: a few electrons' kinetic energy as bars, the energy scale along the tube, the level diagram with the
  transition lighting up per emitted photon.
- **Physics**: a 1D Monte Carlo of electrons in the gas with elastic and inelastic cross sections (simplified levels,
  stated), the field from the voltages; the glow from the excitations' places. M.
- **Colour**: neon's orange-red glow (585–640 nm): allowed (section 5, 2026-12-10).

#### 3.35 Elektronenbeugungsröhre — `electron-diffraction/`
- **Shot**: a glass bulb with an electron gun; two rings glow on the phosphor screen and shrink as the voltage rises.
- **Adds**: de Broglie's λ = h/√(2meU) as the voltage changes (19 pm at 4 kV); the two rings from the two lattice
  spacings of graphite (0,213 and 0,123 nm), the crystallites and the Bragg condition as a helper; a magnet beside the
  bulb shifts the rings (they are electrons, not light).
- **Tabs**: Beugungsringe; Wellenlänge messen; Magnet.
- **Physics**: ring angles from Bragg with the relativistic λ (exact), intensities from the structure factor, the
  screen's hits as statistics. S–M. Reuses the tube and gun of 3.21.
- **Colour**: the phosphor's green: allowed (section 5, 2026-12-10).

#### 3.36 Doppelspalt, Teilchen für Teilchen — `single-particles/`
- **Shot**: single dots light up one by one on a dark screen, seemingly at random; after thousands, the fringes of
  the double slit stand in them.
- **Adds**: one particle in the apparatus at a time (the rate stated); the pattern growing out of chance, the quantum
  twin of the Galton-Brett; a "welcher Weg" detector at the slits that destroys the fringes; electrons (Jönsson,
  Tonomura's biprism) or photons (an image intensifier) as a switch.
- **Tabs**: Teilchen für Teilchen; Ein Spalt zu (no fringes, not half of them); Welcher Weg; Elektronen am Biprisma.
- **Helpers**: the probability |ψ|² over the screen, the counts per column (a histogram, as the Galton-Brett's
  Zählung).
- **Physics**: hits sampled from the exact diffraction pattern (Fraunhofer / Fresnel for the biprism), the which-way
  case as the incoherent sum. S: the cheapest page on this list, and among the most important.

#### 3.37 Stern-Gerlach-Versuch — `stern-gerlach/`
- **Shot**: a beam of silver atoms from an oven passes a sharp-edged magnet and lands on a glass plate: the deposit
  grows into two lobes, not one smear (Stern and Gerlach's postcard shape).
- **Adds**: the classical expectation (a continuous smear) as a switch; magnets in series (z, then x, then z again:
  the first answer is forgotten), the outcome probabilities as counts.
- **Tabs**: Silberstrahl; Klassisch erwartet; Hintereinander.
- **Helpers**: the field gradient, the force on an atom, the spin's direction drawn only where it is measured.
- **Physics**: the oven's velocity distribution, the force μ∇B in the real magnet's field (a 2D field computed
  offline), outcomes by the Born rule; the deposit as a growing density. M.

#### 3.38 Photoeffekt — `photoeffect/`
- **Shot**: a zinc plate on an electroscope; the ultraviolet lamp switched on, the leaf falls; a glass plate in the
  beam, the leaf stays.
- **Adds**: electrons leaving the plate as dots (slowed); only negative charge is lost; the vacuum photocell with a
  counter-voltage: the stopping voltage for each line of a mercury lamp, the line U₀(f) with slope h/e.
- **Tabs**: Zinkplatte; Gegenfeldmethode (lines chosen with filters, colours allowed); h bestimmen.
- **Physics**: S: work function, photon energies, the photocell's current against the counter-voltage.

#### 3.39 Spektrallampen, Balmer-Serie, Natriumflamme — `spectral-lines/`
- **Shot**: a row of glowing discharge tubes (hydrogen, helium, neon, sodium, mercury) and, through a grating, each
  one's lines on a dark scale; the second shot: a sodium flame casting a black shadow in sodium light.
- **Adds**: the lines at their true wavelengths and strengths; hydrogen's Balmer lines with the level diagram and the
  Rydberg formula; absorption: the flame dark in its own light, transparent in white light (Fraunhofer's lines).
- **Tabs**: Spektrallampen; Wasserstoff (Balmer); Absorption (Natriumflamme); Sonnenspektrum (the dark lines).
- **Physics**: line lists with relative intensities (NIST), the grating's dispersion and resolution, colours by CIE.
  S–M.
- **Colour**: spectra: allowed; the tubes' glow is the sum of their lines.

#### 3.40 Röntgenröhre und Bragg-Spektrometer — `x-ray/`
- **Shot**: an X-ray tube's anode glowing faintly, a crystal on a turntable, a counter swinging at twice its angle;
  the spectrum written on the scope; a fluorescent screen showing the shadow of a hand-sized object.
- **Adds**: the spectrum's two parts (bremsstrahlung with the Duane–Hunt limit, the Kα and Kβ lines); the limit
  moving with the voltage while the lines stay; Moseley across anode materials; absorption edges of filters.
- **Tabs**: Spektrum; Grenzwellenlänge (h from it); Anodenmaterial; Durchleuchtung.
- **Physics**: Kramers' law for the continuum, tabulated line energies and absorption coefficients, Bragg's law
  for the crystal, counting statistics. M. Pairs with 3.35 and 3.48 (Bragg).


### Kern- und Teilchenphysik (added 2026-12-10)

#### 3.41 Nebelkammer — `cloud-chamber/`
- **Shot**: a black chamber floor lit from the side; white tracks condense out of nothing and drift away: short thick
  alpha tracks from a source, long thin wiggly betas, and every few seconds a straight muon from the sky crossing the
  whole chamber.
- **Adds**: what each track is (a helper labels them); range → energy; a magnet bending the tracks (charge sign,
  momentum); sources as a switch; Zeitraffer to collect many tracks in one picture; the background without any source
  (cosmic rays, radon in the air).
- **Tabs**: Hintergrund; Alphastrahler (Am-241: 5,5 MeV, ≈ 4 cm in air); Betastrahler (Sr-90); Magnetfeld;
  Langzeitbelichtung.
- **Helpers**: track labels, a ruler for the range, the curvature's radius and the momentum from it.
- **Physics**: Monte Carlo transport: alphas by the Bragg curve and range tables, electrons with multiple scattering
  (Highland) and delta rays, cosmic muons ≈ 1 per cm² and minute with their cos² angular distribution; the droplets'
  growth and fading as a visual model (stated). M.
- **Reuse**: the snow's particle look, the light shaft. The strongest noir candidate of all fields.
- Plan: `roadmap_plans/cloud_chamber_plan.md` (2026-12-11; the next simulation, Carlo): a large diffusion chamber,
  tabs Hintergrund, Alphastrahler, Betastrahler, Thoron, Magnetfeld; long exposure as a switch; double-click measures a
  track. One correction to the shot above: ≈ 34 muons per second cross the plate, but in a 1 cm layer most leave stubs;
  a track longer than 5 cm only about once in 20 s.
- **Built 2026-12-11** (`cloud-chamber/`, design notes §20) with the plan's recommendations for its §9 questions;
  physics and tests done (14, `dotnet test`), the scene's setup and the build not yet run (the editor's menu steps),
  so the look is untuned. Start page: 10 under the new heading Kern- und Teilchenphysik, the Galton-Brett 11.

#### 3.42 Rutherford-Streuung (und Potentialberg) — `rutherford/`
- **Shot**: a steel ball rolled at a black hill shaped like 1/r, curving away on a hyperbola (the lecture's mechanical
  model); in the vacuum chamber a counter on a swivel arm, clicking rarely at large angles.
- **Adds**: the trajectories near a gold nucleus, magnified ("10¹⁴-fach vergrößert"), with the impact parameter as a
  slider; counts against angle following 1/sin⁴(θ/2); the Thomson atom's expectation (no backscatter) as a switch.
  Links to Streuvorgänge (VL 9) and the Kugelstoßpendel (3.5).
- **Tabs**: Potentialberg; Streukammer; Stoßparameter; Thomson oder Rutherford.
- **Physics**: Coulomb hyperbolae (exact), impact parameters sampled uniformly over the foil, multiple scattering in
  the foil, counting statistics; the ball on the hill as a rolling-ball model (its own equation, the page says how it
  differs). S–M.

#### 3.43 Zerfall und Zählstatistik — `decay/`
- **Shot**: a Geiger-Müller tube in front of a source, its clicks (sound) and a counter; the histogram of counts per
  interval building up on the scope.
- **Adds**: Poisson statistics (√N), the counter's dead time; half-life measured with a short-lived source (Ba-137m,
  2,55 min) in Zeitraffer; absorption by sheets of aluminium and lead (exponential), 1/r².
- **Tabs**: Zählstatistik; Halbwertszeit; Absorption; Abstandsgesetz.
- **Physics**: exact Poisson processes, tabulated absorption coefficients. S. Sound wanted (section 5). Could join the
  field Statistische Physik on the start page with the Galton-Brett (Carlo's choice).

#### 3.44 Kettenreaktion (Mausefallen-Modell) — `chain-reaction/`
- **Shot**: a box floored with hundreds of cocked mousetraps, each carrying two balls; one ball dropped in, and in
  slow motion the avalanche of flying balls fills the box.
- **Adds**: the multiplication factor k as the density of traps (k < 1: it dies out; k > 1: it runs away);
  generations counted; the count of sprung traps against time on the scope (exponential, then saturated).
- **Tabs**: Kettenreaktion; Unterkritisch; Kritisch.
- **Physics**: ballistic balls (no ball–ball collisions, or few), traps triggered by a hit within their reach;
  honest as the mechanical model it is, the page says what it models. M. Spectacular, with steel balls and steel
  traps under the spot.

#### 3.45 Funkenkammer (kosmische Myonen) — `spark-chamber/`
- **Shot**: a stack of metal plates in the dark; a muon passes, the coincidence fires, and a line of white sparks
  crackles along its path through the gaps.
- **Adds**: the muons' rate and their directions (cos²θ); the coincidence logic shown; the muon's slowed passage before
  the sparks (it crossed in nanoseconds); muon decay in a stopping tab (lifetime 2,2 µs, time dilation as the
  reason they reach the ground).
- **Tabs**: Myonen; Winkelverteilung; Lebensdauer.
- **Physics**: muon flux and spectrum at sea level (tabulated), straight tracks with small scattering, sparks as in
  3.20 (a model, stated). M. Sound: the crackle.


### Festkörperphysik (added 2026-12-10)

#### 3.46 Supraleiter: Meißner-Effekt und Flussverankerung — `superconductor/`
- **Shot**: a dark ceramic pellet in a dish of boiling liquid nitrogen, white mist pouring over the rim; a magnet
  floats above it, and turned over it hangs below it.
- **Adds**: the field lines pushed out of the superconductor (helper); warming past T_c (92 K) and the magnet dropping;
  pinning: the magnet held at any height and angle, and a superconductor gliding round a magnetic track.
- **Tabs**: Schweben (Meißner); Verankert; Erwärmen; Magnetbahn.
- **Physics**: the ideal diamagnet by image dipoles (exact for the plane), pinning by the frozen-image model (Kordyuk,
  1998: a published, simple model, stated). M. The mist is the look's work.

#### 3.47 Ferromagnetismus: Curie-Rad, Hysterese, Barkhausen — `ferromagnetism/`
- **Shot**: a nickel wheel beside a magnet, one spot of its rim heated by a flame: past the Curie point (358 °C) that
  part lets go, and the wheel turns by itself, on and on (a flame as accent, section 5).
- **Adds**: the magnetisation against temperature; the hysteresis loop on the scope as the coil's current is swept;
  domains flipping (a Kerr-microscope close view) with the Barkhausen clicks as sound.
- **Tabs**: Curie-Rad; Hysterese (soft and hard iron); Weisssche Bezirke und Barkhausen-Sprünge.
- **Physics**: the wheel's torque from the magnetisation's temperature dependence (mean-field), heating and cooling
  of the rim; the loop by a Preisach or Jiles–Atherton model; the domains by a 2D Ising-like model (a model, stated).
  M.

#### 3.48 Bragg-Reflexion am Mikrowellen-Kristall — `bragg/`
- **Shot**: a cube lattice of steel balls in black foam, turning on a table between a microwave horn and a receiver;
  the receiver's meter jumps at the Bragg angles.
- **Adds**: the crystal model at a size you can walk round; lattice planes as helpers (which set reflects at this
  angle); the reflections' angles against the wavelength (3 cm); the same law as the X-ray spectrometer (3.40).
- **Tabs**: Bragg-Reflexion; Netzebenen; Gitterabstand.
- **Physics**: kinematic scattering summed over the balls (exact in the Born approximation), the horn's pattern.
  S–M. Reuses the Dipol's microwave look and the receiver's meter.

#### 3.49 Hall-Effekt — `hall/`
- **Shot**: a thin plate in a magnet's gap, a current through it; modest.
- **Adds**: the carriers as dots drifting and being deflected until the Hall field balances them; n- and p-type
  semiconductors giving opposite signs (the sign of the carriers), the carrier density from the voltage.
- **Physics**: S (Drude). Low visual; maybe as a tab of the Fadenstrahlrohr (3.21) or the Elektromotor page.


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
| Pohl'sches Rad (was 3.9) | Taken off the list by Carlo, 2026-12-04. |
| Kirchhoff, Netzwerke, Messinstrumente (Exp. 2) | Circuits have no apparatus to put under the spot; a circuit simulator does it better. |
| Elektrolyse, Galvanische Elemente (Exp. 2) | Chemistry; slow, little to see in the noir look. |
| Wave functions without an apparatus (particle in a box, tunnelling, the hydrogen orbitals as clouds) | Theory, not an experiment: nothing to put under the spot, and 2D plots do it better. Quantum mechanics enters through its experiments (3.34–3.39). |
| Laser physics inside the laser (rate equations, inversion) | Diagrams, not a picture; the laser appears as a light source in 3.26–3.31. |
| Particle accelerators and large detectors (LHC events) | No bench apparatus; event displays already exist and do it better. The lecture-size detectors are 3.41 and 3.45. |
| Reactors, fission and fusion as animations | No lecture apparatus; animations of nuclei would not be "true physics" in this sense. The honest demonstration is the mousetrap model (3.44). |
| Band structure, semiconductors' band diagrams | Diagrams. The visible effects are 3.49 (Hall) and, in optics, a light-emitting diode's colour (a possible tab of 3.39). |
| Holography | Hard to make honest and readable (a reconstructed image is either computed physically, which is expensive, or faked). Maybe later as a tab of 3.30. |


## 5 Decisions (Carlo, 2026-11-28)

- **Sound**: allowed where it serves, **off by default** (a toolbar button). The site has none yet: the first
  simulation with sound sets the pattern in `sim.js` (browsers start audio only after a click anyway).
- **Colour beyond vectors**: allowed if it fits the dark noir, "Sin City" style: a single selective accent in a
  grey world (a glowing heater, a flame), not a coloured scene.
- **Combining**: allowed where it serves; decided per simulation. Candidates: 3.2 + 3.6b (tracks, Maxwell wheel),
  3.5 + 3.5b (collisions), 3.10 + 3.10b (waves on rods and string); in electrodynamics the pages 3.18, 3.21, 3.22
  and 3.23 are already combinations.
- **Otto flame blue** (Carlo, 2026-11-29): an exception to "no blue" for the Verbrennungsmotor, because a premixed
  petrol flame is blue-violet; everything else keeps the rule.
- **Plots: in the scene, as an instrument** (Carlo, 2026-11-28, with the Stirling-Motor): an oscilloscope with a
  phosphor trace beside the apparatus, not an SVG on the page: more real and more impressive. The pattern for the
  gas model, the electrodynamics pages (voltages, currents, the Millikan histogram) and any later plot (`roadmap_plans/stirling_plan.md` §4.7).
- **All fields of physics** (Carlo, 2026-12-10): the roadmap goes beyond Experimentalphysik 1 and 2, to optics,
  atomic and quantum physics, nuclear and particle physics and solid-state physics (sections 2c–2f). Carlo may provide
  the lecture plans for those semesters later; until then the Lecture column names the topic. On the start page each
  field gets its own heading (`design_notes.md` §6), **after Elektrodynamik and before Statistische Physik** (Carlo,
  2026-12-10): Mechanik, Thermodynamik, Elektrodynamik, Optik, Atom- und Quantenphysik, Kern- und Teilchenphysik,
  Festkörperphysik, Statistische Physik. The numbers run on through the fields as now, so a new field's first page
  takes the number before the Galton-Brett's, which moves up.
- **Spectral colours in optics** (Carlo, 2026-12-10): rainbow colours are allowed for optical spectra (the prism,
  the rainbow, white-light fringes, gratings, photoelasticity). They are computed from the wavelengths (CIE), not
  painted.
- **Glow colours** (Carlo, 2026-12-10): the glow of gas discharges and phosphors is allowed in its real colour (neon
  in Franck-Hertz, the spectral lamps, the fine-beam tube's blue-violet, the green of a phosphor screen, sparks and
  streamers). The scene around it stays grey; the brightness is tuned on screenshots.
