# Plan — Prisma, Spektrum, Regenbogen

Handoff for the Claude session that builds it. Written 2026-12-12 at Carlo's request (roadmap 3.28, Optik:
dispersion). **Status: plan**, nothing built. The questions of §9 are open; their recommendations stand if Carlo asks
for the plan to be implemented as it is.

Read first: `README.md`, `design_notes.md`:
- §4 the noir look
- §5 the bridge contracts
- §6 the site, including the topic headings and the numbering
- §8 adding a simulation
- §9 pitfalls: NaN in a shader becomes a white blob; keyboard capture on pages with inputs; `NoirBuild.StoreMesh` and
  line meshes
- §11 Foucault-Pendel: the oculus and `Noir/LightShaft` (a beam seen in the air)
- §16 Galton-Brett: glass without environment reflections
- §19 GINIX: event-driven computation in stepped jobs, monitors in the scene
- §21 Seifenhaut und Newtonsche Ringe: the colorimetry this page builds on (CIE, Planck, Bradford), the monitor, and
  the lesson that every shiny face turned to a bright source mirrors it into the bloom

Also `roadmap.md` §1 and §5 (spectral colours in optics, computed from the wavelengths; the HeNe laser as the red
accent).

Templates:
- `Assets/ThinFilm/`: the newest scene setup on `NoirBuild`, the colour code, the monitor
- `Assets/Ginix/`: recomputation on change, in steps of a frame
- `Assets/Shared/Shaders/LightShaft.shader`: beams in the air


## 1 Why this experiment, and what the simulation adds

A beam of white light through a glass prism fans out into a band of colours on a screen. A round flask of water in a
lamp's beam throws a ring of colours back onto a screen beside the lamp. Outdoors, with the sun behind you and rain in
front, a bow stands at 42° round the point opposite the sun. A second, fainter bow stands outside it at 51°, its
colours reversed, and the sky between the two is darker.

All three come from one fact: the refractive index depends on the wavelength (dispersion). The prism shows it
directly. The drop adds a minimum of deviation, where many rays leave in almost the same direction.

The simulation shows:

- **The dispersion itself.** n(λ) for each glass on the monitor, with the rays of a few wavelengths through the prism.
  Flint glass fans the colours out 2½ times as far as crown glass. A dense flint does it 7 times as far.
- **The minimum deviation.** Turning the prism moves the spectrum on the screen. It stops and turns back at the
  minimum, as students find it on the spectrometer.
- **Why a wide beam stays white.** With a wide slit the colours overlap in the middle and only the edges are coloured.
  The spectrum needs a narrow slit (or a narrow hole, as in Newton's shutter).
- **Newton's experiments.** One colour picked out by a slit is bent by a second prism but not split again (the
  *experimentum crucis*). A lens gathers the whole spectrum into a white spot. A card that blocks part of the spectrum
  turns the spot into the complementary colour.
- **The rays in one drop.** A single ray (the laser) walks across the flask. Its deviation falls, stops at 138° and
  rises again. All rays near that turn leave together: that is the bow. With two reflections inside, the turn is at
  231°, which is the secondary bow.
- **The bow is a direction, not a place.** It moves with the observer: walk along the rain and it walks with you. From
  the side, a cone from your eye shows which drops send you red and which violet.
- **What the hall can't show.** The sun's height (above 42° there is no bow). The drop size: small drops give pale bows
  and extra bands inside (supernumeraries), large drops vivid ones. The polarisation: through a turned polariser part
  of the bow vanishes. Paused rain: each drop sends you one colour only.


## 2 The apparatus (estimated; "Maße geschätzt")

Two places in one scene: a **bench** for the prism, Newton and the flask, and a **rain curtain** in the same dark hall.
The tab chooses one, as in GINIX's bench and endstation.

**The bench** (black, ≈ 2.5 × 0.8 m), in thin fog from a fog machine, so the beams are seen (roadmap §3, Optik):
- **The lamp**: a halogen lamp (3200 K) in a black housing with a condenser and a **slit** (width a slider). A
  projection lens behind it images the slit on the screen.
- **The prism table**: a turntable with a degree ring (the 3.26 refraction page will want the same one). An equilateral
  prism, faces 6 × 6 cm.
- **The screen**: a matte white board 1.2 × 0.5 m at ≈ 1.5 m. Seen only where the spectrum falls on it; the room's
  light leaves it dark grey.
- **Newton's kit** (tab Newtons Versuche):
  - a board with a slit that slides across the spectrum
  - a second prism on its own table behind it
  - a large lens (Ø 12 cm) that gathers the spectrum into a spot on a second, small screen
  - a black card on a slider that blocks part of the spectrum before the lens
- **The flask** (tab Ein Tropfen): a round-bottom flask Ø 10 cm, thin glass, filled with water, on a ring stand.
  - The screen stands *between* the lamp and the flask, with a hole of Ø 12 cm that lets the beam through.
  - The primary bow is a ring on that screen, radius 27 cm at a distance of 30 cm (tan 42°). The secondary is a ring
    of 37 cm.
  - For the single ray: a **HeNe laser** (633 nm, the red accent) on a vertical slide, its beam parallel to the axis
    at a set height. The water has a trace of milk, so the beam shows inside (the hall's trick; Tyndall scattering).

**The rain** (tab Regenbogen):
- A **sprinkler bar** under the ceiling: a pipe with nozzles, 10 m long, 5 m up. The curtain falls into a long black
  trough on the floor. The curtain is ≈ 1 m deep.
- **The sun** through a high window behind the observer: a parallel shaft (the Foucault's oculus, wide and slanted).
  The window's height in the wall follows the sun-height slider. Its light is the only light on the curtain.
- The observer stands 4 m in front of the curtain. At a sun height of 15°: the bow's top 2.0 m above the eye, its
  half-width at eye level 3.3 m; the secondary's top 3.0 m up (§3, the geometry).
- No snow anywhere: dust in the beams would read as drops. The fog on the bench is a uniform haze in the shader, not
  particles.


## 3 Physics

Plain C# assembly `SpectrumPhysics`, double precision, no engine references, tested with `dotnet test`.

**Exact**: the dispersion, Snell and Fresnel at every face, the rays through prism and drop, the colours. **Airy's
theory** of the bow near its angle (a classic approximation, checked against Lorenz–Mie offline). **Models, stated on
the page**: the drop-size distribution, the rain's density, the fog's scattering.

- **Colour** (the thin films' code, made shared, §9):
  - the CIE 1931 2° observer (`ThinFilmCie`, from the CIE's CSV), Planck, XYZ → linear sRGB **white-balanced to the
    source** (Bradford)
  - the bench: the halogen at 3200 K, balanced to it, as on the thin-films page
  - the sun: Planck at 5800 K (stated: no atmosphere), balanced to it
  - spectral colours lie outside sRGB. How to show them (add white, as the thin films do, or clip) is decided on the
    colour strip of milestone 1 (§9).
- **Dispersion** (`Media`, λ in nm):
  - glasses by Schott's Sellmeier coefficients: N-BK7 (crown), F2 (flint), SF11 (dense flint)
  - water by Daimon & Masumura (20 °C, as in `ThinFilmMedia.Water`)

  | | n(400 nm) | n_d | n(700 nm) | Abbe number |
  |---|---|---|---|---|
  | BK7 | 1.5308 | 1.5168 | 1.5131 | 64.2 |
  | F2 | 1.6522 | 1.6200 | 1.6126 | 36.4 |
  | SF11 | 1.8454 | 1.7847 | 1.7718 | 25.7 |
  | Water | 1.3436 | 1.3334 | 1.3305 | 55.8 |

- **The prism** (`Prism`): rays in the prism's principal plane, Snell at both faces, Fresnel's transmission for s and p
  (unpolarised light), total reflection where it happens.
  - Equilateral prism, the incidence set for the minimum deviation at 589 nm:

    | Glass | D_min (589 nm) | Incidence | Spread 400–700 nm | On the screen at 1.5 m |
    |---|---|---|---|---|
    | BK7 | 38.6° | 49.3° | 1.58° | 41 mm |
    | F2 | 48.2° | 54.1° | 3.98° | 104 mm |
    | SF11 | 66.3° | 63.2° | 10.8° | 282 mm |
    | Water (hollow prism) | 23.6° | 41.8° | 1.01° | 26 mm |

  - **The spectrum on the screen** (`ScreenSpectrum`): for each wavelength (2 nm steps), the slit's image at its
    place, weighted by the lamp's spectrum and the transmission. Summed to XYZ, then RGB, per millimetre of the screen
    (a 1D table, recomputed when glass, angle or slit change).
    - The prism's dispersion is not linear: violet is spread wider than red, so the red end is brighter per millimetre.
      True, and unlike the grating's even spectrum (3.39).
    - A wide slit (5 mm and more): a white middle with coloured edges. This comes out of the same sum.
- **Newton** (`Newton`):
  - The slit board picks a band of wavelengths (the slit's width over the dispersion at that place: ≈ 5 nm with F2 at
    the default). The second prism deviates it by its own n(λ). The band's width on the second screen is the one the
    slit let through, no wider. That is the experiment's point, and it is exact here.
  - The lens images the prism's face onto the small screen. There the spectrum is white again. Behind the focus it
    spreads into colours again, reversed (Newton's own observation).
  - The card blocks a band. The spot then has the colour of the rest (the complementary colour), computed by CIE.
- **The drop** (`Drop`; sphere radius a, index n(λ), k internal reflections):
  - A ray at impact parameter b = a sin i leaves deviated by D_k(i) = 2(i − r) + k(π − 2r), with sin i = n sin r. Its
    weight is the Fresnel product T_in · R^k · T_out, separately for s and p.
  - The bow is the extremum of D_k: cos² i = (n² − 1)/(k² + 2k). The angles from the antisolar point (water, 20 °C):

    | λ (nm) | n | Primary (k = 1) | Secondary (k = 2) |
    |---|---|---|---|
    | 400 | 1.3436 | 40.57° | 53.62° |
    | 450 | 1.3396 | 41.13° | 52.61° |
    | 550 | 1.3347 | 41.83° | 51.33° |
    | 589 | 1.3334 | 42.03° | 50.98° |
    | 650 | 1.3317 | 42.27° | 50.54° |
    | 700 | 1.3305 | 42.44° | 50.24° |

    The primary is 1.9° wide, red outside. The secondary is 3.4° wide, red inside. Alexander's band between them is
    ≈ 8° wide. The sun is 0.53° across, so it smears each colour over a quarter of the primary's width.
  - **Polarisation** at the bow's ray (computed): the primary is 93 % polarised along the bow, the secondary 81 %.
    The Fresnel product (mean of s and p) is 0.046 for the primary and 0.019 for the secondary.
  - **Geometric intensity** (`DropScattering`): I_k(θ) = Σ over the rays b·|db/dθ|/sin θ × weight. Taken for k = 0
    (the outer reflection: a faint glow at every angle) and k = 1, 2. So it is brighter inside the primary and outside
    the secondary, and darker between them, as in the sky.
  - **Near the bow, Airy** (`Airy`): I ∝ Ai²(−z), with z = Δθ (2 k² a² / D″)^{1/3} (k = 2π/λ here, D″ = d²D/d(b/a)²
    at the turn). Joined to the geometric part where the two agree (tested for continuity). Numbers at 550 nm:

    | Drop radius | Main maximum inside the geometric angle | First supernumerary beyond the main maximum |
    |---|---|---|
    | 0.1 mm | 0.90° | 1.98° |
    | 0.25 mm | 0.49° | 1.07° |
    | 0.5 mm | 0.31° | 0.68° |
    | 1 mm | 0.20° | 0.43° |

  - **Drop sizes**: a gamma distribution of fixed relative width (σ/ā ≈ 0.25, a model, stated) about the slider's
    mean, 0.1–1.5 mm radius. The supernumeraries survive the averaging for small drops and wash out for large ones,
    as observed. Drops above ≈ 1 mm are flattened in reality and weaken the bow's top. Not modelled, stated.
  - **The sun's disc**: each table convolved with a uniform disc of 0.53° (no limb darkening, stated).
  - **The flask**: the same formulas with a = 5 cm. Airy's bands are then 0.01° apart, far below the lamp's angular
    size, so the flask's bow is geometric. The thin glass wall changes no angle (a concentric thin shell keeps the ray's
    angles inside). It adds two weak reflections per crossing (Fresnel, included).
  - **Check against Lorenz–Mie**: a script `Tools/mie_reference.py` (offline, numpy, not built) computes Mie's
    intensity for a = 0.1 and 0.25 mm at three wavelengths. The tests compare the main maximum's and the first
    supernumerary's angles. Airy is known to be weakest for small drops; the slider's lower limit is set where the
    error stays below 0.1°.
- **The phase tables** (`BowTable`): RGB of the scattered sunlight against the scattering angle θ (0.05° steps), for
  s and p separately. Recomputed when the drop size changes, in steps within a frame's budget (GINIX's pattern).
  Estimate: 81 wavelengths × 3600 angles × 16 drop sizes ≈ 5 M Airy evaluations, ≈ 0.2–0.5 s in WebAssembly. Measure
  first.
- **The rain's geometry** (`RainGeometry`): the sun's rays are parallel, so along one view ray every drop scatters at
  the **same angle θ**. A pixel's radiance is the table at θ times the column of drops it crosses in the sunlit part of
  the curtain. That is exact for single scattering and is what the shader computes (§4).
  - The drops fall at their terminal speed (Gunn & Kinzer): 0.7 m/s at 0.2 mm diameter, 2.1 m/s at 0.5 mm, 4.0 m/s at
    1 mm, 6.5 m/s at 2 mm.
  - Where the bow stands, for the observer 4 m in front of the curtain:

    | Sun height | Bow's top above the eye | Half-width at eye level | Secondary's top |
    |---|---|---|---|
    | 10° | 2.5 m | 3.5 m | 3.5 m |
    | 15° | 2.0 m | 3.3 m | 3.0 m |
    | 20° | 1.6 m | 3.1 m | 2.4 m |

    Above 42° the primary's top sinks below the eye; at noon in summer there is no bow.
- **Time**: the rain falls in real time with the controller's own Tempo (0.05 … 1: a Zeitlupe below 1), never
  `Time.timeScale`. Pause freezes the drops. The bench has nothing that moves in time but the laser's slide and the
  turntable, which follow their sliders.
- **Measuring** (`Probe`): a double-click on a screen gives the wavelength there (the dominant one, with the band's
  width). On the rain, it gives the angle from the antisolar point and the wavelengths that reach the eye from there.

Tests (EditMode + `dotnet test`):
- Dispersion: Schott's catalogue values n_d, n_F, n_C (BK7, F2, SF11) to 10⁻⁵; water at 589 nm 1.3334.
- Prism:
  - the minimum deviation in closed form, n = sin((A + D)/2) / sin(A/2), against the traced ray (10⁻⁹)
  - D(i) has its minimum there
  - total reflection beyond the critical angle
  - energy: T + R + what is lost = 1 at each face
- The spectrum on the screen: a narrow slit gives the wavelength at each place within its band; a wide slit's middle is
  white (chromaticity of the lamp within 0.01).
- Newton:
  - the second prism's band no wider than the slit's
  - the recombined spot's colour = the lamp's white (0.01)
  - spot plus the blocked band = white
- Drop:
  - the extremum of D_k against the closed form, both k
  - the table of angles above
  - the polarisation at the bow's ray (93 %, 81 %)
  - the geometric I(θ) integrated over all angles = the incident power × the Fresnel shares (energy)
  - Airy's z against a numerical diffraction integral of the cubic wavefront
  - Airy against Mie (above)
  - continuity where Airy joins the geometric part
- Rain: θ constant along a view ray; the bow's position for the table's sun heights; no bow above 42°.
- Colour: the thin films' tests stay green after the code moves to Shared (§9).


## 4 The look

1. **The shot**:
   - The bench in the fog: a white beam leaves the lamp's slit, enters the dark prism and fans out into colours. The
     fan glows faintly in the haze and ends in a band of colour on the screen.
   - The rain: a dark hall, a slanting shaft of sunlight from a high window, the curtain of rain shimmering grey. In it
     the bow, and outside it the fainter second one.
2. **The beams in the fog** (`Noir/SpectrumBeam`, a variant of `LightShaft`):
   - The white beam before the prism: a narrow box, brightness ∝ the path through it, as `LightShaft`.
   - **The fan after the prism**: a thin wedge mesh in the principal plane, its u coordinate the angle. The colour is
     looked up in the same table as the screen (angle → RGB), so fan and screen match by construction.
   - Inside the prism the beam shows faintly (glass scatters a little).
   - The fog's brightness tuned so the fan reads but stays below the bloom threshold. The screen is the brightest
     thing.
3. **The screen**: a matte surface whose colour is the 1D table along its width times the slit image's profile across
   its height. Lit by nothing else (the key light leaves it out, a rendering layer). Guard every division (NaN, §9).
4. **Glass**: no environment reflections (Galton, Eimer). Highlights and edges only. The lamp's mirror image in the
   prism's faces is real: it is the reflected part of the beam. Draw it as a weak beam (Fresnel's R), not as a bloom
   star.
5. **The flask**: water as dark glass. The beam inside is visible in the milky water (Tyndall, faint). The screen with
   the hole shows the ring of colours. The bright inside of the ring and the dark band are on the screen too (from the
   geometric part).
6. **The rain** (`Noir/Rain`):
   - The curtain is a box. The shader intersects the view ray with it and with the sunlit shaft, and integrates a
     density along it: streaks scrolling down at the terminal speed (a texture of falling streaks, three layers at
     different scales).
   - The colour: the phase table at θ (the view ray against the sun's direction) times the column density. One lookup
     per pixel, the integral only of the density.
   - **Near drops as particles** (a few thousand within ≈ 2 m of the camera's ray to the bow), each a short streak (the
     eye's 1/60 s) in the colour of the table at *its own* θ. Paused, the bow dissolves into single drops of single
     colours.
   - The polariser: a filter before the camera (a ring at the edge of the view, its angle shown). Each pixel takes s
     and p by the angle between the filter and the bow's tangent there (the direction round the antisolar point).
   - The bow's peak (a = 0.5 mm, 15°) tuned below the bloom threshold, as the thin films' brightest band.
   - The shaft itself is faintly visible in the spray's mist (the same haze as the bench).
7. **Tone mapping**: check first, on the colour strip and then on screenshots, that the spectrum keeps its hues after
   the shared Neutral tone mapping (the thin films' sequence survived it). Ask Carlo before changing the shared
   volume.
8. **Helpers** (*Anzeige*; all off = the bare experiment):
   - *Strahlen*: rays of seven wavelengths (400, 450, 500, 550, 600, 650, 700 nm) as thin lines in their colours.
     Through the prism (bench), through the flask (Ein Tropfen: rays across the whole aperture, crowding at the bow's
     angle), and in a magnified drop at the measured point on the rain ("Tropfen 4000-fach vergrößert" for 0.5 mm, as
     fits).
   - *Winkel*: the deviation and the normal at the prism; on the rain the antisolar point (where the shadow of your
     head would be) and circles at 42° and 51° from it, dashed.
   - *Kegel* (rain only): seen from the side (the stage button), the cone of 40.6–42.4° from the observer's eye round
     the antisolar line. The drops inside it glow in the colour they send to the observer, not to the camera; the page
     says so. The observer is a small grey marker where the camera stood.
   - *Monitor* (an instrument on the bench, like the thin films'; on the rain, at the observer's side):
     - Prisma and Newton: n(λ) of the glass; the intensity along the screen with the spectral colours under it
     - Ein Tropfen: D(b) for red and violet, the laser's ray as a red point walking along it, the minimum marked; with
       white light I(θ), the ring's profile
     - Regenbogen: I(θ) from 35° to 55° for the current drop size, the measured angle red
9. **Light**:
   - Bench: a soft key light from above on the apparatus (grey metals, dark steel), the screen and fog left out.
   - Rain: the sun is the key light (a directional light in the window's shaft, on the bar, the trough and the
     floor). Nothing else lights the curtain: its colour comes from its own shader.
   - Rim light as shared, ambient very low.

Risks:
- the spectrum's colours after tone mapping and out of gamut (7, §9)
- the rain reading as noise or as a flat grey sheet: the streaks' scale and the shaft's edge give it depth
- the bow too faint against the curtain's own brightness, or blooming: one number (the sun's irradiance) to tune
- the fog veiling the bench: keep it faint, only beams show it
- the phase tables' time on a phone (measure; fewer drop sizes in the distribution if needed)


## 5 Scenarios, controls, helpers (German UI, formal "Sie", short texts, no apparatus numbers)

| Tab | Content |
|---|---|
| **Prisma** | The bench: lamp, slit, prism, screen. Glas [Kronglas \| Flintglas \| Schwerflint \| Wasser]; Drehung des Prismas; Spaltbreite. Strahlen on. |
| **Newtons Versuche** | Versuch [Ein Farbton \| Wiedervereinigung]: the slit board and the second prism, or the lens with the card. Flintglas. |
| **Ein Tropfen** | The flask, the screen with the hole. Licht [Laser \| Weißes Bündel]; Höhe des Strahls (laser). Strahlen and Monitor on. |
| **Regenbogen** | The rain. Sonnenhöhe (0–50°); Tropfengröße (0,1–1,5 mm); Polarisationsfilter [Aus \| An] and its angle. Winkel off. |

Panel *Versuch* per tab:
- Prisma: Glas, Drehung des Prismas (incidence 30–85°), Spaltbreite (0.2–8 mm)
- Newtons Versuche: Versuch; Ausgewählte Farbe (the slit board's place, shown as λ); Karte (place and width)
- Ein Tropfen: Licht; Höhe des Strahls (b/a 0–1); Reflexionen im Tropfen [Eine \| Zwei \| Beide]
- Regenbogen: Sonnenhöhe, Tropfengröße, Polarisationsfilter, Filterwinkel

*Anzeige*: Strahlen, Winkel, Kegel (Regenbogen), Monitor.

Toolbar:
- pause (rain only)
- Neustart: the tab's preset
- Tempo 0.05 … 1 (rain only: nothing else moves in time)
- the red primary: Regenbogen "Regen an / aus"; Ein Tropfen "Laser fahren" (the laser sweeps from the axis to the edge
  in ≈ 8 s, its point running along D(b) on the monitor); none in Prisma and Newton

Stage button: "Heranholen" (the screen's spectrum; the flask; on the rain "Von der Seite", the overview with the
cone). **A double-click measures** (§3). A double-click on the monitor brings it close.

HUD:
- Prisma: Glas with n_d, Ablenkung (with "Minimum" when there), Breite des Spektrums
- Newtons Versuche: Ausgewählt (λ and band), Ablenkung im zweiten Prisma; Fleck ("weiß", or its dominant wavelength,
  marked "Komplementärfarbe" when the card blocks a band)
- Ein Tropfen: Einfallshöhe b/a, Ablenkung, Winkel zum Gegenpunkt, at the minimum "Regenbogenwinkel"
- Regenbogen: Sonnenhöhe, Bogen (42° from the antisolar point, its top's height), Tropfen, the measurement

Text (short):
- why the prism splits white light: each colour is refracted differently; violet the most
- why a narrow slit: a wide beam's colours overlap into white
- Newton's conclusion: the colours are in the white light, the prism only sorts them
- why the bow is at 42°: the deviation's minimum; rays near it leave together
- why the second bow is reversed and fainter, why the sky is darker between them
- the bow moves with you; everyone sees their own
- one sentence: the drop sizes' spread and the rain's density are a model; the angles, colours and polarisation are
  computed


## 6 Bridge (draft; document as a §5 table in design_notes when built)

`SpectrumBridge` on `WebBridge`, `source: "spectrum"`; `SimulationTime` on an object of its own.

Commands:
- `ApplyPreset {tab: "prism" | "newton" | "drop" | "rain", glass: "bk7" | "f2" | "sf11" | "water", incidenceDeg,
  slitMm, newtonMode: "single" | "recombine", pickNm, cardNm, cardWidthNm, light: "laser" | "white", impact,
  reflections: 1 | 2 | 0 (both), sunDeg, dropMm, polariser, polariserDeg, raining, timeScale, paused, show}`
- `SetHelpers {rays, angles, cone, monitor}`
- `SetGlass`, `SetIncidence`, `SetSlit`, `SetNewtonMode`, `SetPick`, `SetCard`, `SetLight`, `SetImpact`,
  `SetReflections`, `SetSun`, `SetDropSize`, `SetPolariser`, `SetRain`, `SweepLaser`, `SetTimeScale`, `SetPaused`,
  `SetView`, `SetCamera` (test hook), `Restart`
- `PickAt` (JSON `{x, y}`: the canvas point, 0…1 from the bottom left)

No component on `WebBridge` may have a method named like a command (design notes §9).

State ~10 Hz real time, also paused:
- `run, time, tab`
- `prism {glass, nd, incidenceDeg, deviationDeg, minDeviationDeg, atMinimum, widthMm}`
- `newton {pickNm, bandNm, deviationDeg, spot {x, y, dominantNm, complementary}}`
- `drop {light, impact, deviationDeg, antisolarDeg, atBow}`
- `rain {sunDeg, dropMm, bowTopM, visible, tableReady}`
- `picked {valid, nm, bandNm, angleDeg}`
- `timeScale, actualTimeScale, lagging, paused`


## 7 Building it, in milestones

1. **Colour code to Shared** (§9), the thin films' tests green. Then the physics assembly and its tests (§3): media,
   prism, the screen's spectrum, Newton, the drop, Airy, the tables, the Mie script.
   - Render **a colour strip** and **show Carlo before the scene**: the spectrum on the screen for each glass at a
     narrow and a wide slit, and the bow's colour against the angle (35–55°) for drop radii 0.1, 0.25, 0.5 and 1 mm.
     It is the whole page's colour in one image and can be compared with photographs and with MiePlot's pictures.
     Both ways of showing out-of-gamut colours side by side.
2. **The bench with the prism**: lamp, slit, fan in the fog, screen.
   - Screenshots to Carlo early (the fan's brightness, the screen's colours after tone mapping).
   - The headless-browser check (memory note) with its frame rate.
3. **The rain**: the curtain shader, the sun's shaft, the near drops, the polariser. The page's shot and its largest
   risk; screenshots at three sun heights and three drop sizes.
4. Ein Tropfen (flask, laser, monitor) and Newton's kit; the helpers; picking and measuring.
5. Page `spectrum/`:
   - start-page row under *Optik*, tag "Dispersion", as **09**, before Seifenhaut und Newtonsche Ringe (§9).
     Seifenhaut becomes 10, the GINIX-Experiment 11, the Nebelkammer 12, the Galton-Brett 13 (design notes §6, §8).
   - thumbnail `assets/thumbs/spectrum.svg`: greyscale, the prism on its table, the fan of lines to the screen.
   - build profile *Web - Spectrum - Release*, a text copy of the ThinFilm's.
   - `SimBuild` item → `../spectrum/sim`.
6. `design_notes.md`: §1, §2, §5 table, a new section; README; roadmap status.

Unity layout under `Assets/Spectrum/`:
- `SpectrumScene.unity`: a file copy of `ThinFilmScene.unity`, own GUID
- `Physics/` (asmdef `SpectrumPhysics`, referencing `SharedPhysics`)
- `Scripts/`
- `Shaders/` (`Noir/SpectrumBeam`, `Noir/SpectrumScreen`, `Noir/Rain`)
- `Tests/EditMode/`
- `Tools/` (`mie_reference.py`, not built)
- `Editor/SpectrumSceneSetup.cs` on `NoirBuild`


## 8 Lessons to carry over

- Generated tables as C# (GINIX, Nebelkammer, thin films), so the physics runs in `dotnet test` without Unity.
- Glass without environment reflections, only highlights (Galton, Eimer).
- Every shiny face turned to a bright source mirrors it into the bloom (the thin films' rod and screws): the prism
  table's ring, the flask's stand and the sprinkler bar dark steel or blackened.
- A white surface blooms (the Kreisel's disk, GINIX's monitors): the screen's brightest colour and the bow's peak stay
  below the bloom threshold.
- Guard every pow, log, sqrt and division in a shader (GINIX's NaN). Airy's function and the geometric 1/sin θ go to
  the table, not the shader.
- The controller's own Tempo; "Bild verlangsamt" when the frame can't keep up.
- Event-driven recomputation in steps (GINIX): the bow's tables when the drop size changes, the screen's table when
  glass, angle or slit change.
- Labels small; a monitor never white.
- A page with number fields (if any) needs Unity's keyboard capture off (design notes §9).
- Serialized values override script defaults: tuning in the setup script.
- Carlo keeps the Unity editor open: he runs the menu steps and the build; batch mode only when he says it's closed.


## 9 Questions for Carlo (ask before building; recommendations first)

| Question | Recommendation |
|---|---|
| The drop on the bench | **A water-filled round flask** (the hall's demonstration): the bow at the true 42°, a ring on a screen with a hole. The roadmap's "large glass sphere" would put the bow at 21° (n = 1.52): not the rainbow's angle. |
| The rain's light | **Sunlight through a high window into the dark hall**: parallel, 0.53° across, the sun's height a slider. A lamp in the hall would be at a finite distance and bend the bow out of its circle; outdoors would lose the noir look. |
| Drop sizes and fogbow | **A slider 0.1–1.5 mm with Airy's theory** (supernumeraries for small drops). A fogbow tab (drops of 10–50 µm, the white bow) needs Lorenz–Mie at run time: **later**, if wanted. |
| The polariser on the rain | **Yes**: cheap (s and p are computed anyway) and striking: the bow is 93 % polarised, so turned across it the bow's top or sides vanish. |
| Newton's card and comb | **The card** (the complementary colour of the spot). Newton's comb, moving through the spectrum (the spot flickers, fast it is white again): **not now**. |
| Beyond red and violet | **Not now**: Herschel's thermometer beyond red, a fluorescent screen beyond violet. A possible later tab "Jenseits des Sichtbaren". |
| Out-of-gamut colours | **Decide on the colour strip** (milestone 1): adding white (the thin films' way, pastel but true in hue) or clipping (saturated, hues shift). Both shown side by side. |
| The colour code | **Move the generic part of `ThinFilmColour` and `ThinFilmCie` to `Assets/Shared/Physics`** (`SharedPhysics`, GUIDs kept), the white balance taking the source as a parameter. The thin films' tests must stay green; their build need not be redone. Alternative: a copy, which drifts. |
| Sound | **None.** A soft rain hiss (off by default) later, if wanted. |
| Effort | **M–L rather than the roadmap's M**: the rain is a page of its own in effort. If it must be smaller: Newton's experiments as a switch in the Prisma tab instead of a tab. |
| Place on the start page | **Optik, as 09, before Seifenhaut und Newtonsche Ringe** (dispersion before interference, the lecture's order), tag "Dispersion". The others in Optik and after move up by one (10–13). |
