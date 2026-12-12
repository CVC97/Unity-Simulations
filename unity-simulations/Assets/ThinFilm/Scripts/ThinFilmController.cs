using System;
using System.Collections.Generic;
using UnityEngine;


// Runs Seifenhaut und Newtonsche Ringe (thin_films_plan.md): one station in front of a light box, its holder taking the
// ring with the soap film, the Newton glass or the wedge. The physics is ThinFilmPhysics; the colours are computed per
// pixel by Noir/ThinFilm from the state set here (the film's age, the burst's arrival times, the Newton glass's contact,
// the wedge's spacer, the light's lines and the box). The soap film drains at the controller's own Tempo (never
// Unity's time scale); a burst runs in its Zeitlupe (2000 × slower at Tempo 1); the pause goes through SimulationTime
// (Time.timeScale = 0) and freezes everything. Sits on the Station object.
public class ThinFilmController : MonoBehaviour {
    public const float BurstSlowdown = 2000f;
    public const float DipSeconds = 1.6f;

    [Header("Parts (placed by the setup)")]
    [SerializeField] private Renderer soapFilm;
    [SerializeField] private Renderer newtonFilm;
    [SerializeField] private Renderer wedgeFilm;
    [SerializeField] private GameObject soapKit, newtonKit, wedgeKit;
    [SerializeField] private Transform ringSlide;                               // moves down to dip the ring
    [SerializeField] private float dipDepth = 0.135f;
    [SerializeField] private Transform needle;                                  // Anstechen: slides in from the right
    [SerializeField] private Transform[] screwHeads = new Transform[3];
    [SerializeField] private GameObject hair, paper;
    [SerializeField] private Transform boxScreen;                               // the light box's diffuser (faces the station)
    [SerializeField] private Vector2 boxHalfSize = new Vector2(0.5f, 0.4f);
    [SerializeField] private Renderer boxScreenRenderer;
    [SerializeField] private Light keyLight;
    [SerializeField] private Transform marker;                                  // the measured point (red)

    [Header("Experiment")]
    [SerializeField] private string tab = "soap";                               // "soap" | "newton" | "wedge"
    [SerializeField] private LightKind lightKind = LightKind.White;
    [SerializeField, Range(400f, 700f)] private float filterNm = 550f;
    [SerializeField] private bool water = false;
    [SerializeField, Range(0f, 1f)] private float screwA = 0f, screwB = 0f, screwC = 0f;
    [SerializeField] private bool paperSpacer = false;
    [SerializeField, Range(10f, 150f)] private float spacerUm = 70f;
    [SerializeField] private bool burstSlowMotion = true;
    // Tempo as a slider in the Inspector, on a log scale: −1 = 0.1×, 0 = real time, 1 = 10×
    [SerializeField, Range(-1f, 1f)] private float tempoLog10 = 0f;

    [Header("Look")]
    [SerializeField] private float boxRadiance = 4f;                            // the diffuser's radiance (linear; the lamp's white)
    // the diffuser seen directly (from behind the film): drawn just below the bloom's threshold, as an eye adapting to it,
    // so the film in front of it shows its pale transmitted colours instead of a white square (the reflections keep
    // the full radiance)
    [SerializeField] private float boxShownRadiance = 0.9f;
    [SerializeField] private float boxSoftEdge = 0.05f;                         // m
    [SerializeField] private float keyIntensity = 1.2f;
    [SerializeField] private int seed = 20261211;

    [Header("Readout (written in Play mode)")]
    [SerializeField] private float filmAge;
    [SerializeField] private string filmStage = "film";

    // the soap film's life
    public enum Stage { Film, Bursting, Burst, Dipping, Piercing }

    private readonly Dictionary<FilmKind, ColourLut> luts = new Dictionary<FilmKind, ColourLut>();
    private readonly Dictionary<FilmKind, Texture2D> lutTextures = new Dictionary<FilmKind, Texture2D>();
    private readonly NewtonGlass glass = new NewtonGlass();
    private Burst burst;
    private Stage stage = Stage.Film;
    private double age;                                                         // the film's age (s, simulated)
    private double burstAt;                                                     // its age when it burst
    private double burstElapsed;                                                // s of the burst's own time
    private double burstDuration;                                               // s until the last of the film is gone
    private Vector2 burstPoint;
    private Texture2D arrival;
    private float dipTime, pierceTime;
    private float timeFactor = 1f;
    private MaterialPropertyBlock block;
    private bool lightsDirty = true;
    private bool configured;                                                    // a preset came (it may come before Start)

    // the measurement
    public bool HasPick { get; private set; }
    public Vector2 PickLocal { get; private set; }                              // m in the film's frame
    public float PickCos { get; private set; } = 1f;

    public int Run { get; private set; }
    public string Tab => tab;
    public LightKind LightSource => lightKind;
    public float FilterNm => filterNm;
    public bool Water => water;
    public bool PaperSpacer => paperSpacer;
    public float SpacerUm => spacerUm;
    public bool BurstSlowMotion => burstSlowMotion;
    public float TimeFactor => timeFactor;
    public Stage FilmStage => stage;
    public double Age => age;
    public double BurstAt => burstAt;
    public double BurstProgress => stage == Stage.Bursting && burstDuration > 0 ? Math.Min(1, burstElapsed / burstDuration) : stage == Stage.Burst ? 1 : 0;
    public NewtonGlass Glass => glass;
    public FilmKind GapKind => water ? FilmKind.GapWater : FilmKind.GapAir;
    public FilmKind Kind => tab == "soap" ? FilmKind.Soap : GapKind;
    public bool FilmShown => tab != "soap" || stage == Stage.Film || stage == Stage.Bursting || stage == Stage.Piercing;
    public Renderer ActiveFilm => tab == "newton" ? newtonFilm : tab == "wedge" ? wedgeFilm : soapFilm;
    public (double r, double g, double b) LightColour { get; private set; } = (1, 1, 1);


    // ---- called by the bridge / Inspector ----

    // a preset: the tab's object in the holder, the settings, a new film (soap) or the screws as given
    public void Configure(string tabName, LightKind light, float nm, bool waterGap, float a, float b, float c, bool paperStrip, float um, bool slowBurst, float startAge = 0f) {
        tab = tabName == "newton" || tabName == "wedge" ? tabName : "soap";
        lightKind = light;
        filterNm = Mathf.Clamp(nm, 400f, 700f);
        water = waterGap;
        screwA = Mathf.Clamp01(a); screwB = Mathf.Clamp01(b); screwC = Mathf.Clamp01(c);
        paperSpacer = paperStrip;
        spacerUm = Mathf.Clamp(um, 10f, 150f);
        burstSlowMotion = slowBurst;
        lightsDirty = true;
        Unpick();
        ShowKits();
        StartFilm();
        age = Mathf.Max(0f, startAge);
        configured = true;
        Run++;
    }

    public void SetLight(LightKind kind) { lightKind = kind; lightsDirty = true; }
    public void SetWavelength(float nm) { filterNm = Mathf.Clamp(nm, 400f, 700f); lightsDirty = true; }
    public void SetGap(bool waterGap) { water = waterGap; }
    public void SetScrews(float a, float b, float c) { screwA = Mathf.Clamp01(a); screwB = Mathf.Clamp01(b); screwC = Mathf.Clamp01(c); }
    public void SetSpacer(bool paperStrip, float um) { paperSpacer = paperStrip; spacerUm = Mathf.Clamp(um, 10f, 150f); }
    public void SetBurstSlowMotion(bool on) => burstSlowMotion = on;

    public void SetTimeFactor(float value) {
        timeFactor = Mathf.Clamp(value, 0.05f, 20f);
        tempoLog10 = Mathf.Log10(timeFactor);
    }

    // Neustart: a new film (dipped at once); the screws back to loose
    [ContextMenu("Neustart")]
    public void Restart() {
        screwA = screwB = screwC = 0f;
        Unpick();
        StartFilm();
        Run++;
    }

    // Neue Haut: the ring goes down into the dish and comes up with a new film
    [ContextMenu("Neue Haut")]
    public void NewFilm() {
        if (tab != "soap") return;
        stage = Stage.Dipping;
        dipTime = 0f;
    }

    // Anstechen: the needle comes in from the side and touches the film at its right edge
    [ContextMenu("Anstechen")]
    public void Pierce() {
        if (tab != "soap" || stage != Stage.Film) return;
        stage = Stage.Piercing;
        pierceTime = 0f;
    }

    // a test hook (the bridge's SetFilmAge): the soap film as it is at this age, its burst drawn anew from there
    public void SetAgeForTest(float seconds) {
        if (tab != "soap") return;
        StartFilm();
        age = Mathf.Max(0f, seconds);
    }

    private void StartFilm() {
        stage = Stage.Film;
        age = 0;
        burstElapsed = 0;
        burst ??= new Burst((ulong)seed);
        burst.Reset();
        if (needle != null) needle.localPosition = NeedleOut;
    }

    private void ShowKits() {
        if (soapKit != null) soapKit.SetActive(tab == "soap");
        if (newtonKit != null) newtonKit.SetActive(tab == "newton");
        if (wedgeKit != null) wedgeKit.SetActive(tab == "wedge");
    }


    // ---- the colour tables ----

    private ColourLut Lut(FilmKind kind) {
        if (!luts.TryGetValue(kind, out ColourLut lut)) {
            lut = new ColourLut(kind);
            luts[kind] = lut;
        }
        return lut;
    }

    // the table of a film, finished now if it isn't yet (the one on show), as a texture with its mipmaps
    private Texture2D LutTexture(FilmKind kind) {
        if (lutTextures.TryGetValue(kind, out Texture2D tex)) return tex;
        ColourLut lut = Lut(kind);
        lut.BuildAll();
        tex = MakeTexture(lut);
        lutTextures[kind] = tex;
        return tex;
    }

    // RGBA half floats: rgb the colour, a the incoherent value's luminance (the shader's far colour); mipmaps by box
    // filtering here (averaging along the thickness is the point: a pixel sees a range of thicknesses)
    private static Texture2D MakeTexture(ColourLut lut) {
        int w = ColourLut.Steps, h = ColourLut.Rows;
        var tex = new Texture2D(w, h, TextureFormat.RGBAHalf, true, true) {
            name = "ColourLut " + lut.Film, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8,
        };
        var level = new float[4 * w * h];
        for (int row = 0; row < h; row++) {
            float far = (float)ThinFilmColour.Luminance((lut.Far[3 * row], lut.Far[3 * row + 1], lut.Far[3 * row + 2]));
            for (int k = 0; k < w; k++) {
                int s = 3 * (w * row + k), o = 4 * (w * row + k);
                level[o] = lut.Rgb[s]; level[o + 1] = lut.Rgb[s + 1]; level[o + 2] = lut.Rgb[s + 2]; level[o + 3] = far;
            }
        }
        int mip = 0;
        while (true) {
            var halves = new ushort[level.Length];
            for (int i = 0; i < level.Length; i++) halves[i] = Mathf.FloatToHalf(level[i]);
            tex.SetPixelData(halves, mip);
            if (w == 1 && h == 1 || mip == tex.mipmapCount - 1) break;
            int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2);
            var next = new float[4 * nw * nh];
            for (int y = 0; y < nh; y++) for (int x = 0; x < nw; x++) for (int ch = 0; ch < 4; ch++) {
                float sum = 0; int count = 0;
                for (int dy = 0; dy < (h > 1 ? 2 : 1); dy++) for (int dx = 0; dx < (w > 1 ? 2 : 1); dx++) {
                    sum += level[4 * ((2 * y + dy) * w + 2 * x + dx) + ch]; count++;
                }
                next[4 * (y * nw + x) + ch] = sum / count;
            }
            level = next; w = nw; h = nh; mip++;
        }
        tex.Apply(false, true);
        return tex;
    }


    void Awake() {
        block = new MaterialPropertyBlock();
        burst = new Burst((ulong)seed);
        arrival = new Texture2D(Burst.Grid, Burst.Grid, TextureFormat.RHalf, false, true) {
            name = "BurstArrival", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
        };
    }

    void Start() {
        if (configured) return;                                                 // the page's preset was first: keep it
        SetTimeFactor(Mathf.Pow(10f, tempoLog10));
        ShowKits();
        StartFilm();
    }

    void OnValidate() {
        float factor = Mathf.Pow(10f, tempoLog10);
        if (Application.isPlaying && !Mathf.Approximately(factor, timeFactor)) SetTimeFactor(factor);
        lightsDirty = true;
    }


    void Update() {
        float dt = Time.deltaTime;                                              // 0 while paused
        glass.Turns[0] = screwA; glass.Turns[1] = screwB; glass.Turns[2] = screwC;
        if (tab == "soap") AdvanceFilm(dt);
        Animate(dt);
        // the tables not on show, a row a frame, so a tab change finds them ready
        foreach (FilmKind kind in new[] { FilmKind.Soap, FilmKind.GapAir, FilmKind.GapWater }) {
            ColourLut lut = Lut(kind);
            if (!lut.Done) { lut.BuildRow(); break; }
        }
        if (lightsDirty) ApplyLight();
        ApplyBox();
        ApplyFilms();
        PlaceMarker();
        filmAge = (float)age;
        filmStage = stage.ToString();
    }

    private void AdvanceFilm(float dt) {
        switch (stage) {
            case Stage.Film: {
                double step = dt * timeFactor;
                if (step > 0 && burst.Step(age, step)) {
                    age += step;
                    (double x, double y) = burst.PointInBlack(age);
                    StartBurst(new Vector2((float)x, (float)y));
                } else {
                    age += step;
                }
                break;
            }
            case Stage.Piercing:
                age += dt * timeFactor;
                pierceTime += dt;
                if (pierceTime >= 0.6f) StartBurst(new Vector2((float)(Drainage.Radius - Drainage.RimWidth - 0.0005), 0f));
                break;
            case Stage.Bursting:
                burstElapsed += burstSlowMotion ? dt * timeFactor / BurstSlowdown : dt * 10;   // without the Zeitlupe: gone in a frame
                if (burstElapsed > burstDuration) stage = Stage.Burst;
                break;
            case Stage.Dipping:
                dipTime += dt;
                if (dipTime >= DipSeconds) StartFilm();
                break;
        }
    }

    // the hole's edge from the point, through the film as it is now
    private void StartBurst(Vector2 point) {
        stage = Stage.Bursting;
        burstAt = age;
        burstElapsed = 0;
        burstPoint = point;
        double t = age;
        double[] times = Burst.ArrivalTimes(point.x, point.y, (x, y) => Drainage.ThicknessAt(x, y, t));
        var halves = new ushort[times.Length];
        double longest = 0;
        for (int i = 0; i < times.Length; i++) {
            double ms = double.IsInfinity(times[i]) ? 60000 : times[i] * 1000;
            if (!double.IsInfinity(times[i])) longest = Math.Max(longest, times[i]);
            halves[i] = Mathf.FloatToHalf((float)Math.Min(60000, ms));
        }
        arrival.SetPixelData(halves, 0);
        arrival.Apply(false, false);
        burstDuration = longest + 1e-4;
        if (HasPick) Unpick();
    }

    private Vector3 NeedleOut => new Vector3(0.075f, 0f, 0f);
    private Vector3 NeedleIn => new Vector3((float)(Drainage.Radius - Drainage.RimWidth), 0f, 0f);

    private void Animate(float dt) {
        // the ring's dip: down (40 %), in the liquid (15 %), up (45 %)
        if (ringSlide != null) {
            float y = 0f;
            if (stage == Stage.Dipping) {
                float s = dipTime / DipSeconds;
                y = s < 0.4f ? Mathf.SmoothStep(0, 1, s / 0.4f) : s < 0.55f ? 1f : 1f - Mathf.SmoothStep(0, 1, (s - 0.55f) / 0.45f);
            }
            ringSlide.localPosition = new Vector3(0f, -dipDepth * y, 0f);
        }
        if (needle != null) {
            float s = stage == Stage.Piercing ? Mathf.SmoothStep(0, 1, pierceTime / 0.6f) : stage == Stage.Bursting || stage == Stage.Burst ? 1f : 0f;
            if (stage == Stage.Burst || stage == Stage.Dipping) s = 0f;
            needle.localPosition = Vector3.Lerp(NeedleOut, NeedleIn, s);
        }
        for (int i = 0; i < 3; i++) {
            if (screwHeads[i] == null) continue;
            float turns = i == 0 ? screwA : i == 1 ? screwB : screwC;
            screwHeads[i].localRotation = Quaternion.Euler(0f, 0f, -360f * turns);
        }
        if (hair != null) hair.SetActive(!paperSpacer);
        if (paper != null) paper.SetActive(paperSpacer);
    }


    // ---- what the shader needs ----

    private void ApplyLight() {
        lightsDirty = false;
        List<ThinFilmColour.Line> lines = ThinFilmColour.Lines(lightKind, filterNm, out (double r, double g, double b) colour);
        LightColour = colour;
        var n = new Vector4[8];
        var c = new Vector4[8];
        if (lightKind != LightKind.White) {
            for (int k = 0; k < lines.Count && k < 8; k++) {
                double nm = lines[k].Nm;
                n[k] = new Vector4((float)ThinFilmMedia.Soap(nm), (float)ThinFilmMedia.Water(nm), (float)ThinFilmMedia.Bk7(nm), (float)nm);
                c[k] = new Vector4((float)lines[k].R, (float)lines[k].G, (float)lines[k].B, 0f);
            }
        }
        Shader.SetGlobalVectorArray("_TfLineN", n);
        Shader.SetGlobalVectorArray("_TfLineColour", c);
        Shader.SetGlobalFloat("_TfLineCount", lightKind == LightKind.White ? 0 : Mathf.Min(8, lines.Count));
        var col = new Color((float)colour.r, (float)colour.g, (float)colour.b);
        Shader.SetGlobalVector("_TfLightColour", new Vector4(col.r, col.g, col.b, lightKind == LightKind.White ? 0f : 1f));
        if (boxScreenRenderer != null) {
            boxScreenRenderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", col * boxShownRadiance);
            boxScreenRenderer.SetPropertyBlock(block);
            block.Clear();
        }
        if (keyLight != null) {
            float max = Mathf.Max(col.r, Mathf.Max(col.g, col.b));
            keyLight.color = col / Mathf.Max(1e-3f, max);
            keyLight.intensity = keyIntensity * ThinFilmLuminance(col);
        }
    }

    private static float ThinFilmLuminance(Color c) => Mathf.Clamp(0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b, 0.15f, 1f);

    private void ApplyBox() {
        if (boxScreen == null) return;
        Shader.SetGlobalVector("_TfBoxCentre", boxScreen.position);
        Shader.SetGlobalVector("_TfBoxNormal", -boxScreen.forward);            // the quad's visible side faces −forward
        Vector3 u = boxScreen.right, v = boxScreen.up;
        Shader.SetGlobalVector("_TfBoxU", new Vector4(u.x, u.y, u.z, boxHalfSize.x));
        Shader.SetGlobalVector("_TfBoxV", new Vector4(v.x, v.y, v.z, boxHalfSize.y));
        var c = LightColour;
        Shader.SetGlobalVector("_TfBoxRadiance", new Vector4((float)c.r * boxRadiance, (float)c.g * boxRadiance, (float)c.b * boxRadiance, boxSoftEdge));
    }

    private void ApplyFilms() {
        if (tab == "soap" && soapFilm != null) {
            soapFilm.GetPropertyBlock(block);
            block.SetTexture("_Lut", LutTexture(FilmKind.Soap));
            block.SetTexture("_Arrival", arrival);
            block.SetFloat("_Mode", 0f);
            block.SetFloat("_FilmAge", (float)age);
            block.SetFloat("_FilmPresent", FilmShown ? 1f : 0f);
            block.SetFloat("_BurstOn", stage == Stage.Bursting ? 1f : 0f);
            block.SetFloat("_BurstElapsedMs", (float)(burstElapsed * 1000));
            block.SetVector("_Drain", new Vector4((float)Drainage.H0, (float)Drainage.Speed, (float)Drainage.Offset, (float)Drainage.Radius));
            block.SetVector("_Black", new Vector4((float)Drainage.BlackJump, (float)Drainage.BlackNm, (float)Drainage.RimWidth, (float)Drainage.RimNm));
            block.SetFloat("_LutMaxNm", (float)ColourLut.MaxNm);
            soapFilm.SetPropertyBlock(block);
            block.Clear();
        }
        if (tab == "newton" && newtonFilm != null) {
            newtonFilm.GetPropertyBlock(block);
            block.SetTexture("_Lut", LutTexture(GapKind));
            block.SetFloat("_Mode", 1f);
            block.SetFloat("_Water", water ? 1f : 0f);
            (double cx, double cy) = glass.Contact;
            block.SetVector("_Contact", new Vector4((float)cx, (float)cy, glass.InContact ? (float)glass.ContactRadius : 0f, (float)glass.CentreGap));
            block.SetFloat("_Curvature", (float)NewtonGlass.CurvatureRadius);
            block.SetFloat("_LutMaxNm", (float)ColourLut.MaxNm);
            newtonFilm.SetPropertyBlock(block);
            block.Clear();
        }
        if (tab == "wedge" && wedgeFilm != null) {
            wedgeFilm.GetPropertyBlock(block);
            block.SetTexture("_Lut", LutTexture(GapKind));
            block.SetFloat("_Mode", 2f);
            block.SetFloat("_Water", water ? 1f : 0f);
            block.SetVector("_Wedge", new Vector4(-(float)Wedge.SlideLength / 2, (float)Wedge.SpacerAt, spacerUm * 1000f, 0f));
            block.SetFloat("_LutMaxNm", (float)ColourLut.MaxNm);
            wedgeFilm.SetPropertyBlock(block);
            block.Clear();
        }
    }


    // ---- the thickness anywhere (the probe, the monitor) ----

    // the film's thickness or gap (nm) at a point of its own frame (m); false where there is none
    public bool ThicknessAt(Vector2 p, out double nm) {
        nm = 0;
        switch (tab) {
            case "newton":
                if (p.magnitude > NewtonGlass.GlassRadius) return false;
                nm = glass.GapAt(p.x, p.y);
                return true;
            case "wedge":
                if (Mathf.Abs(p.x) > Wedge.SlideLength / 2 || Mathf.Abs(p.y) > Wedge.SlideWidth / 2) return false;
                nm = Wedge.GapAt(p.x + Wedge.SlideLength / 2, spacerUm);
                return true;
            default:
                if (!FilmShown || stage == Stage.Bursting) return false;
                if (p.magnitude > Drainage.Radius) return false;
                nm = Drainage.ThicknessAt(p.x, p.y, age);
                return true;
        }
    }

    // the order: the path difference 2 n d over 589 nm (for the gap: d in half wavelengths of sodium light)
    public double Order(double nm) => ThinFilmOptics.PathDifference(Kind, nm, 1, 589) / 589;


    // ---- picking ----

    // a double-click at a point of the stage (viewport 0…1 from the bottom left): measures the film there, or clears
    public bool PickAt(Camera cam, float u, float v) {
        Renderer film = ActiveFilm;
        Unpick();
        if (film == null) return false;
        Ray ray = cam.ViewportPointToRay(new Vector3(u, v, 0f));
        Transform t = film.transform;
        var plane = new Plane(t.forward, t.position);
        if (!plane.Raycast(ray, out float enter)) return false;
        Vector3 local = t.InverseTransformPoint(ray.GetPoint(enter));
        var p = new Vector2(local.x, local.y);
        if (!ThicknessAt(p, out _)) return false;
        HasPick = true;
        PickLocal = p;
        PickCos = Mathf.Abs(Vector3.Dot(ray.direction.normalized, t.forward));
        return true;
    }

    public void Unpick() {
        HasPick = false;
        if (marker != null) marker.gameObject.SetActive(false);
    }

    private void PlaceMarker() {
        if (marker == null) return;
        Renderer film = ActiveFilm;
        bool show = HasPick && film != null && ThicknessAt(PickLocal, out _);
        if (marker.gameObject.activeSelf != show) marker.gameObject.SetActive(show);
        if (!show) return;
        Transform t = film.transform;
        // (the angle stays the one it was measured at: looking at the monitor from the side must not change it)
        marker.SetPositionAndRotation(t.TransformPoint(new Vector3(PickLocal.x, PickLocal.y, -0.0004f)), t.rotation);
    }
}
