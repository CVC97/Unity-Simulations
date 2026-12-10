using System;
using System.Runtime.InteropServices;
using UnityEngine;


// A complete page state for the simulation. Fields missing in the page's JSON keep the defaults below, so a preset
// never depends on what ran before. The field names are the JSON keys.
[Serializable]
public class CradlePreset {
    public int balls = 5;                                                       // Kugeln im Gestell (2–7)
    public int liftLeft = 1, liftRight = 0;                                     // gehoben, links / rechts
    public float angleDeg = 30f;                                                // Auslenkung (10–45°)
    public string contact = "touching";                                         // "touching" | "gap"
    public float gapMm = 1f;                                                    // the gap with "gap"
    public string oddMaterial = "steel";                                        // "steel" | "aluminium" | "carbide" | "lead"
    public string oddPlace = "end";                                             // "end" (the left one) | "middle"
    public bool slowMotion = false;                                             // Zeitlupe beim Stoß
    public bool released = false;                                               // swinging at once, else lifted and held
    public float timeScale = 1f;                                                // Tempo, 1 = real time
    public bool paused = false;
    public CradleHelperFlags show = new CradleHelperFlags();
}


[Serializable]
public class CradleReadyMessage {
    public string source = "cradle";
    public string type = "ready";
}


[Serializable]
public class CradleImpactReport {
    public bool valid;                                                          // false: none (yet, or not running)
    public float incomingSpeed;                                                 // m/s
    public float[] durationUs;                                                  // per contact, its longest single contact
    public float peakForceKn;
    public float maxCompressionUm;
    public float[] velocitiesAfter;                                             // per ball, of the incoming speed (1 = 100 %)
    public float energyLoss;                                                    // share of the energy dissipated in it
}


// ~10 Hz in real time, also while paused. Balls numbered from the left; velocities along the row (+ = to the right).
[Serializable]
public class CradleStateMessage {
    public string source = "cradle";
    public string type = "state";
    public int run;                                                             // +1 on every new row (preset, a change, Neustart)
    public float time;                                                          // s simulated since the release
    public string stage;                                                        // "rest" | "lifted" | "swinging" | "impact"
    public int balls, liftLeft, liftRight;
    public float angleDeg;
    public string contact, oddMaterial, oddPlace;
    public float[] angles;                                                      // deg
    public float[] velocities;                                                  // m/s
    public float[] contactForces;                                               // N, per contact
    public float slowdown;                                                      // the Zeitlupe's factor (1 = none; 8e-5 = 12 500 × slower)
    public bool slowMotion;
    public CradleImpactReport lastImpact = new CradleImpactReport();           // the last finished impact
    public CradleImpactReport impact = new CradleImpactReport();               // the one running now
    public CradleImpactReport firstImpact = new CradleImpactReport();          // the run's first finished impact
    public int impacts;
    public float energy, energyCommon, energyStart;                             // J: now, of it in the common swing, at the release
    public float momentum;                                                      // kg m/s along the row
    public float timeScale, actualTimeScale;
    public bool lagging;
    public bool paused;
}


// The page ↔ simulation contract (design_notes.md, section 5). The page holds the Unity canvas itself and calls
//   unityInstance.SendMessage("WebBridge", method, value)
// with a number or a string, so switches come as 0/1 and structured data as a JSON string. Back to the page goes JSON
// through SimBridge.jslib → window.onSimMessage(message) (Assets/Shared/Plugins). Modelled on GaltonBridge. No other
// component on WebBridge may have a method named like a command (SendMessage reaches them all).
public class CradleBridge : MonoBehaviour {
    [SerializeField] private CradleController controller;
    [SerializeField] private CradleHelpers helpers;
    [SerializeField] private CradleViews views;
    [SerializeField] private CradleSound sound;
    [SerializeField] private SimulationTime simTime;
    [SerializeField] private float stateInterval = 0.1f;                        // s of real time

    [Header("Editor test")]
    [SerializeField, TextArea(3, 8)] private string testPreset =
        "{\"balls\":5,\"liftLeft\":1,\"slowMotion\":true,\"released\":true,\"show\":{\"momentum\":true,\"force\":true}}";
    [SerializeField, TextArea(3, 8)] private string lastMessage;

    private readonly CradleStateMessage state = new CradleStateMessage();
    private float sinceState;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void SimPostToPage(string json);                     // Assets/Shared/Plugins/SimBridge.jslib
#endif


    // ---- called from JavaScript via SendMessage ----

    public void ApplyPreset(string json) {
        var preset = new CradlePreset();
        if (!TryOverwrite(json, preset)) return;
        controller.Configure(preset.balls, preset.liftLeft, preset.liftRight, preset.angleDeg, preset.contact == "gap", preset.gapMm,
                             ParseMaterial(preset.oddMaterial), preset.oddPlace == "middle", preset.slowMotion);
        controller.SetTimeFactor(preset.timeScale);
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(preset.show), helpers.Show);
        simTime.SetUnityPaused(preset.paused);
        if (preset.released) controller.Release();
        views.Show("start");
    }

    // partial: {"force":false} changes only the forces
    public void SetHelpers(string json) => TryOverwrite(json, helpers.Show);

    public void SetBalls(float n) => controller.SetBalls(Mathf.RoundToInt(n));
    public void SetLiftLeft(float n) => controller.SetLiftLeft(Mathf.RoundToInt(n));
    public void SetLiftRight(float n) => controller.SetLiftRight(Mathf.RoundToInt(n));
    public void SetAngle(float deg) => controller.SetAngle(deg);
    public void SetContact(string kind) => controller.SetGaps(kind == "gap");
    public void SetOddMaterial(string kind) => controller.SetOddMaterial(ParseMaterial(kind));
    public void SetOddPlace(string place) => controller.SetOddMiddle(place == "middle");
    public void SetSlowMotion(float on) => controller.SetSlowMotion(on > 0.5f);
    public void Release() => controller.Release();                              // Loslassen (not Start: Unity calls that itself)
    public void SetTimeScale(float factor) => controller.SetTimeFactor(factor);
    public void SetPaused(float on) => simTime.SetUnityPaused(on > 0.5f);
    public void SetSound(float on) => sound.SetOn(on > 0.5f);
    public void SetView(string name) => views.Show(name);                       // "start" | "contact" | "scope"
    // a double-click: {"x":…,"y":…} from the canvas' bottom left (0…1), "detail" if the pointer misses the row
    public void SetViewAt(string json) {
        var at = new ViewAt();
        if (TryOverwrite(json, at)) views.ShowAt(at.x, at.y, at.detail);
    }
    public void Restart() => controller.Restart();                              // Neustart: the balls lifted again

    // a test hook for screenshots (any camera pose, offset from the view target); the page doesn't use it
    public void SetCamera(string json) {
        var pose = new CameraPose();
        if (TryOverwrite(json, pose)) views.Pose(pose.yaw, pose.pitch, pose.distance, new Vector3(pose.x, pose.y, pose.z));
    }

    [Serializable]
    private class ViewAt { public float x = 0.5f, y = 0.5f; public string detail = "contact"; }

    [Serializable]
    private class CameraPose { public float yaw = 0f, pitch = 10f, distance = 1f, x, y, z; }

    private static CradleMaterialKind ParseMaterial(string name) {
        switch (name) {
            case "aluminium": return CradleMaterialKind.Aluminium;
            case "carbide": return CradleMaterialKind.Carbide;
            case "lead": return CradleMaterialKind.Lead;
            default: return CradleMaterialKind.Steel;
        }
    }

    private static string MaterialName(CradleMaterialKind kind) {
        switch (kind) {
            case CradleMaterialKind.Aluminium: return "aluminium";
            case CradleMaterialKind.Carbide: return "carbide";
            case CradleMaterialKind.Lead: return "lead";
            default: return "steel";
        }
    }


    [ContextMenu("Apply test preset")]
    private void ApplyTestPreset() => ApplyPreset(testPreset);


    void Start() {
        simTime.SetUnityTimeScale(1f);                                          // the Tempo is the controller's own
        Post(JsonUtility.ToJson(new CradleReadyMessage()));
    }


    // after the controller's Update, so the state is this frame's; real time, so the page also hears while paused
    void LateUpdate() {
        sinceState += Time.unscaledDeltaTime;
        CradleModel m = controller.Model;
        if (sinceState < stateInterval || m == null) return;
        sinceState = 0f;

        state.run = controller.Run;
        state.time = controller.Held ? 0f : (float)m.Time;
        state.stage = controller.Stage;
        state.balls = m.N;
        state.liftLeft = controller.LiftLeft;
        state.liftRight = controller.LiftRight;
        state.angleDeg = controller.AngleDeg;
        state.contact = controller.Gaps ? "gap" : "touching";
        state.oddMaterial = MaterialName(controller.OddMaterial);
        state.oddPlace = controller.OddMiddle ? "middle" : "end";
        Resize(ref state.angles, m.N);
        Resize(ref state.velocities, m.N);
        Resize(ref state.contactForces, m.Pairs);
        for (int i = 0; i < m.N; i++) {
            state.angles[i] = (float)(m.Theta[i] * 180 / Math.PI);
            state.velocities[i] = (float)m.VelocityX(i);
        }
        for (int k = 0; k < m.Pairs; k++) state.contactForces[k] = (float)m.Force[k];
        state.slowdown = controller.Slowdown;
        state.slowMotion = controller.SlowMotionOn;

        Report(m, m.Tally.Last, state.lastImpact);
        Report(m, m.Tally.Current, state.impact);
        Report(m, m.Tally.First, state.firstImpact);
        state.impacts = m.Tally.Impacts;
        state.energy = (float)m.Energy();
        state.energyCommon = (float)m.CommonEnergy();
        state.energyStart = (float)m.LiftedEnergy();
        state.momentum = (float)m.MomentumX();
        state.timeScale = controller.TimeFactor;
        state.actualTimeScale = controller.ActualTimeFactor;
        state.lagging = controller.Lagging;
        state.paused = simTime.Paused;
        Post(JsonUtility.ToJson(state));
    }

    private static void Report(CradleModel m, CradleImpact im, CradleImpactReport r) {
        r.valid = im != null;
        Resize(ref r.durationUs, m.Pairs);
        Resize(ref r.velocitiesAfter, m.N);
        if (im == null) return;
        r.incomingSpeed = (float)im.IncomingSpeed;
        for (int k = 0; k < m.Pairs; k++) r.durationUs[k] = (float)(im.ContactSeconds[k] * 1e6);
        r.peakForceKn = (float)(im.PeakForce / 1e3);
        r.maxCompressionUm = (float)(im.MaxOverlap * 1e6);
        for (int i = 0; i < m.N; i++) r.velocitiesAfter[i] = (float)(im.VelocitiesAfter[i] / Math.Max(1e-9, im.IncomingSpeed));
        r.energyLoss = im.Finished && im.EnergyBefore > 0 ? (float)(1 - im.EnergyAfter / im.EnergyBefore) : 0f;
    }

    private static void Resize(ref float[] array, int n) {
        if (array == null || array.Length != n) array = new float[n];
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
            Debug.LogWarning($"CradleBridge: ignored malformed JSON ({e.Message}): {json}");
            return false;
        }
    }
}
