using System;
using System.Runtime.InteropServices;
using UnityEngine;


// A complete page state. Fields missing in the page's JSON keep the defaults below, so a preset never depends on what
// ran before. The field names are the JSON keys; lengths in metres, the energy in keV.
[Serializable]
public class GinixPreset {
    public string tab = "both";                                                 // "lattice" | "object" | "both" | "carpet"
    public double energyKeV = 8;
    public string source = "kb";                                                // "kb" | "waveguide"
    public double sourceFwhmNm = 0;                                             // 0: the source's default (300 / 20 nm)
    public double detectorZ = GinixSetup.RealDetectorZ;
    public GinixLatticeSettings lattice = new GinixLatticeSettings();
    public GinixObjectSettings @object = new GinixObjectSettings();
    public GinixCarpetSettings carpet = new GinixCarpetSettings();
    public string objectMonitor = "intensity";                                  // "intensity" | "phase"
    public GinixBenchSettings bench = new GinixBenchSettings();
    public GinixHelperFlags show = new GinixHelperFlags();
}


// the bench ("Vom Schatten zum Hologramm"): the Fresnel number, the object's kind and strength
[Serializable]
public class GinixBenchSettings {
    public double fresnel = GinixFresnel.MaxFresnel;                            // per pixel
    public string kind = "absorbing";                                           // "absorbing" | "phase"
    public double strength = 0.6;                                               // the absorbed share (0–1), or the phase (rad)
}


[Serializable]
public class GinixBenchState {
    public double fresnel;
    public string regime;                                                       // "contact" | "edges" | "holographic" | "farField"
    public string kind;
    public double strength;
    public bool driving;
    public double windowWidth;                                                  // in widths of the object
}


[Serializable]
public class GinixReadyMessage {
    public string source = "ginix";
    public string type = "ready";
}


[Serializable]
public class GinixPairState {
    public bool valid;
    public double M, zEff, fresnelPixel, fresnelFeature, zEffOverTalbot;
}


// On every finished computation (and at most twice a second while one runs), not at 10 Hz: nothing moves in time.
[Serializable]
public class GinixStateMessage {
    public string source = "ginix";
    public string type = "state";
    public int run;
    public string tab;
    public double energyKeV, wavelength;                                        // keV, m
    public string xraySource = "kb";                                            // "kb" | "waveguide" ("source" is the message's sender)
    public double sourceFwhm;                                                   // m
    public bool latticeOn, objectOn;
    public double zL, zO, zD;
    public GinixPairState latticeToObject = new GinixPairState(), latticeToDetector = new GinixPairState(), objectToDetector = new GinixPairState();
    public double talbot, latticePhase, latticeAbsorption, objectPhase, objectAbsorption;
    public double objectDelta, objectBeta;                                      // the object's at the energy (or the custom ones)
    public double pixelAtObject, fieldOfView, sourceBlurAtObject, finestFringe;
    public double visibilityObject = -1, visibilityDetector = -1;               // the lattice's (−1: none)
    public string carpetMode;
    public double carpetFrom, carpetTo;
    public double[] carpetOrders = new double[0];
    public bool computing, preview;
    public double computeMs;
    public bool customImage;                                                    // an uploaded picture is there
    public GinixBenchState bench = new GinixBenchState();
}


// The page ↔ simulation contract (design_notes.md, section 5). The page holds the Unity canvas itself and calls
//   unityInstance.SendMessage("WebBridge", method, value)
// with a number or a string, so switches come as 0/1 and structured data as a JSON string. Back to the page goes JSON
// through SimBridge.jslib → window.onSimMessage(message) (Assets/Shared/Plugins). No component on WebBridge may have a
// method named like a command (design notes §9): GinixViews' and GinixController's methods are named otherwise.
public class GinixBridge : MonoBehaviour {
    [SerializeField] private GinixController controller;
    [SerializeField] private GinixHelpers helpers;
    [SerializeField] private GinixViews views;
    [SerializeField] private GinixApparatus apparatus;
    [SerializeField] private GinixBench bench;

    [Header("Editor test")]
    [SerializeField, TextArea(3, 8)] private string testPreset = "{\"tab\":\"both\",\"show\":{\"cone\":true,\"labels\":true}}";
    [SerializeField, TextArea(3, 8)] private string lastMessage;

    private readonly GinixStateMessage state = new GinixStateMessage();
    private string lastPreset = "{}";
    private int postedResults = -1;
    private float sincePost;
    private bool wasComputing;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void SimPostToPage(string json);                     // Assets/Shared/Plugins/SimBridge.jslib
#endif


    // ---- called from JavaScript via SendMessage ----

    public void ApplyPreset(string json) {
        var p = new GinixPreset();
        if (!TryOverwrite(json, p)) return;
        lastPreset = json;
        GinixTab before = controller.Tab;
        GinixTab tab = ParseTab(p.tab);
        bench.SetDrive(false);
        bench.SetObject(p.bench.kind == "phase" ? GinixBench.Kind.Phase : GinixBench.Kind.Absorbing, p.bench.strength);
        bench.SetFresnel(p.bench.fresnel);
        bench.SnapDetector();
        Copy(p.lattice, controller.Lattice);
        Copy(p.@object, controller.Object);
        Copy(p.carpet, controller.Carpet);
        controller.SetSource(p.source == "waveguide", p.sourceFwhmNm * 1e-9);
        controller.SetDetectorZ(p.detectorZ);
        controller.SetEnergy(p.energyKeV);
        controller.SetObjectMonitor(p.objectMonitor);
        controller.SetTab(tab);
        controller.SettingsChanged();
        controller.NotifyImageChoice();
        controller.NewRun();
        if (controller.Run == 1) apparatus.Snap();                              // the page's first preset: no glide from the defaults
        Copy(p.show, helpers.Show);
        if (before != tab || views.Current == "start") views.Show("start");
    }

    // partial: {"cone":true} changes only the cone
    public void SetHelpers(string json) => TryOverwrite(json, helpers.Show);

    public void SetEnergy(float keV) => controller.SetEnergy(keV);
    public void SetSource(string name) => controller.SetSource(name == "waveguide");
    public void SetDetectorZ(float metres) => controller.SetDetectorZ(metres);

    public void SetLattice(string json) {
        if (TryOverwrite(json, controller.Lattice)) controller.SettingsChanged(ScannedOnly(json, "lattice"));
    }

    public void SetObject(string json) {
        string image = controller.Object.image;
        if (!TryOverwrite(json, controller.Object)) return;
        if (controller.Object.image != image) controller.NotifyImageChoice();
        controller.SettingsChanged(ScannedOnly(json, "object"));
    }

    public void SetCarpet(string json) {
        if (TryOverwrite(json, controller.Carpet)) controller.SettingsChanged();
    }

    // the viewer's own picture: {"size":512,"data":"<base64 of size² grey bytes, row 0 at the top>"}
    public void SetObjectImage(string json) {
        var upload = new Upload();
        if (!TryOverwrite(json, upload) || upload.size < 16 || upload.size > 1024 || string.IsNullOrEmpty(upload.data)) return;
        try {
            byte[] grey = Convert.FromBase64String(upload.data);
            if (grey.Length != upload.size * upload.size) return;
            controller.SetCustomImage(new GinixImage(upload.size, grey).ToPowerOfTwo());
        } catch (FormatException) {
            Debug.LogWarning("GinixBridge: the uploaded picture is not base64");
        }
    }

    public void SetObjectMonitor(string mode) => controller.SetObjectMonitor(mode);
    public void SetDragging(float on) {
        controller.SetDragging(on > 0.5f);
        bench.Dragging = on > 0.5f;
    }

    // the bench
    public void SetFresnel(float f) => bench.SetFresnel(f);
    public void SetDrive(float on) => bench.SetDrive(on > 0.5f);                // Fahren / Anhalten

    // {"kind":"phase","strength":3.14}, partial
    public void SetBenchObject(string json) {
        var s = new GinixBenchSettings {
            kind = bench.ObjectKind == GinixBench.Kind.Phase ? "phase" : "absorbing", strength = bench.Strength,
        };
        if (TryOverwrite(json, s)) bench.SetObject(s.kind == "phase" ? GinixBench.Kind.Phase : GinixBench.Kind.Absorbing, s.strength);
    }
    public void SetView(string name) => views.Show(name);                       // "start" | "sample" | "monitors" | "detector"

    // a double-click: the canvas point, 0…1 from the bottom left
    public void SetViewAt(string json) {
        var at = new ViewAt();
        if (TryOverwrite(json, at)) views.ShowAt(at.x, at.y, at.detail);
    }

    // a test hook for screenshots (any camera pose, offset from the view target at the focus); the page doesn't use it
    public void SetCamera(string json) {
        var pose = new CameraPose();
        if (TryOverwrite(json, pose)) views.Pose(pose.yaw, pose.pitch, pose.distance, new Vector3(pose.x, pose.y, pose.z));
    }

    public void Restart() {
        ApplyPreset(lastPreset);
        views.Show("start");
    }

    [Serializable] private class Upload { public int size; public string data; }
    [Serializable] private class ViewAt { public float x = 0.5f, y = 0.5f; public string detail = "sample"; }
    [Serializable] private class CameraPose { public float yaw = 50f, pitch = 15f, distance = 2f, x, y, z; }

    // only the scanned element's position changed (the carpet tab moves its marker, the carpet stays)
    private bool ScannedOnly(string json, string element) {
        if (controller.Tab != GinixTab.Carpet) return false;
        bool scanned = (controller.Carpet.mode == "lattice") == (element == "lattice");
        string trimmed = json.Replace(" ", "");
        return scanned && trimmed.StartsWith("{\"z\":") && trimmed.IndexOf(',') < 0;
    }

    private static void Copy(object from, object to) => JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(from), to);

    private static GinixTab ParseTab(string name) => name switch {
        "lattice" => GinixTab.Lattice,
        "object" => GinixTab.Object,
        "carpet" => GinixTab.Carpet,
        "fresnel" => GinixTab.Fresnel,
        _ => GinixTab.Both,
    };

    private static string TabName(GinixTab t) => t switch {
        GinixTab.Lattice => "lattice",
        GinixTab.Object => "object",
        GinixTab.Carpet => "carpet",
        GinixTab.Fresnel => "fresnel",
        _ => "both",
    };


    [ContextMenu("Apply test preset")]
    private void ApplyTestPreset() => ApplyPreset(testPreset);


    void Start() {
#if UNITY_WEBGL && !UNITY_EDITOR
        // Unity's player takes every key on the page by default, so the panel's number fields got no input (Carlo,
        // 2026-12-11); now it hears keys only while the canvas has the focus
        WebGLInput.captureAllKeyboardInput = false;
#endif
        Post(JsonUtility.ToJson(new GinixReadyMessage()));
    }

    private int postedBench = -1;
    private bool wasDriving;

    // after a computation finished, or twice a second while one runs (the page's "rechnet …"); on the bench after every
    // new picture, at most ten times a second
    void LateUpdate() {
        sincePost += Time.unscaledDeltaTime;
        if (controller.Tab == GinixTab.Fresnel) {
            bool fresh = bench.Results != postedBench || bench.Driving != wasDriving;
            if (!fresh || (sincePost < 0.1f && bench.Driving == wasDriving)) return;
            postedBench = bench.Results;
            wasDriving = bench.Driving;
            sincePost = 0f;
            state.run = controller.Run;
            state.tab = "fresnel";
            state.computing = false;
            state.preview = bench.Preview;
            state.computeMs = bench.ComputeMs;
            state.customImage = controller.Custom != null;
            BenchState();
            Post(JsonUtility.ToJson(state));
            return;
        }
        bool computing = controller.Computing;
        bool due = controller.Results != postedResults || (computing != wasComputing && sincePost > 0.5f);
        if (!due || controller.Shown == null) return;
        postedResults = controller.Results;
        wasComputing = computing;
        sincePost = 0f;

        GinixSetup s = controller.Shown;
        GinixGeometry g = controller.Geometry;
        state.run = controller.Run;
        state.tab = TabName(controller.Tab);
        state.energyKeV = s.EnergyKeV;
        state.wavelength = s.Wavelength;
        state.xraySource = s.Waveguide ? "waveguide" : "kb";
        state.sourceFwhm = s.SourceFwhm;
        state.latticeOn = s.LatticeOn;
        state.objectOn = s.ObjectActive;
        state.zL = s.LatticeZ;
        state.zO = s.ObjectZ;
        state.zD = s.DetectorZ;
        Pair(g.LatticeToObject, state.latticeToObject);
        Pair(g.LatticeToDetector, state.latticeToDetector);
        Pair(g.ObjectToDetector, state.objectToDetector);
        state.talbot = g.Talbot;
        state.latticePhase = g.LatticePhase;
        state.latticeAbsorption = g.LatticeAbsorption;
        state.objectPhase = g.ObjectPhase;
        state.objectAbsorption = g.ObjectAbsorption;
        (state.objectDelta, state.objectBeta) = s.ObjectIndex;
        state.pixelAtObject = g.PixelAtObject;
        state.fieldOfView = g.FieldOfViewObject;
        state.sourceBlurAtObject = g.SourceBlurObjectAtObject;
        state.finestFringe = g.FinestFringe;
        GinixHologramResult h = controller.Tab != GinixTab.Carpet ? controller.Hologram : null;
        state.visibilityObject = h != null ? h.VisibilityObject : -1;
        state.visibilityDetector = h != null ? h.VisibilityDetector : -1;
        GinixCarpetResult c = controller.Tab == GinixTab.Carpet ? controller.CarpetResult : null;
        state.carpetMode = c != null ? c.Mode : "";
        state.carpetFrom = c != null ? c.From : 0;
        state.carpetTo = c != null ? c.To : 0;
        state.carpetOrders = c != null ? c.OrderPositions : new double[0];
        state.computing = computing;
        state.preview = controller.Preview;
        state.computeMs = controller.ComputeMs;
        state.customImage = controller.Custom != null;
        BenchState();
        Post(JsonUtility.ToJson(state));
    }

    private void BenchState() {
        GinixBenchState b = state.bench;
        b.fresnel = bench.Fresnel;
        b.regime = GinixFresnel.Regime(bench.Fresnel);
        b.kind = bench.ObjectKind == GinixBench.Kind.Phase ? "phase" : "absorbing";
        b.strength = bench.Strength;
        b.driving = bench.Driving;
        b.windowWidth = GinixFresnel.WindowWidth(bench.Fresnel);
    }

    private static void Pair(GinixGeometry.Pair p, GinixPairState to) {
        to.valid = p.Valid;
        to.M = p.Magnification;
        to.zEff = p.EffectiveDistance;
        to.fresnelPixel = p.FresnelPixel;
        to.fresnelFeature = p.FresnelFeature;
        to.zEffOverTalbot = p.OverTalbot;
    }

    private void Post(string json) {
        lastMessage = json;
#if UNITY_WEBGL && !UNITY_EDITOR
        SimPostToPage(json);
#endif
    }

    private static bool TryOverwrite(string json, object target) {
        try {
            JsonUtility.FromJsonOverwrite(json, target);
            return true;
        } catch (ArgumentException e) {
            Debug.LogWarning($"GinixBridge: ignored malformed JSON ({e.Message}): {json}");
            return false;
        }
    }
}
