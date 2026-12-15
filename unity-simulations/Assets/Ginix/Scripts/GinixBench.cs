using System;
using System.Diagnostics;
using TMPro;
using UnityEngine;


// "Vom Schatten zum Hologramm" (ginix_plan.md §10): the small bench of its own — a plane wave from the dark, the
// artificial tiger on a holder (dark when absorbing, glass-clear when a phase object), a detector on a rail whose face
// shows the picture, one monitor with the picture and a profile across its middle. Only the Fresnel number F = w²/(λz)
// matters; the detector's place on the rail follows log F (a picture of the distance, not to scale). The object's
// spectrum is computed once per object, every F one inverse FFT: on 512² while the slider moves or the detector drives,
// on 1024² when it rests. "Fahren" drives it from where it is towards the far field.
public class GinixBench : MonoBehaviour {
    public const int TextureSize = 512, PlotWidth = 512, PlotHeight = 192;

    [SerializeField] private GinixController controller;
    [SerializeField] private Transform detectorCarriage;                        // along x
    [SerializeField] private float railStart = 0.115f, railEnd = 1.38f;         // its x at contact and at the far end
    [SerializeField] private Renderer detectorFace, monitorImage, plot;
    [SerializeField] private TextMeshPro caption;
    [SerializeField] private Renderer picture;                                  // the tiger on its holder
    [SerializeField] private float decadesPerSecond = 0.55f;                    // Fahren

    public enum Kind { Absorbing, Phase }

    public double Fresnel { get; private set; } = GinixFresnel.MaxFresnel;
    public Kind ObjectKind { get; private set; } = Kind.Absorbing;
    public double Strength { get; private set; } = 0.6;                         // absorbed share, or the phase (rad)
    public bool Driving { get; private set; }
    public bool Dragging { get; set; }
    public double ComputeMs { get; private set; }
    public bool Preview { get; private set; }
    public int Results { get; private set; }

    private readonly GinixFresnel coarse = new GinixFresnel(512), fine = new GinixFresnel(1024);
    private bool coarseReady, fineReady, pictureDirty = true, fullPending;
    private int imageVersion = -1;
    private bool invert;
    private float carriageX, carriageVel;
    private Texture2D image, plotTexture;
    private readonly byte[] buffer = new byte[TextureSize * TextureSize];
    private readonly byte[] plotBuffer = new byte[PlotWidth * PlotHeight];
    private float[] window;
    private int windowSize;
    private readonly Stopwatch watch = new Stopwatch();
    private Material pictureMaterial;

    void Awake() {
        image = new Texture2D(TextureSize, TextureSize, TextureFormat.R8, true) { name = "BenchPicture", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
        plotTexture = new Texture2D(PlotWidth, PlotHeight, TextureFormat.R8, false) { name = "BenchProfile", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        detectorFace.material.SetTexture("_MainTex", image);
        monitorImage.material.SetTexture("_MainTex", image);
        plot.material.SetTexture("_MainTex", plotTexture);
        pictureMaterial = picture.material;
        carriageX = CarriageX(Fresnel);
    }

    // ---- settings (the bridge) ----

    public void SetFresnel(double f) {
        Fresnel = Clamp(GinixFresnel.FromFloat(f));
        pictureDirty = true;
    }

    public void SetObject(Kind kind, double strength) {
        ObjectKind = kind;
        Strength = kind == Kind.Phase ? Math.Max(0, Math.Min(2 * Math.PI, strength)) : Math.Max(0, Math.Min(1, strength));
        coarseReady = fineReady = false;
        pictureDirty = true;
    }

    public void SetDrive(bool on) {
        Driving = on && Fresnel > GinixFresnel.MinFresnel * 1.001;
        if (!Driving) fullPending = true;
    }

    public void SnapDetector() => carriageX = CarriageX(Fresnel);

    private static double Clamp(double f) => Math.Max(GinixFresnel.MinFresnel, Math.Min(GinixFresnel.MaxFresnel, f));

    public static string RegimeName(double f) => GinixFresnel.Regime(f) switch {
        "contact" => "Kontakt",
        "edges" => "Direktkontrast",
        "holographic" => "holographisch",
        _ => "Fernfeld",
    };

    // log F along the rail: contact at its start, the far field at its end
    private float CarriageX(double f) {
        double t = (Math.Log10(GinixFresnel.MaxFresnel) - Math.Log10(Clamp(f))) /
                   (Math.Log10(GinixFresnel.MaxFresnel) - Math.Log10(GinixFresnel.MinFresnel));
        return Mathf.Lerp(railStart, railEnd, (float)t);
    }


    // ---- the computation ----

    void Update() {
        if (controller.Tab != GinixTab.Fresnel) return;
        if (controller.ImageVersion != imageVersion || controller.Object.invert != invert) {
            imageVersion = controller.ImageVersion;
            invert = controller.Object.invert;
            coarseReady = fineReady = false;
            pictureDirty = true;
        }
        if (Driving) {
            double logF = Math.Log10(Fresnel) - decadesPerSecond * Time.unscaledDeltaTime;
            Fresnel = Clamp(Math.Pow(10, logF));
            pictureDirty = true;
            if (Fresnel <= GinixFresnel.MinFresnel * 1.0001) SetDrive(false);
        }
        bool busy = Driving || Dragging;
        if (pictureDirty) {
            pictureDirty = false;
            Compute(busy ? coarse : fine, busy);
            fullPending = busy;
        } else if (fullPending && !busy) {
            fullPending = false;
            Compute(fine, false);
        }
        carriageX = Mathf.SmoothDamp(carriageX, CarriageX(Fresnel), ref carriageVel, 0.12f, Mathf.Infinity, Time.unscaledDeltaTime);
        Vector3 p = detectorCarriage.localPosition;
        p.x = carriageX;
        detectorCarriage.localPosition = p;
        UpdatePictureLook();
    }

    private void Compute(GinixFresnel f, bool preview) {
        watch.Restart();
        bool ready = f == coarse ? coarseReady : fineReady;
        if (!ready) {
            f.Prepare(controller.Image, ObjectKind == Kind.Phase ? GinixFresnel.Kind.Phase : GinixFresnel.Kind.Absorbing, Strength, invert);
            if (f == coarse) coarseReady = true; else fineReady = true;
        }
        if (window == null || windowSize != f.Window) {
            windowSize = f.Window;
            window = new float[windowSize * windowSize];
        }
        f.Propagate(Fresnel, window);
        ComputeMs = watch.Elapsed.TotalMilliseconds;
        Preview = preview;
        Show();
        Results++;
    }

    // the picture with the contrast a detector's viewer sets (0.5 / 99.5 % percentiles), at least 0.1 wide about the
    // middle, so an invisible phase object stays an even grey instead of its noise being stretched; the profile below
    private void Show() {
        int n = windowSize;
        float lo = Percentile(window, 0.5f), hi = Percentile(window, 99.5f);
        if (hi - lo < 0.1f) {
            float m = 0.5f * (lo + hi);
            lo = m - 0.05f;
            hi = m + 0.05f;
        }
        float scale = 1f / (hi - lo);
        for (int y = 0; y < TextureSize; y++) {
            int j = (TextureSize - 1 - y) * n / TextureSize;
            for (int x = 0; x < TextureSize; x++) {
                float v = (window[j * n + x * n / TextureSize] - lo) * scale;
                buffer[y * TextureSize + x] = (byte)(255 * Mathf.Clamp01(v));
            }
        }
        // ticks at the profile's row, left and right
        int row = TextureSize / 2;
        for (int x = 0; x < 14; x++) {
            for (int dy = -1; dy <= 1; dy++) {
                buffer[(row + dy) * TextureSize + x] = 255;
                buffer[(row + dy) * TextureSize + TextureSize - 1 - x] = 255;
            }
        }
        image.SetPixelData(buffer, 0);
        image.Apply(true);
        DrawProfile(lo, hi);
        Caption();
    }

    private static float Percentile(float[] data, float p) {
        int step = Math.Max(1, data.Length / 32768);
        var sample = new float[(data.Length + step - 1) / step];
        int count = 0;
        for (int i = 0; i < data.Length; i += step) sample[count++] = data[i];
        Array.Sort(sample, 0, count);
        return sample[(int)(p / 100 * (count - 1))];
    }

    // the middle row on the picture's grey scale (its black at the bottom, its white at the top); the plane wave's
    // intensity 1 as a dashed line
    private void DrawProfile(float lo, float hi) {
        Array.Clear(plotBuffer, 0, plotBuffer.Length);
        int n = windowSize, row = n / 2;
        float span = hi - lo;
        lo -= 0.08f * span;
        hi += 0.08f * span;
        int one = 4 + Mathf.RoundToInt((1 - lo) / (hi - lo) * (PlotHeight - 8));
        for (int x = 0; x < PlotWidth; x += 8) for (int k = 0; k < 4 && x + k < PlotWidth; k++) Set(x + k, one, 90);
        int last = -1;
        for (int x = 0; x < PlotWidth; x++) {
            float v = window[row * n + x * n / PlotWidth];
            int y = 4 + Mathf.RoundToInt(Mathf.Clamp01((v - lo) / (hi - lo)) * (PlotHeight - 8));
            int y0 = last < 0 ? y : last;
            for (int yy = Mathf.Min(y, y0); yy <= Mathf.Max(y, y0); yy++) { Set(x, yy, 235); Set(x, yy + 1, 235); }
            last = y;
        }
        plotTexture.SetPixelData(plotBuffer, 0);
        plotTexture.Apply(false);
    }

    private void Set(int x, int y, byte v) {
        if (x < 0 || y < 0 || x >= PlotWidth || y >= PlotHeight) return;
        plotBuffer[y * PlotWidth + x] = v;
    }

    private void Caption() {
        string grey = "<color=#8D8F93>";
        string strength = ObjectKind == Kind.Phase
            ? "Phasenobjekt, " + GinixFormat.Num(Strength / Math.PI, 2) + " π"
            : "absorbierend, " + GinixFormat.Num(100 * Strength, 0) + " %";
        caption.text = "<color=#D1D3D8><b>DETEKTOR</b></color>\n" + grey +
            "F = " + GinixFormat.Number(Fresnel) + " pro Pixel\n" + RegimeName(Fresnel) + "\n" + strength +
            "\nFenster: " + GinixFormat.Num(GinixFresnel.WindowWidth(Fresnel), 1) + " Objektbreiten" +
            "\n\nunten: Profil durch die Mitte\n- - - Intensität ohne Objekt\n      (leerer Strahl)" + (Preview ? "\nVorschau" : "") + "</color>";
    }

    // the tiger on its holder: dark when absorbing, a faint glass when a phase object
    private void UpdatePictureLook() {
        Color c = ObjectKind == Kind.Absorbing
            ? new Color(0.13f, 0.13f, 0.14f, 0.25f + 0.75f * (float)Strength)
            : new Color(0.75f, 0.77f, 0.8f, 0.08f + 0.2f * (float)(Strength / (2 * Math.PI)));
        pictureMaterial.SetColor("_BaseColor", c);
    }
}
