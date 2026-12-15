# Plan — GINIX: Röntgenholographie im Kegelstrahl

Handoff for the Claude session that builds it. Written 2026-12-11 at Carlo's request (roadmap 3.50, Optik; his own
wish, beyond the lecture). **Status 2026-12-11: plan; in §9 answered: the detector, the name, the source sizes (estimates, real values later);
open: the carpet tab, the tiger's defaults, photon noise, the order, sound (recommendations there).**
**Built 2026-12-11** with the recommendations (the tiger's defaults tuned on images: 1 mm; carbon 3.4 µm in Objekt,
tantalum 2 µm in Gitter und Objekt): `design_notes.md` §19, where departures are recorded (the material table as C#,
the carpet as a strip of four periods, its sheet in the beam stretched across, the phase view showing arg o).

Read first: `README.md`, `design_notes.md` (§4 the noir look, §5 the bridge contracts, §6 the site, §8 adding a
simulation, §9 pitfalls incl. static TextMeshPro, §16 close views and `SetViewAt`, §17 the Dipol: a field drawn from
exact physics, no snow), `roadmap.md` §1, §2c, §5. **The physics source**: Carlo's carpet repository
`~/Documents/Studium/XRay_Optics_PhD/carpet/` (`README.md`, `design_notes.md` §1 the model, `carpet.py` the class
`TwoDistanceCarpet`; outside this repository, read it there). Template: `Assets/Dipole/` (a static field, no Tempo,
views), `Assets/Motor/` (instruments, cables over the floor).

Carlo's decisions so far (2026-12-11):
- A **visualisation, pleasing to look at, not a research tool**.
- The holograms at the **object plane** and at the **detector**, on **monitors** in the scene instead of the
  oscilloscope; images in grey.
- **Lattice and object** can each be switched off; when on, each moves along the beam (z).
- **The object**: `~/Pictures/tiger_safe.png` (AI-generated, safe to publish) by default; **one's own image** as an
  upload.
- **Materials and thicknesses** of object and lattice adjustable; the defaults chosen for the look.
- **8 keV** by default, adjustable.
- **KB focus or waveguide** as the source: a switch (§5: a control, not tabs).
- **The detector** moves only a little: it is fixed in reality; an input field (± 0.1 m, no slider) matches the real
  experiment's distance. The monitors show a **window of 2048² binned pixels** of the detector; the real sensor has
  more pixels, but only that window matters.
- A **parameter screen** with the setup and the derived quantities (Fresnel numbers, magnifications, …).
- **The carpets** (Carlo's new idea): as an extra tab, see §5 and §9.


## 1 Why this experiment, and what the simulation adds

GINIX (Göttingen Instrument for Nano-Imaging with X-rays) at the P10 beamline of PETRA III, DESY Hamburg, images
samples by **near-field holography in a cone beam**: a focus of a few ten nanometres is the source, the sample sits
millimetres to centimetres behind it, the detector 5 m away. The magnification is the ratio of the distances; between
sample and detector the wave propagates, and the detector records not a shadow but a **hologram**: fringes at every
edge, a pure phase object visible only through them. In the hutch nobody sees any of it: the beam is invisible, the
hutch is closed during the measurement, and the pictures appear on screens in the control room. The simulation shows:

- **The endstation as an apparatus** in the noir look: focusing optics, the stages at the focus, the long flight tube,
  the detector.
- **Two holograms side by side**: what the object plane receives (the lattice's near-field pattern as the object's
  illumination) and what the detector records, updating as lattice and object slide along the beam.
- **What the distances do**: magnification, effective propagation distance, Fresnel number, read off a parameter
  screen as they change; a phase object invisible in its own plane and appearing in the hologram.
- **The carpet** (a tab): all object planes at once, of which each hologram is one slice.


## 2 The apparatus (estimated, "Maße geschätzt"; parameters from the carpet repo)

Along the beam (z, from the source), y up; the hutch floor dark, the beam 1.4 m above it:

- **The focusing optics**: a steel vacuum tank (≈ 1 m long) holding the KB mirror pair, the beam entering from the
  dark upstream; its exit window at the focus. No mirror inside is visible: a tank.
- **At the focus, the waveguide stage**: a small piezo stack carrying a waveguide chip; with the switch on "Wellenleiter"
  it drives into the focus (an animation of the real motor, ≈ 1 s), with "KB-Fokus" it moves out.
- **The lattice stage**: a frame holding a silicon chip with the mesh in a window (default 10 µm period, lines 1/3,
  8.5 µm thick, at 9.071 mm); a linear stage moves it along the beam. Switched off: it drives out of the beam sideways.
- **The sample stage**: a pin with a membrane frame carrying the object (the tiger, default 150 mm); the same stage
  type, so the two read as a pair. Lattice and object have their **own z ranges** (log scale, as in the carpet app),
  the lattice always upstream of the object (§3).
- **The flight tube**: a long steel tube (vacuum, Ø ≈ 20 cm) from just behind the sample to the detector at 5.23167 m
  (the carpet notebook's distance), on supports; **the detector**: a camera housing at its end, the real sensor has more
  pixels, but **the simulation computes and shows a window of 2048 × 2048 pixels of 30.08 µm** (3.76 µm with binning
  8, the carpet app's default; Carlo, 2026-12-11), 61.6 mm across: a field of view of 1.77 mm at the object at
  150 mm. The camera housing may be drawn larger than the window. The detector
  distance is **an input field, not a slider, within ± 0.1 m** of 5.23167 m (Carlo, 2026-12-11): the detector is
  fixed in reality, the field only matches the real experiment's distance; the tube's end follows it.
- **The control desk**: three monitors on a table beside the tube, facing the camera (§4.5). Cables over the floor.

Default numbers at 8 keV (λ = 0.155 nm): the object at 150 mm is magnified 35 × onto the detector; the back-projected
pixel there is 0.86 µm, the effective distance object → detector 0.146 m, the Fresnel number per pixel 0.033 (deep
holographic regime), the finest fringe ≈ √(λ z_eff) = 4.8 µm at the object. The lattice at 9.07 mm appears with a period
of 0.17 mm at the object plane (M = 16.5) and 5.8 mm on the detector (M = 577); its Talbot distance 2g²/λ is 1.29 m,
so at this position the object and the detector see only the lattice's very near field (z_eff/z_T ≈ 0.007); the Talbot
structure needs the lattice beyond z_T/2 = 0.65 m (§5, carpet tab).

Materials at 8 keV (xraylib, to be tabulated for the energy range, §3): the Si lattice of 8.5 µm shifts the phase by
0.84 π and absorbs 12 %. For the tiger, a phase of ≈ 1 rad takes 0.52 µm of gold (19 % absorbed), 0.61 µm of tantalum
(15 %), 1.0 µm of nickel (4 %), 3.2 µm of silicon (5 %), 3.4 µm of carbon (0.3 %); polystyrene is weaker still.


## 3 Physics

Plain C# assembly `GinixPhysics`, double, no engine references, tested with `dotnet test`. **A port of the carpet
repo's model, plus the object**, which the carpet repo does not have (its design notes §4: "only the lattice, no
object").

- **Geometry** (`Geometry`): the source at 0, lattice z_L, object z_O, detector z_D; for every pair the magnification
  M = z₂/z₁ and the effective distance z_eff = z₁(z₂ − z₁)/z₂ (Fresnel scaling theorem, carpet design notes §1); the
  back-projected detector pixel at each plane; Fresnel numbers per pixel and per lattice period (g²/λz_eff) and per
  object feature; the Talbot distance and z_eff/z_T; the lattice's and the object's phase shift and absorption;
  the projected source size at each plane. Everything the parameter screen shows (§4.5) comes from here.
- **The lattice's field** (`Lattice`): the carpet repo's exact separable unit-cell method, ported: one period of the
  1D stripe profile, area-averaged transmission, propagated with a periodic 1D FFT (the transfer function exp(−iπλz f²),
  the sign checked as in the carpet notes), u(x, y) = t_str + c S(x) S(y); mesh or inverse. Sampled onto any grid by
  periodic interpolation. Cheap: 1D FFTs of 2048–16384.
- **The object** (`ObjectField`): the image as a thickness map (grey 0 … 1 → 0 … d, black = full thickness as for the
  tiger, an invert switch), its physical width w (a slider), centred on the beam; transmission o = exp(−(iδ + β) k d(x, y)).
- **To the detector**: with the object in, the field behind it is u·o = u + u(o − 1). The first part is the lattice's
  field alone, propagated **exactly and periodically** to the detector (1D, as above); the second has the object's
  finite support and is propagated with a **zero-padded 2D FFT** over z_eff(O → D) in object coordinates scaled by
  M = z_D/z_O. The sum, squared. No seam artefacts from cutting a periodic lattice at the field's edge (the carpet
  repo's first lesson). Without the lattice, u = 1 and only the object part is propagated.
- **The two monitors' images**: *Objektebene*: |u·o|² just behind the object (or its phase), sampled on the
  back-projected detector pixels (the carpet repo's convention: the object plane as the detector resolves it).
  *Detektor*: the hologram, divided by the empty beam (flat-field corrected, as shown at the beamline). Both blurred by
  the pixel (a sinc) and the projected source size (a Gaussian), as in the carpet repo.
- **Source** (`Source`): KB focus or waveguide = a source size (FWHM; estimates, 300 nm and 20 nm, §9) and the fringes' visibility
  that follows from it. A flux difference (the waveguide passes far fewer photons) would only matter with noise:
  optional, §9.
- **Materials** (`Materials`): δ and β of Si, Au, Ta, W, Ni, C, polystyrene (and what Carlo adds) tabulated with
  xraylib from 5 to 20 keV in 0.1 keV steps (generated with Carlo's `.venv_xray`, a script kept in `Assets/Ginix/Tools`,
  the table a text asset), interpolated (edges: Au L-edges at 11.9–14.4 keV, Ta, W likewise: the steps must stay steps).
- **The carpet** (`Carpet`, the tab, §5): the carpet repo's two modes, ported from `get_object_carpet` and
  `get_carpet`: the object plane scanned behind a fixed lattice (the Talbot carpet, even in z_eff or in z), or the
  lattice scanned with the object plane or the detector fixed; a profile through the middle of a gap per column (1D,
  cheap); the visibility per column; the Talbot orders' positions.
- **Only one order**: the lattice upstream of the object (z_L < z_O), as the carpet app's two-handle slider. The other
  order is not separable this way and not needed (§9).
- **Grid and cost**: the field of view at the object plane = the window's width (61.6 mm) × z_O/z_D; the computational grid
  1024² over it (a grid step of 1.7 µm at the defaults, ≈ 2.8 steps across the finest fringe of 4.8 µm; 512² would
  be too coarse: measure, §7), padded by the Fresnel spread. A 2D FFT of 1024² in C# compiled to
  WebAssembly: perhaps 0.1–0.3 s; a propagation is two of them plus the blur. **Updates are event-driven, not per
  frame** (nothing moves in time here): while a slider is dragged a 256² preview, the full grid when it is released.
  If that is too slow: the FFT in fragment shaders (ping-pong render textures; WebGL2 has no compute shaders).

Tests (EditMode + `dotnet test`; reference numbers generated once with `carpet.py` in Carlo's venv and stored in the
tests):
- The ported lattice: profiles, images and visibilities at the carpet notebook geometry against `carpet.py` (8 and
  10 keV, binning 8, source 0 / 0.5 / 1 µm: its design notes' table) within 10⁻³.
- The sign: a weak phase edge gives a bright fringe on the vacuum side (the carpet notes' TIE check).
- Fresnel scaling in two steps against a direct propagation of a spherical wave (1D, numerical Fresnel integral with
  the quadratic phases) for source → lattice → object → detector.
- The object path: u + u(o − 1) against a brute-force 2D propagation of u·o on a large periodic grid (small sizes);
  energy (the integral of the intensity) conserved by every propagation.
- Without lattice and object the detector is flat (1 everywhere); a lattice of zero thickness changes nothing.
- The geometry: M, z_eff, F against hand values; Talbot positions z = z_L²/(z_L − m z_T/2) (carpet notes).
- The carpet: columns equal single-position profiles; the half-Talbot image is the input shifted by g/2.
- Materials: the table against xraylib at a few energies; the edges' steps.


## 4 The look

1. **The hutch in the dark**: the vacuum tank and stages under one spot each (a pool of light at the focus where
   everything happens, a weaker one on the detector), the flight tube a long grey line between them, catching a rim
   light. The shared grey metals; the chips (silicon, the membrane) dark with a faint sheen. **No snow** (an X-ray
   hutch; the Dipol's choice). No logos of DESY or GINIX anywhere in the scene (the names only in the text).
2. **The beam is invisible**: no fog beam (X-rays don't scatter visibly). A helper "Strahlkegel": the cone from the
   focus to the detector's edges, very faint (`LightShaft`), so the geometry (magnification by divergence) can be seen.
3. **Lattice and tiger at their real size**: the tiger 0.3 mm wide (default, §9) on a membrane of a few millimetres, the
   lattice's 10 µm mesh in its window: in the start view tiny, in the close view of the stages ("Probe heranholen",
   stage button and double-click) visible as patterns, the mesh as a fine grey texture (mip-mapped, so it doesn't
   shimmer). An inset with a stated magnification is not planned: the monitors show the planes.
4. **Two image monitors**, flat screens on stands on the desk: grey images, the bloom kept below the threshold (a
   white monitor is the failure mode, as the Kreisel's disk); a small caption under each (*Objektebene · z = 150 mm*,
   *Detektor · z = 5,23 m*), a scale bar in µm at the object plane and mm at the detector. On the object monitor a
   switch Intensität | Phase (a phase object is invisible in intensity: the lesson; its phase shows the tiger).
5. **The parameter screen** (Carlo's wish): a third monitor, a terminal look: white and grey monospace on black, the
   setup and the derived quantities in groups: *Strahl* (energy, λ, source and its size), *Abstände* (z_L, z_O, z_D),
   *Gitter* (material, period, thickness, phase shift, absorption, Talbot distance), *Objekt* (material, thickness,
   width, phase shift, absorption), *Gitter → Objekt / Gitter → Detektor / Objekt → Detektor* (M, z_eff, Fresnel
   numbers per pixel and per period / feature, z_eff/z_T), *Auflösung* (the back-projected pixel, the projected source
   size, the field of view), *Sichtbarkeit* (the lattice's fringes at both planes). Updated with the images. A
   changed value briefly brighter, so a slider's effect can be followed. TextMeshPro, positioned through a plain
   parent (design notes §9).
6. **Motion**: the stages glide to a new z (≈ 0.5 s, the motors), the waveguide drives in and out; the monitors follow
   when the computation is done (the preview while dragging). Nothing else moves.
7. **The carpet tab** (§5): the carpet on the left monitor (grey, z along the screen, the profile across; the visibility
   curve under it, the Talbot orders as thin lines, a marker at the current position), the hologram at the marked
   position on the right one. **In the scene**, as a helper: the carpet laid into the beam as a glowing sheet in a
   vertical plane through the axis, in its true geometry, which is the cone itself (the back-projected pixel grows
   with z, so the carpet's rectangle maps onto the cone's wedge exactly); visible in the close view. The Dipol's field
   plane is the model for the look (`LightShaft`-like, additive, faint).
8. **Light**: a hard spot from above on the stages (the pool ≈ 0.5 m), a soft one on the desk so the monitors' frames
   read; the monitors lit by themselves. Start view from the side and above, the stages in front, the tube running
   away to the detector, the desk in the foreground right; views "Probe" (the stages close) and "Monitore" (the three
   screens filling the view, as the Motor's scope view).

Risks: the monitors' brightness (bloom), the 5 m scene in one view (the stages tiny: the start view may favour the
stages and let the tube fade into the dark), the FFT's time on the Web, the lattice texture's aliasing.


## 5 Scenarios, controls, helpers (German UI, formal "Sie", short texts)

| Tab | Content |
|---|---|
| **Gitter** | The lattice only (object off): its near-field pattern at the object plane and on the detector; move it and see the period and the fringes change. |
| **Objekt** | The tiger only (lattice off): its hologram; the phase switch on the object monitor. |
| **Gitter und Objekt** | Both: the tiger in the lattice's structured illumination. The default tab. |
| **Talbot-Teppich** | The carpet: [Objekt wandert \| Gitter wandert] (the carpet repo's modes "Move object" / "Move lattice", for the latter [am Objekt \| am Detektor]), the scanned interval as a slider; the preset puts the lattice beyond z_T/2 (e.g. the carpet notes' second geometry, 1.733 m) so orders are reachable. |

**KB-Fokus | Wellenleiter is a control, not tabs** (Carlo left it to me): it changes one parameter (the source size)
in every scenario, and as tabs it would double them. The scene shows the difference (the waveguide drives in).

Panel *Versuch*: Quelle [KB-Fokus | Wellenleiter]; Energie (5–20 keV, 8 by default); *Gitter* [Ein | Aus], Position
(log), Material, Periode, Stegbreite, Dicke, [Gitter | Invers]; *Objekt* [Ein | Aus], Position (log), Bild [Tiger |
Eigenes Bild …], Material, Dicke, Breite, Invertieren; *Detektor* Abstand (an input field in m, 5.13167–5.33167,
no slider). The less-used fields (material,
period, line width, inverse, invert) in a collapsed group "Mehr", so the panel stays short. *Anzeige*: Strahlkegel,
Teppich im Strahl (carpet tab), Beschriftung (labels of the planes with their distances). Toolbar: Neustart (the tab's
preset), the views (Übersicht, Probe, Monitore). **No Tempo, no pause**: nothing runs in time.

**Upload**: a file field in the panel ("Eigenes Bild …"): the page reads the image in the browser, draws it into a
square canvas (letterboxed, 512²), takes its grey values (transparent → background, i.e. no material) and sends them to
the simulation; nothing leaves the viewer's computer (the page says so). PNG and JPEG; the last image kept for the
session only.

HUD: Quelle, Energie, Vergrößerung (Objekt → Detektor), Fresnelzahl, Rechnung (a small "rechnet …" while computing).
Most numbers live on the parameter screen in the scene, not in the HUD.

Text (short): what GINIX is and where; the cone beam magnifies by the ratio of the distances; between object and
detector the wave propagates, so the detector records a hologram, not a shadow; a phase object only shows in its
fringes; the lattice structures the illumination; parameters after the real setup, the physics exact for thin objects
and a monochromatic beam.


## 6 Bridge (draft; document as a §5 table in design_notes when built)

`GinixBridge` on `WebBridge`, `source: "ginix"`. Commands: `ApplyPreset {tab, energyKeV, source: "kb" | "waveguide",
sourceFwhmNm, detectorZ, lattice: {on, z, material, period, duty, thickness, inverse}, object: {on, z, image: "tiger" |
"custom", material, thickness, width, invert}, carpet: {mode: "object" | "lattice", at: "object" | "detector", from,
to}, objectMonitor: "intensity" | "phase", show}`; `SetHelpers {cone, carpetInBeam, labels}`; `SetEnergy`,
`SetSource`, `SetDetectorZ`; `SetLattice`, `SetObject`, `SetCarpet` (JSON, partial); `SetObjectImage` (JSON `{size,
data}`: base64 grey bytes); `SetObjectMonitor`; `SetDragging` (0–1: the preview grid while a slider is held); `SetView`,
`SetViewAt`, `SetCamera` (test hook); `Restart`. No component on `WebBridge` may have a method named like a command
(design notes §9).

State (on every finished computation, not at 10 Hz): `run, tab, energyKeV, wavelength, source, sourceFwhm, latticeOn,
objectOn, zL, zO, zD, the geometry per pair {M, zEff, fresnelPixel, fresnelPeriod, zEffOverTalbot}, talbot,
latticePhase, latticeAbsorption, objectPhase, objectAbsorption, pixelAtObject, fieldOfView, visibilityObject,
visibilityDetector, computing, computeMs, preview`.


## 7 Building it, in milestones

1. **Physics assembly + tests** (§3): the lattice port against `carpet.py` first, then the object path and the
   carpet. Measure the 2D FFT in .NET and estimate the Web; decide the grid (1024² or the field of view narrowed).
2. **The monitors first**: a scene with the three screens showing real images (lattice, tiger, both) and the parameter
   screen, sliders through the Inspector; **screenshots to Carlo** (the images decide the page), and the time per
   update in the headless browser (memory note).
3. The endstation: tank, stages, waveguide, tube, detector, desk, cables; the light; the views; the cone helper.
4. The carpet tab (monitors, then the carpet in the beam).
5. Page `ginix/` with the upload; start-page row under a new heading **Optik** (between Elektrodynamik and Statistische
   Physik, roadmap §5), tag "Röntgenoptik"; its number after the Dipol's, the Galton-Brett's moves up (design notes §6,
   §8); thumbnail `assets/thumbs/ginix.svg` (greyscale: the tube, a monitor with fringes); build profile *Web - Ginix -
   Release* (a text copy of the Dipole's), `SimBuild` item → `../ginix/sim`.
6. `design_notes.md`: §1, §2, §5 table, a new section; README; roadmap status.

Unity: `Assets/Ginix/` with `GinixScene.unity` (a file copy of `DipoleScene.unity`, own GUID), `Physics/` (asmdef
`GinixPhysics`), `Scripts/`, `Tests/EditMode/`, `Tools/` (the xraylib table script, not built), `Textures/` (the tiger,
imported as a readable texture), `Editor/GinixSceneSetup.cs` on `NoirBuild`.


## 8 Lessons to carry over

- From the carpet repo: propagate the periodic lattice per unit cell (no seams), a resolution limit always (pixel and
  source; without it visibilities don't converge), the sign checked, the log-scale position sliders, only what changed
  recomputed, requests coalesced while a computation runs (the newest wins).
- Serialized values on components override script defaults: tuning in the setup script.
- Bright screens bloom (the Kreisel's disk): keep the monitors' white below the threshold.
- `SendMessage` reaches every component on `WebBridge`.
- Glass and transparent parts: `NoirBuild.Transparent` with Alpha + preserve specular (design notes §10), if the
  tube gets a window.
- Carlo keeps the Unity editor open: he runs the menu steps and the build; batch mode only when he says it's closed.


## 9 Questions for Carlo (ask before building; recommendations first)

| Question | Recommendation |
|---|---|
| The carpet tabs | **Yes, one tab "Talbot-Teppich"** with the mode as a switch (not two tabs): it ties the two holograms together (each is one slice of it), the carpet repo has the method, and in 1D it is cheap. On the monitors in grey (not the app's *inferno*: the palette), and as a helper in the beam, in its true cone geometry, which no plot can show. |
| Source sizes | **Decided (Carlo, 2026-12-11): the estimates**, KB focus 300 nm, waveguide 20 nm FWHM. **Answered (Carlo, 2026-12-12)**: KB focus ≈ 200–300 nm, waveguides down to below 10–50 nm, energy 6.0–13.8 keV. 300 nm and 20 nm lie within and stay; the energy is limited to the range. |
| The tiger's defaults | **Tantalum, 0.6 µm (≈ 1 rad, 15 % absorbed), 0.3 mm wide** to start; then tuned on screenshots for the look (Carlo: "aesthetically pleasing"). |
| Photon noise | **Not at first**: the waveguide's lower flux would show only with noise; an exposure slider later if wanted. |
| The other order (object upstream of the lattice) | **No**: not separable, and the setup has the lattice first. |
| The page's name | Carlo proposed "GINIX Experiment" under the sub-headline "X-Ray Holographie". **Decided (Carlo, 2026-12-11): title "GINIX-Experiment", sub-headline "Röntgenholographie"** (the site is German throughout; the hyphen is the German compound); the start page's tag "Röntgenoptik". |
| Sound | **None** (the motors' whine at most; not needed). |


## 10 Addendum (2026-12-11, after the first look): "Vom Schatten zum Hologramm", and two tabs fewer

Carlo, 2026-12-11: the tabs Gitter and Objekt alone aren't needed (the switches in the experiment's tab do it); instead a
**much simpler simulation of the tiger becoming holographic**, without the GINIX apparatus, with an **artificial
tiger, purely absorbing or a pure phase object**. Decided: **its own tab** on this page (not a page of its own: the
site doesn't cross-link, and the principle belongs before the instrument), **Fresnel numbers only** (no metres, no
energy).

- **Tabs**: Vom Schatten zum Hologramm (the default, first) | GINIX (lattice and object, each switchable; the old
  Gitter and Objekt tabs' points go into its text and into the new tab) | Talbot-Teppich.
- **Physics** (`GinixFresnel`): a plane wave through the picture (o = transmission of an absorbing or a phase object,
  the strength a slider: absorption 0–100 % or phase 0–2π), propagated by the transfer function to a detector at
  Fresnel number F = Δx²/(λz) per pixel, the picture 256 pixels wide (until 2026-12-15 w²/(λz) with w the picture's
  width, 65 500 × larger; changed to the beamline's convention); no source size, no pixel beyond the grid. The object's spectrum is
  computed once per object; a distance costs one inverse FFT, so the slider is live. The grid holds the object in its
  middle quarter (1024², w = 256 samples) and shows the middle half; components that would leave the window are cut
  smoothly (they leave the detector; on a periodic grid they would wrap round). The regimes on the HUD: Kontakt
  (z = 0, F = 10), Direktkontrast (0.1–10), holographisch (down to 256² F = 1), Fernfeld (below); the stripes are a few pixels
  wide, the outline 256, so the stripes turn holographic first.
- **Apparatus**: a small bench of its own in the hutch, away from the endstation: the beam from the dark, the tiger on
  a holder (dark when absorbing, glass-clear when a phase object), a detector on a rail whose face shows the picture,
  one monitor with the picture and a profile across its middle. The detector's place on the rail follows log F (a
  picture of the distance, not to scale). "Fahren" drives it from contact to the far field.
- **Page**: Objekt [Absorbierend | Phase], Stärke, Bild [Tiger | Eigenes Bild], Fresnelzahl (log slider + field);
  toolbar Fahren / Anhalten, views Übersicht | Detektor | Monitor.
