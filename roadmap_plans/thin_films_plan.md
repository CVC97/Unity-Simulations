# Plan — Seifenhaut und Newtonsche Ringe

Handoff for the Claude session that builds it. Written 2026-12-11 at Carlo's request (roadmap 3.32, Optik:
interference in thin films). **Status 2026-12-11: built** with the recommendations of §9 (taken as they stand: Carlo
asked for the plan to be implemented); see `design_notes.md` §21, where the departures are recorded. Seen in a headless
browser only; the look (§4) is not yet tuned by Carlo.

Read first: `README.md`, `design_notes.md`:
- §4 the noir look: tone mapping and film grain are in the shared volume, see §4.6 here
- §5 the bridge contracts
- §6 the site, including the topic headings and the numbering
- §8 adding a simulation
- §9 pitfalls: NaN in a shader becomes a white blob; keyboard capture on pages with inputs
- §19 GINIX: generated tables as C#, textures computed in C#, monitors in the scene, the Fresnel tab's contrast
- §20 Nebelkammer: the newest scene setup, a shader driven by the simulation's clock

Also `roadmap.md` §1 and §5 (spectral colours in optics, glow colours).

Templates: `Assets/Ginix/` for the monitors, the generated tables and the R8 or half-float textures written from C#.
`Assets/CloudChamber/` for the newest scene setup on `NoirBuild` and a shader that runs on the simulation's time.


## 1 Why this experiment, and what the simulation adds

A soap film in a wire ring, held up in front of a lamp, shows bands of colour that sink slowly while the film drains.
The top turns black just before the film bursts. A curved glass lying on a flat one shows coloured rings round the
point of contact. Two glass plates with a hair between them show straight fringes.

All three are one effect: light reflected at the front and the back of a thin layer interferes. The colour tells the
layer's thickness to a few nanometres. In the hall the colours are seen from a distance, or projected, and nobody can
say how thick the film is where it is green.

The simulation shows:

- **The thickness behind each colour.** Double-click a point to see its thickness and the spectrum reflected there,
  with the wavelengths that cancel. A profile beside the film shows the thickness at each height.
- **Why the thinnest film is black.** The reflection at the front face (air → water) jumps in phase by half a
  wavelength, the one at the back (water → air) does not. A film much thinner than the wavelength cancels every
  colour.
- **Colours from white light, fringes from one colour.** In white light only the first few orders are coloured; thicker
  layers turn white again because the orders overlap. Sodium light shows black and yellow fringes much further. A
  filter with a wavelength slider shows the rings growing with λ (r ∝ √λ).
- **The Newton glass under pressure.** Tightening the screws brings rings out of the centre, one per half wavelength
  of approach. The black spot of contact grows by Hertz's law, the same as in the Kugelstoßpendel. Unequal screws move
  the centre.
- **Measuring with light.** In the wedge, the fringe spacing gives the hair's thickness: Δx = λL/(2D).
- **The burst in slow motion** (optional, §9): the hole runs across the film at the Taylor–Culick speed
  v = √(2σ/(ρh)). It is fastest in the black film: 7 m/s at 1 µm, 41 m/s at 30 nm, so the film is gone in a few
  milliseconds.


## 2 The apparatus (estimated; "Maße geschätzt")

One station on a small bench in front of a light box. Its holder takes the object of the tab, like a bench in the hall
where the objects are swapped:

- **The light box**: a dark housing with a diffusing screen of 50 × 50 cm and a halogen lamp behind it (3200 K).
  - It stands behind and above the camera, ≈ 0.9 m from the object and ≈ 0.3 m higher, tilted towards the object.
  - The object is tilted back by ≈ 10°, so it reflects the box into the camera over its whole face.
  - The box is the scene's main light: what is seen on the films is its reflection.
  - A **sodium lamp** (a glowing yellow tube in its own housing) and a **filter slot** in front of the screen are
    switches (§5).
- **The soap film** (Seifenhaut): a wire ring Ø 8 cm with a handle, on a stand with a vertical slide. Below it a flat
  dish of soap solution (water, washing-up liquid, glycerol). **Neue Haut** lowers the ring into the dish and lifts
  it out with a new film (≈ 1.5 s).
- **The Newton glass** (Newtonsche Ringe): the classic "Newtonsches Farbenglas", in a round metal frame Ø 6 cm.
  - A flat plate and a plate with a slightly convex face (R ≈ 5 m), pressed together by three screws at 120°.
  - The screws turn visibly when their sliders move.
- **The wedge** (Keil): two microscope slides (76 × 26 mm), touching along one short edge.
  - At the other edge a hair (Ø 50–100 µm, a slider) or a strip of paper lies between them.
  - Two small clips hold them on a black holder.

The camera is ≈ 0.45 m from the object, slightly above it. A close view for each object: the film's middle, the
rings' centre, a few fringes. The camera orbits within limits that keep the light box behind it. Past them the films
reflect nothing, as in the hall (§4.3).


## 3 Physics

Plain C# assembly `ThinFilmPhysics`, double precision, no engine references, tested with `dotnet test`.

**The optics is exact**: Airy's formula with Fresnel coefficients, real dispersion and CIE colorimetry. **The soap
film's drainage and its bursting moment are models**, stated on the page. The burst's speed is physics
(Taylor–Culick).

- **Colour** (`Colorimetry`):
  - The CIE 1931 2° colour matching functions, 380–780 nm in 1 nm steps, stored as a generated C# table. The script
    `Tools/make_cie.py` reads CIE's official CSV, as GINIX's materials and the Nebelkammer's stopping powers.
  - Light sources:
    - halogen: Planck at 3200 K
    - sodium: the D lines 589.0 / 589.6 nm, 2 : 1
    - interference filter: a Gaussian of 10 nm FWHM on the halogen spectrum, its centre λ on a slider (400–700 nm)
  - XYZ → linear sRGB. **White balanced to the lamp** (Bradford), so a thick film looks white, as the eye adapts in
    the hall. Stated in one sentence.
  - Without the balance everything would be orange: 3200 K is warm.
- **One layer** (`Film`): reflectance and transmittance of a layer between two media, by Airy's sum over all
  reflections. Both polarisations at the angle of incidence, unpolarised average. The layer's phase is 4π n d cos θ_t / λ.
  - **The angle matters**: at 30° incidence a soap film's colours shift by 7 % in thickness. So orbiting changes the
    colours slightly, as in reality.
  - Dispersion:
    - soap solution: water's refractive index (a published formula, Daimon & Masumura) + 0.005 for the surfactant
      and glycerol (n_D ≈ 1.34, stated)
    - glass: BK7 (Sellmeier)
    - air: 1
- **Thick glass** around the gap (Newton glass and wedge): the outer faces reflect incoherently (the glass is
  millimetres thick, far beyond the coherence length).
  - The total is the gap's coherent reflectance combined with the two outer faces' ≈ 4 % each, by the incoherent sum
    of multiple reflections.
  - This is why the Newton glass's colours are pastel: true, and the page says why.
- **Numbers** (computed 2026-12-11; n = 1.33, 3200 K, balanced):

  | Film thickness | Reflected (% of the lamp) | Colour seen |
  |---|---|---|
  | 5 nm | 0.05 % | black |
  | 30 nm (the common black film) | 1.5 % | dark grey |
  | 100 nm | 7.7 % | white-grey |
  | 150 nm | | yellow-orange |
  | 180 nm | | red |
  | 200 nm | 0.6 % | purple |
  | 250 nm | | blue |
  | 300 nm | | green |
  | 350 nm | | orange |
  | 400 nm | | purple (second order) |
  | 1–1.5 µm | | pale pink and green |
  | ≥ 2 µm | ≈ 4 % | white |

- **The soap film's thickness** (`Drainage`, a model): h(y, t) = max(h_black, min(h₀, √(K y / t))), with y the
  depth below the top of the film.
  - The shape is the self-similar solution of drainage under gravity (Mysels): bands of one thickness sink at a
    steady speed (y ∝ t), and their spacing grows.
  - **K is tuned, not computed.** With rigid surfaces (Poiseuille, K = 4μ/(ρg)) colours would take an hour. Real
    films drain ≈ 500 times faster (mobile surfaces, marginal regeneration). K is set so the first colours come after
    ≈ 20 s and the black film after ≈ 1–2 min, as with washing-up liquid with glycerol. Stated.
  - h₀ ≈ 5 µm after dipping.
  - A **thicker rim** at the wire (the Plateau border, ≈ 3 mm wide).
  - The **common black film** (≈ 30 nm): where h falls below ≈ 60 nm the film jumps to it. It forms a dark cap at the
    top with a sharp lower edge that grows downwards.
  - **No swirls** (roadmap 3.32): marginal regeneration needs a model of the surfactant, and noise would fake it. The
    page says the real film also swirls at its edges.
- **The burst** (`Burst`):
  - **When**: a model. With the black film present, a hazard rate grows with its area, so a film lives ≈ 1–3 min
    (stated). Or at once with **Anstechen** (a needle from the side).
  - **How**: true. The hole's edge runs at v = √(2σ/(ρh)) through the local thickness (σ ≈ 25 mN/m), from the point
    of rupture: in the black cap, or at the needle.
  - The front's arrival times are computed once per burst on a 256² grid. That is Dijkstra/fast marching with the
    local speed (< 10 ms).
  - The thicker rim of the hole is drawn as a faint bright edge. Its droplets are not drawn (stated).
- **Newton glass** (`NewtonGlass`):
  - The gap: d(ρ) = d_min + ρ²/(2R) before contact.
  - Under force, **Hertz**: the contact radius a = (3FR / 4E*)^(1/3), the approach a²/R. Glass on glass: E 72 GPa,
    ν 0.22.
  - Outside the contact, Hertz's closed-form gap.
  - The three screws: each has a spring (stiffness estimated) between frame and plate. Their mean travel gives the
    force; their differences tilt the plate by α, which moves the point of contact by Rα (1 mrad → 5 mm).
  - With the screws loose there is a small air gap: d_min ≈ 0.5 µm, a dust grain (stated). Tightening brings the
    centre through the orders down to the black spot.
  - **Numbers** at R = 5 m:
    - sodium dark rings at r_m = √(mλR): 1.72, 2.43, 2.97, 3.43 mm; the 10th at 5.4 mm
    - contact radius a 0.46 mm at 1 N, 1.0 mm at 10 N
    - the approach 43 nm at 1 N and 200 nm at 10 N: tightening from 1 to 10 N brings ≈ ½ ring out of the centre;
      closing the dust gap, ≈ 2 rings
  - Optionally **water in the gap**: the rings shrink by √1.33.
- **Wedge** (`Wedge`): d(x) = D x / L.
  - Spacing in sodium light: 0.59 mm for a hair of 50 µm, 0.37 mm for 80 µm (170 and 272 fringes over the slide).
  - In white light only the first ≈ 6 fringes at the touching edge are coloured.
  - Optionally water in the gap.
- **The colour tables** (`ColourLut`):
  - For each light, a table of the linear-RGB reflectance and transmittance over the thickness (0–4 µm, 4096 steps)
    and cos θ (16 steps), computed in C#.
  - Halogen: 400 wavelengths × 65 536 entries, ≈ 0.1–0.3 s in WebAssembly, once at start.
  - Sodium and filter: a few wavelengths, quick enough to redo while the λ slider moves.
  - Separate tables for the soap film (water in air) and for the gap (air between glass).
- **Time**: the drainage runs in real time with the controller's own Tempo (0.1 … 10: a Zeitraffer above 1, stated),
  never `Time.timeScale`. A burst takes 3–10 ms, so it is shown 2000 × slower ("2000-fach verlangsamt", §9). Pause
  freezes everything.
- **Measuring** (`Probe`): for the point picked, the thickness or gap, its order (d in half-wavelengths at 589 nm), and
  the spectrum R(λ) for the monitor.

Tests (EditMode + `dotnet test`):
- Airy:
  - R + T = 1 for lossless layers
  - the two-beam limit for weak reflections
  - a free film: R → 0 as d → 0
  - a quarter-wave layer of MgF₂ on glass at 550 nm: R = 1.26 % (closed form)
  - at the Brewster angle R_p = 0
- Colour:
  - the CIE table's chromaticity of 590 nm: (0.5752, 0.4242)
  - the balanced lamp gives (1, 1, 1)
  - the soap film's sequence: luminance minimum near 200 nm, maximum near 100 nm (numbers above)
- Newton:
  - dark-ring radii √(mλR) within 0.1 % (thin-gap limit)
  - Hertz's contact radius and approach against the formulas
  - the tilt moving the contact by Rα
  - rings conserved: N(d_min) changes by 1 per λ/2
- Wedge: the spacing λL/(2D).
- Drainage:
  - a band's depth linear in t
  - the black cap's edge at h = 60 nm
- Burst: in a uniform film the arrival time = distance / v_TC.
- Determinism with a seed (the burst's moment and point).


## 4 The look

1. **The shot**: a ring of wire against black, inside it a film of colour, horizontal bands of yellow, purple, blue
   and green.
   - They sink slowly and widen; at the top a black cap grows.
   - Everything else is dark: the box behind the camera, the stand in grey metal at the edge of the light.
2. **The films are computed per pixel** (`Noir/ThinFilm`):
   - **The thickness**:
     - the soap film: an R16F texture of h (256²) written by C# each frame from the model, with the burst's mask
     - the Newton glass: a radial texture d(ρ) around the contact point
     - the wedge: linear in the shader
   - **The colour**: looked up in the table by thickness and angle.
   - **The pixel's average over its range of thicknesses** comes free from the GPU's mipmaps. The thickness is the
     texture coordinate, so the sampler's derivatives pick the level. Without this, the wedge's 0.4 mm fringes
     shimmer into moiré at a distance. Check the anisotropy with a filter test.
   - **Guard every division and pow** (design notes §9: a NaN becomes a white blob in the bloom).
3. **What the film reflects**:
   - The shader traces the reflected view ray to the light box (an analytic rectangle with soft edges) and multiplies
     by the box's radiance. The transmitted ray likewise (the box behind, seen through the film from the far side).
   - So the colours are where the box is mirrored. Seen from behind, the film shows the transmitted colours: pale and
     complementary, as in reality.
   - Past the orbit's limits the film goes dark but for its edge.
   - The box's radiance is set so the brightest band (100 nm, 7.7 %) stays below the bloom threshold.
4. **Glass**: no environment reflections (Galton, Eimer). The outer faces reflect the light box through the same
   shader (the incoherent 4 %), so the Newton glass and the slides look like glass and their rings pastel.
5. **The stand and frame**: the shared grey metals. The dish's soap solution is a dark surface with a faint reflection
   of the box. The light box's housing is black and its screen is not in the default view.
6. **Tone mapping**: the shared volume's tone mapping and contrast change hues and saturation.
   - **Check first**, on screenshots, that the film's sequence survives (yellow, purple, blue, green). Compare with
     the table's colours and with photographs of soap films.
   - If not, the film's shader writes its colour so it comes through unchanged. Ask Carlo before changing the shared
     volume.
   - The film grain stays.
7. **Helpers** (*Anzeige*; all off = the bare experiment):
   - *Dicke*: an in-scene instrument beside the stand (a monitor like GINIX's) showing the profile h(y) of the film,
     at the film's own height scale, on a log axis 10 nm – 10 µm. The colour sequence is drawn along the axis.
     - Newton glass: the gap d(ρ) along a radius.
     - Wedge: d(x).
     - The point measured is red on the curve.
   - *Spektrum*: on the same monitor, at the measured point, the reflected spectrum R(λ) × lamp. The curve is drawn
     over the spectral colours, so the missing wavelengths show as gaps; the minima are labelled with their λ.
   - *Maßstab*:
     - the wedge: a millimetre scale along the slide
     - the Newton glass: a scale through the centre
   - *Strahlen*: at the measured point, a magnified cut through the layer with the two reflected rays and their phase
     jumps ("λ/2" at the front face; "1000-fach vergrößert" or as fits, stated).
8. **Light**:
   - Key light: the light box as a soft area-like spot from behind the camera, on the stand and the frame only. The
     film's colours come from its own shader, not from this light.
   - Rim light: as shared.
   - Ambient: very low.
   - No snow: dust in the light would read as droplets on the film.
   - The sodium lamp's tube glows yellow (glow colour, roadmap §5). With it on, the scene's light is yellow and the
     grey metals turn yellow-grey: true, and the one accent.

Risks:
- tone mapping eating the colours (6)
- moiré on fine fringes (2)
- the white or black film looking flat and fake: the angle dependence and the box's soft edge give it life
- the film reading as a flat disc: its Plateau rim and the wire's highlight give it depth


## 5 Scenarios, controls, helpers (German UI, formal "Sie", short texts, no apparatus numbers)

| Tab | Content |
|---|---|
| **Seifenhaut** | The ring with a new film: the bands sink, the black cap grows, the film bursts. Licht [Weiß \| Natrium]; Dicke on. |
| **Newtonsche Ringe** | The Newton glass: three screws (sliders), Licht [Weiß \| Natrium \| Filter] with λ; Spalt [Luft \| Wasser]. |
| **Keil** | The slides with a hair: Haardicke (50–100 µm) or Papier; Licht [Weiß \| Natrium \| Filter]; Maßstab on. |

Panel *Versuch*: Licht, λ (filter only), and per tab:
- Seifenhaut: Zeitraffer (via Tempo) and Zeitlupe beim Platzen [An | Aus] (§9)
- Newtonsche Ringe: Schraube A, B, C (0 … 1 turn); Spalt
- Keil: Abstandhalter [Haar | Papier] and its thickness; Spalt

*Anzeige*: Dicke, Spektrum, Maßstab, Strahlen.

Toolbar:
- pause
- Neustart: a new film; the screws back to loose
- **Neue Haut** as the red primary in Seifenhaut, and Anstechen beside it
- Tempo: 0.1 … 10 in Seifenhaut; 0.1 … 1 elsewhere, where little moves

Stage button: "Heranholen" (the close view). **A double-click on the film or glass measures** there: the point red,
and the HUD shows the thickness or gap in nm and the order. A double-click beside it clears.

HUD:
- Seifenhaut: Alter der Haut, Dicke oben/unten, after a burst "Geplatzt nach … s"
- Newtonsche Ringe: Andruck (N), Kontaktradius, Spalt in der Mitte
- Keil: Streifenabstand, Haardicke
- the measurement

Text (short):
- why a thin layer is coloured: two reflections, one with a phase jump
- why the top turns black
- why thick layers look white
- in Newton's rings the radius grows with √(order) and with √λ
- in the wedge you read the hair's thickness off the fringe spacing
- one sentence: the drainage's pace and the moment of bursting are a model; the colours and the burst's speed are
  computed


## 6 Bridge (draft; document as a §5 table in design_notes when built)

`ThinFilmBridge` on `WebBridge`, `source: "thinfilm"`.

Commands:
- `ApplyPreset {tab, light: "white" | "sodium" | "filter", wavelength (nm), screws [a, b, c], gap: "air" | "water",
  spacer: "hair" | "paper", spacerUm, burstSlowMotion, timeScale, paused, show}`
- `SetHelpers {thickness, spectrum, ruler, rays}`
- `SetLight`, `SetWavelength`, `SetScrews`, `SetGap`, `SetSpacer`, `SetBurstSlowMotion`, `SetTimeScale`,
  `SetPaused`, `SetView`, `SetCamera` (test hook), `Restart`
- `NewFilm` (Neue Haut), `Pierce` (Anstechen)
- `PickAt` (JSON `{x, y}`: the canvas point, 0…1 from the bottom left)

No component on `WebBridge` may have a method named like a command (design notes §9).

State ~10 Hz real time, also paused:
- `run, time, tab, light, wavelength`
- `film {ageS, topNm, bottomNm, blackFraction, burst: null | {atS, progress}}`
- `newton {forceN, contactRadiusMm, centreGapNm, contactOffsetMm}`
- `wedge {spacerUm, spacingMm, fringes}`
- `picked {thicknessNm, order, x, y}` (null if none)
- `timeScale, actualTimeScale, lagging, paused`


## 7 Building it, in milestones

1. **Physics assembly + tests** (§3): CIE table, Airy, the colour tables, Newton/Hertz, wedge, drainage, burst.
   Render the tables to a PNG strip (colour vs thickness, all lights) and **show Carlo before the scene**. It is the
   whole picture in one image, and it can be compared with published soap-film colour charts.
2. **The film shader on the soap film first**: the ring, the light box, the drainage running.
   - **Screenshots to Carlo early** (colours after tone mapping, the black cap, the box's reflection).
   - The headless-browser check (memory note) with its frame rate.
   - Then the burst.
3. The Newton glass with its screws and Hertz contact; the wedge; the monitor (Dicke, Spektrum); the helpers; picking
   and measuring; the sodium lamp and filter.
4. Page `thin-films/`:
   - start-page row under *Optik*, tag "Interferenz", as **09** before the GINIX-Experiment (§9). The GINIX-Experiment
     becomes 10, the Nebelkammer 11, the Galton-Brett 12 (design notes §6, §8).
   - thumbnail `assets/thumbs/thin-films.svg`: greyscale, the ring on its stand with banded lines inside, the box's
     corner.
   - build profile *Web - ThinFilm - Release*, a text copy of the Nebelkammer's.
   - `SimBuild` item → `../thin-films/sim`.
5. `design_notes.md`: §1, §2, §5 table, a new section; README; roadmap status.

Unity layout under `Assets/ThinFilm/`:
- `ThinFilmScene.unity`: a file copy of `CloudChamberScene.unity`, own GUID
- `Physics/` (asmdef `ThinFilmPhysics`)
- `Scripts/`
- `Shaders/` (`Noir/ThinFilm`)
- `Tests/EditMode/`
- `Tools/` (`make_cie.py`, not built)
- `Editor/ThinFilmSceneSetup.cs` on `NoirBuild`


## 8 Lessons to carry over

- Generated tables as C# (GINIX, Nebelkammer), so the physics runs in `dotnet test` without Unity.
- Glass without environment reflections, only highlights (Galton, Eimer).
- A white surface blooms (the Kreisel's disk, GINIX's monitors): the films' brightest bands stay below the bloom
  threshold.
- Guard every pow, log, sqrt and division in a shader (GINIX's NaN).
- The controller's own Tempo; "Bild verlangsamt" when the frame can't keep up.
- Event-driven recomputation (GINIX): the colour tables for the filter only when λ changes, the burst's arrival times
  once per burst.
- Labels small; a monitor never white.
- A page with number fields (if any) needs Unity's keyboard capture off (design notes §9).
- Serialized values override script defaults: tuning in the setup script.
- Carlo keeps the Unity editor open: he runs the menu steps and the build; batch mode only when he says it's closed.


## 9 Questions for Carlo (ask before building; recommendations first)

| Question | Recommendation |
|---|---|
| How the films are seen | **Directly, in front of a light box behind the camera**, so the camera can move round them (colours shift with the angle, pale complementary colours from behind). Alternative: as in many halls, the film projected through a lens onto a screen (large and mirrored, but the camera just looks at a screen). |
| Monochromatic light | **A sodium lamp** (the classic; yellow-black fringes) **plus an interference filter with a λ slider** (rings growing with √λ). The roadmap's "laser light" would speckle through a diffuser; a laser isn't used for this in the hall. |
| The burst | **Shown at its true speed, 2000 × slowed down** ("Zeitlupe beim Platzen", on by default, stated): the hole runs faster through the black film than through the colours. Alternative: the film just vanishes, as the eye sees it. |
| The Newton glass's pressing | **Three screws as sliders** (tilt moves the centre, the force grows the black spot by Hertz). Alternative: one slider "Andruck" with the centre fixed. |
| A fourth tab "Entspiegelung" | **Not now**: a coated and an uncoated glass side by side (the purple residual of a λ/4 layer). It's cheap with the same tables, so a later addition if wanted. |
| Sound | **None.** |
| Place on the start page | **Optik, as 09, before the GINIX-Experiment** (interference before holography; the lecture's order), tag "Interferenz". The GINIX-Experiment, Nebelkammer and Galton-Brett move up to 10–12. |
