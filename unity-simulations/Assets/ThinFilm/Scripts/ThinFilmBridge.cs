using System;
using System.Runtime.InteropServices;
using UnityEngine;


// A complete page state for the simulation (thin_films_plan.md §6). Fields missing in the page's JSON keep the defaults
// below, so a preset never depends on what ran before. The field names are the JSON keys.
[Serializable]
public class ThinFilmPreset {
    public string tab = "soap";                                                 // "soap" | "newton" | "wedge"
    public string light = "white";                                              // "white" | "sodium" | "filter"
    public float wavelength = 550f;                                             // nm, the filter's
    public float[] screws = { 0f, 0f, 0f };                                     // turns, 0 … 1 (A, B, C)
    public string gap = "air";                                                  // "air" | "water"
    public string spacer = "hair";                                              // "hair" | "paper"
    public float spacerUm = 70f;
    public bool burstSlowMotion = true;
    public float filmAge = 0f;                                                  // s: the soap film starts this old (0: just dipped)
    public float timeScale = 1f;                                                // Tempo, 1 = real time
    public bool paused = false;
    public ThinFilmHelperFlags show = new ThinFilmHelperFlags();
}


[Serializable]
public class ThinFilmReadyMessage {
    public string source = "thinfilm";
    public string type = "ready";
}


[Serializable]
public class ThinFilmBurstReport {
    public bool valid;                                                          // false: no burst (yet)
    public float atS;                                                           // the film's age when it burst
    public float progress;                                                      // 0 … 1 while the hole runs, 1 when gone
    public float slowdown;                                                      // how much slower it is shown (1: not)
}


[Serializable]
public class ThinFilmFilmReport {
    public float ageS;
    public string stage;                                                        // "film" | "bursting" | "burst" | "dipping" | "piercing"
    public float topNm, bottomNm;                                               // along the middle, below the Plateau border
    public float blackFraction;
    public float blackDepthMm;
    public ThinFilmBurstReport burst = new ThinFilmBurstReport();
}


[Serializable]
public class ThinFilmNewtonReport {
    public float forceN;                                                        // the screws' springs together
    public bool contact;
    public float contactRadiusMm;
    public float centreGapNm;                                                   // at the point of closest approach
    public float approachNm;                                                    // Hertz's flattening
    public float contactOffsetMm;                                               // the centre's distance from the frame's
    public float firstRingMm;                                                   // the first dark ring in sodium light (thin-gap limit)
}


[Serializable]
public class ThinFilmWedgeReport {
    public float spacerUm;
    public float spacingMm;                                                     // the fringe spacing in the light (589 nm in white light)
    public float spacingWavelength;                                             // nm, which λ the spacing is for
    public float fringes;                                                       // along the slide's length
}


[Serializable]
public class ThinFilmPickReport {
    public bool valid;
    public float thicknessNm;
    public float order;                                                         // 2 n d / 589 nm
    public float x, y;                                                          // mm in the film's frame
    public float cosAngle;
}


// ~10 Hz in real time, also while paused.
[Serializable]
public class ThinFilmStateMessage {
    public string source = "thinfilm";
    public string type = "state";
    public int run;
    public float time;                                                          // s of real time since the start
    public string tab;
    public string light;
    public float wavelength;
    public string gap;
    public ThinFilmFilmReport film = new ThinFilmFilmReport();
    public ThinFilmNewtonReport newton = new ThinFilmNewtonReport();
    public ThinFilmWedgeReport wedge = new ThinFilmWedgeReport();
    public ThinFilmPickReport picked = new ThinFilmPickReport();
    public bool burstSlowMotion;
    public float timeScale, actualTimeScale;
    public bool lagging, paused;
}


// The page ↔ simulation contract (design_notes.md, section 5). The page holds the Unity canvas itself and calls
//   unityInstance.SendMessage("WebBridge", method, value)
// with a number or a string, so switches come as 0/1 and structured data as a JSON string. Back to the page goes JSON
// through SimBridge.jslib → window.onSimMessage(message). Modelled on CloudBridge. No other component on WebBridge may
// have a method named like a command (SendMessage reaches them all).
public class ThinFilmBridge : MonoBehaviour {
    [SerializeField] private ThinFilmController controller;
    [SerializeField] private ThinFilmHelpers helpers;
    [SerializeField] private ThinFilmViews views;
    [SerializeField] private SimulationTime simTime;
    [SerializeField] private Camera cam;
    [SerializeField] private float stateInterval = 0.1f;                        // s of real time

    [Header("Editor test")]
    [SerializeField, TextArea(3, 8)] private string testPreset =
        "{\"tab\":\"soap\",\"timeScale\":5,\"show\":{\"thickness\":true,\"spectrum\":true,\"rays\":true}}";
    [SerializeField, TextArea(3, 8)] private string lastMessage;

    private readonly ThinFilmStateMessage state = new ThinFilmStateMessage();
    private float sinceState;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void SimPostToPage(string json);                     // Assets/Shared/Plugins/SimBridge.jslib
#endif


    // ---- called from JavaScript via SendMessage ----

    public void ApplyPreset(string json) {
        var preset = new ThinFilmPreset();
        if (!TryOverwrite(json, preset)) return;
        float[] s = preset.screws ?? new float[3];
        controller.Configure(preset.tab, ParseLight(preset.light), preset.wavelength, preset.gap == "water",
                             s.Length > 0 ? s[0] : 0, s.Length > 1 ? s[1] : 0, s.Length > 2 ? s[2] : 0,
                             preset.spacer == "paper", preset.spacerUm, preset.burstSlowMotion, preset.filmAge);
        controller.SetTimeFactor(preset.timeScale);
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(preset.show), helpers.Show);
        simTime.SetUnityPaused(preset.paused);
        views.Show("start");
        sinceState = stateInterval;
    }

    // partial: {"spectrum":true} changes only the spectrum
    public void SetHelpers(string json) => TryOverwrite(json, helpers.Show);

    public void SetLight(string kind) => controller.SetLight(ParseLight(kind));
    public void SetWavelength(float nm) => controller.SetWavelength(nm);
    public void SetGap(string kind) => controller.SetGap(kind == "water");
    public void SetBurstSlowMotion(float on) => controller.SetBurstSlowMotion(on > 0.5f);
    public void SetTimeScale(float factor) => controller.SetTimeFactor(factor);
    public void SetPaused(float on) => simTime.SetUnityPaused(on > 0.5f);
    public void SetView(string name) => views.Show(name);                       // "start" | "close" | "monitor"
    public void Restart() => controller.Restart();                              // Neustart: a new film; the screws loose
    public void NewFilm() => controller.NewFilm();                              // Neue Haut
    public void Pierce() => controller.Pierce();                                // Anstechen

    // {"a":0.2,"b":0.2,"c":0.5} or [0.2,0.2,0.5] as {"screws":[…]}; missing screws keep their turns
    public void SetScrews(string json) {
        var s = new ScrewTurns { a = (float)controller.Glass.Turns[0], b = (float)controller.Glass.Turns[1], c = (float)controller.Glass.Turns[2] };
        if (!TryOverwrite(json, s)) return;
        if (s.screws != null && s.screws.Length == 3) { s.a = s.screws[0]; s.b = s.screws[1]; s.c = s.screws[2]; }
        controller.SetScrews(s.a, s.b, s.c);
    }

    // {"spacer":"hair","spacerUm":70}
    public void SetSpacer(string json) {
        var s = new SpacerSetting { spacer = controller.PaperSpacer ? "paper" : "hair", spacerUm = controller.SpacerUm };
        if (TryOverwrite(json, s)) controller.SetSpacer(s.spacer == "paper", s.spacerUm);
    }

    // a double-click: {"x":…,"y":…} from the canvas' bottom left (0…1); the monitor if it points there, else it
    // measures the film there (or clears)
    public void PickAt(string json) {
        var at = new PointAt();
        if (!TryOverwrite(json, at)) return;
        if (views.MonitorAt(at.x, at.y)) views.Show(views.Current == "monitor" ? "start" : "monitor");
        else controller.PickAt(cam, at.x, at.y);
        sinceState = stateInterval;                                             // answer at once
    }

    // a test hook for screenshots (any camera pose, offset from the station's centre); the page doesn't use it
    public void SetCamera(string json) {
        var pose = new CameraPose();
        if (TryOverwrite(json, pose)) views.Pose(pose.yaw, pose.pitch, pose.distance, new Vector3(pose.x, pose.y, pose.z));
    }

    // a test hook: the film's age (s), to look at any moment of the drainage at once
    public void SetFilmAge(float seconds) => controller.SetAgeForTest(seconds);

    [Serializable] private class PointAt { public float x = 0.5f, y = 0.5f; }
    [Serializable] private class CameraPose { public float yaw = 0f, pitch = 8f, distance = 0.45f, x, y, z; }
    [Serializable] private class ScrewTurns { public float a, b, c; public float[] screws; }
    [Serializable] private class SpacerSetting { public string spacer = "hair"; public float spacerUm = 70f; }

    private static LightKind ParseLight(string kind) => kind == "sodium" ? LightKind.Sodium : kind == "filter" ? LightKind.Filter : LightKind.White;
    private static string LightName(LightKind kind) => kind == LightKind.Sodium ? "sodium" : kind == LightKind.Filter ? "filter" : "white";


    [ContextMenu("Apply test preset")]
    private void ApplyTestPreset() => ApplyPreset(testPreset);


    void Start() {
        simTime.SetUnityTimeScale(1f);                                          // the Tempo is the controller's own
#if UNITY_WEBGL && !UNITY_EDITOR
        WebGLInput.captureAllKeyboardInput = false;                             // design notes §9: the page's own keys stay the page's
#endif
        Post(JsonUtility.ToJson(new ThinFilmReadyMessage()));
    }


    // after the controller's Update, so the state is this frame's; real time, so the page also hears while paused
    void LateUpdate() {
        sinceState += Time.unscaledDeltaTime;
        if (sinceState < stateInterval) return;
        sinceState = 0f;

        state.run = controller.Run;
        state.time = Time.realtimeSinceStartup;
        state.tab = controller.Tab;
        state.light = LightName(controller.LightSource);
        state.wavelength = controller.FilterNm;
        state.gap = controller.Water ? "water" : "air";

        ThinFilmFilmReport f = state.film;
        f.ageS = (float)controller.Age;
        f.stage = controller.FilmStage.ToString().ToLowerInvariant();
        bool shown = controller.FilmShown && controller.FilmStage != ThinFilmController.Stage.Bursting;
        double top = Drainage.Thickness(Drainage.RimWidth, controller.Age), bottom = Drainage.Thickness(2 * Drainage.Radius - Drainage.RimWidth, controller.Age);
        f.topNm = shown ? (float)top : -1;
        f.bottomNm = shown ? (float)bottom : -1;
        f.blackFraction = shown ? (float)Drainage.BlackFraction(controller.Age) : 0;
        f.blackDepthMm = shown ? (float)(1000 * Drainage.BlackDepth(controller.Age)) : 0;
        bool burstKnown = controller.FilmStage == ThinFilmController.Stage.Bursting || controller.FilmStage == ThinFilmController.Stage.Burst;
        f.burst.valid = burstKnown;
        f.burst.atS = burstKnown ? (float)controller.BurstAt : 0;
        f.burst.progress = (float)controller.BurstProgress;
        f.burst.slowdown = controller.BurstSlowMotion ? ThinFilmController.BurstSlowdown / controller.TimeFactor : 1;

        NewtonGlass g = controller.Glass;
        ThinFilmNewtonReport n = state.newton;
        n.forceN = (float)g.Force;
        n.contact = g.InContact;
        n.contactRadiusMm = (float)(1000 * g.ContactRadius);
        n.centreGapNm = (float)g.CentreGap;
        n.approachNm = (float)(1e9 * g.Approach);
        (double cx, double cy) = g.Contact;
        n.contactOffsetMm = (float)(1000 * Math.Sqrt(cx * cx + cy * cy));
        double layerN = controller.Water ? ThinFilmMedia.Water(589) : 1;
        n.firstRingMm = (float)(1000 * NewtonGlass.DarkRingRadius(1, 589, layerN));

        ThinFilmWedgeReport w = state.wedge;
        double nm = controller.LightSource == LightKind.Filter ? controller.FilterNm : 589;
        w.spacerUm = controller.SpacerUm;
        w.spacingWavelength = (float)nm;
        w.spacingMm = (float)(1000 * Wedge.Spacing(nm, controller.SpacerUm, layerN));
        w.fringes = (float)(Wedge.SlideLength / Wedge.Spacing(nm, controller.SpacerUm, layerN));

        ThinFilmPickReport p = state.picked;
        p.valid = controller.HasPick && controller.ThicknessAt(controller.PickLocal, out double d);
        if (p.valid) {
            controller.ThicknessAt(controller.PickLocal, out d);
            p.thicknessNm = (float)d;
            p.order = (float)controller.Order(d);
            p.x = 1000 * controller.PickLocal.x;
            p.y = 1000 * controller.PickLocal.y;
            p.cosAngle = controller.PickCos;
        }

        state.burstSlowMotion = controller.BurstSlowMotion;
        state.timeScale = controller.TimeFactor;
        state.actualTimeScale = controller.TimeFactor;
        state.lagging = false;
        state.paused = simTime.Paused;
        Post(JsonUtility.ToJson(state));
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
            Debug.LogWarning($"ThinFilmBridge: ignored malformed JSON ({e.Message}): {json}");
            return false;
        }
    }
}
