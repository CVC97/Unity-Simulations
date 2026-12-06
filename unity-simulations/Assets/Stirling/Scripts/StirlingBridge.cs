using System;
using System.Runtime.InteropServices;
using UnityEngine;


// A complete page state for the simulation. Fields missing in the page's JSON keep the defaults below, so a preset
// never depends on what ran before. The field names are the JSON keys.
[Serializable]
public class StirlingPreset {
    public string mode = "engine";                                              // "engine" | "driven"
    public float heaterW = 200f;                                                // Heizleistung, W (0–300)
    public bool brake = false;                                                  // the Prony brake fitted (Mit Last)
    public float load = 0f;                                                     // Bremsmoment, N m (0–1.2)
    public float motorRpm = 300f;                                               // driven: Motordrehzahl
    public string direction = "forward";                                        // driven: "forward" | "backward"
    public bool warm = true;                                                    // heated at rest before the start
    public float startRpm = 0f;                                                 // > 0: already running at the start
    public bool phases = false;                                                 // Vier Takte: the phase named on the scope
    public float timeScale = 1f;                                                // Tempo, 1 = real time
    public bool paused = false;
    public StirlingHelperFlags show = new StirlingHelperFlags();
}


[Serializable]
public class StirlingReadyMessage {
    public string source = "stirling";
    public string type = "ready";
}


// ~10 Hz in real time, also while paused. Temperatures in °C, energies per turn in J (into the gas positive),
// powers in W. Per-turn values are of the last full turn; turnValid false while the shaft stands or creeps.
[Serializable]
public class StirlingStateMessage {
    public string source = "stirling";
    public string type = "state";
    public int run;                                                             // +1 on every (re)start
    public float time;                                                          // s simulated since the start
    public string mode;                                                         // "engine" | "driven"
    public float rpm;                                                           // signed: < 0 = against the engine sense
    public float crankDeg;                                                      // 0 … 360
    public float tHot, tCold, tCoil;                                            // °C: head, cold end, heating coil
    public float pressure;                                                      // bar
    public float volume;                                                        // cm³
    public bool turnValid;
    public float workPerTurn;                                                   // J, ∮ p dV (by the gas)
    public float qHot, qCold;                                                   // J per turn, into the gas (Q_C < 0)
    public float power;                                                         // W, indicated: W × f
    public float brakePower;                                                    // W at the brake
    public float efficiency;                                                    // W / Q_H (engine)
    public float carnot;                                                        // 1 − T_C/T_H, of the turn's mean temperatures
    public float motorPower;                                                    // W (driven)
    public float cop;                                                           // Leistungszahl: |Q_H| / motor work (driven)
    public float carnotCop;                                                     // the ideal machine's between the same temperatures
    public string phase;                                                        // "compression" | "heating" | "expansion" | "cooling"
    public bool stalled;
    public bool strobe;                                                         // flashing (needs a minimum speed)
    public bool displaySlowed;                                                  // the parts drawn slower than they run
    public float timeScale, actualTimeScale;
    public bool lagging;
    public bool paused;
}


// The page ↔ simulation contract (design_notes.md, section 5). The page holds the Unity canvas itself and calls
//   unityInstance.SendMessage("WebBridge", method, value)
// with a number or a string, so switches come as 0/1 and structured data as a JSON string. Back to the page goes JSON
// through SimBridge.jslib → window.onSimMessage(message) (Assets/Shared/Plugins). Modelled on FoucaultBridge.
public class StirlingBridge : MonoBehaviour {
    [SerializeField] private StirlingController controller;
    [SerializeField] private StirlingHelpers helpers;
    [SerializeField] private Oscilloscope scope;
    [SerializeField] private StirlingSound sound;
    [SerializeField] private StirlingViews views;
    [SerializeField] private SimulationTime simTime;
    [SerializeField] private float stateInterval = 0.1f;                        // s of real time

    [Header("Editor test")]
    [SerializeField, TextArea(3, 8)] private string testPreset =
        "{\"mode\":\"engine\",\"heaterW\":200,\"startRpm\":500,\"phases\":true,\"timeScale\":0.1,\"show\":{\"gas\":true,\"ideal\":true,\"energy\":true}}";
    [SerializeField, TextArea(3, 8)] private string lastMessage;

    private readonly StirlingStateMessage state = new StirlingStateMessage();
    private float sinceState;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void SimPostToPage(string json);                     // Assets/Shared/Plugins/SimBridge.jslib
#endif


    // ---- called from JavaScript via SendMessage ----

    public void ApplyPreset(string json) {
        var preset = new StirlingPreset();
        if (!TryOverwrite(json, preset)) return;

        controller.SetMode(preset.mode == "driven" ? StirlingController.Mode.Driven : StirlingController.Mode.Engine);
        controller.SetHeater(preset.heaterW);
        controller.SetBrakeFitted(preset.brake);
        controller.SetLoad(preset.load);
        controller.SetMotorRpm(preset.motorRpm);
        controller.SetBackwards(preset.direction == "backward");
        controller.SetWarmStart(preset.warm);
        controller.SetStartRpm(preset.startRpm);
        controller.SetTimeFactor(preset.timeScale);
        controller.Restart();                                                   // a preset is a fresh start
        scope.ShowPhases = preset.phases;
        scope.Clear();

        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(preset.show), helpers.Show);
        simTime.SetUnityPaused(preset.paused);
    }

    // partial: {"gas":false} changes only the gas
    public void SetHelpers(string json) => TryOverwrite(json, helpers.Show);

    public void SetHeater(float watts) => controller.SetHeater(watts);
    public void SetLoad(float newtonMetres) => controller.SetLoad(newtonMetres);
    public void SetMotorRpm(float rpm) => controller.SetMotorRpm(rpm);
    public void SetTimeScale(float factor) => controller.SetTimeFactor(factor);
    public void SetPaused(float on) => simTime.SetUnityPaused(on > 0.5f);
    public void SetSound(float on) => sound.SetOn(on > 0.5f);
    public void SetView(string name) => views.Show(name);                       // "engine" | "scope"
    public void Restart() {
        controller.Restart();
        scope.Clear();
    }
    public void Push() => controller.Push();


    [ContextMenu("Apply test preset")]
    private void ApplyTestPreset() => ApplyPreset(testPreset);


    void Start() {
        simTime.SetUnityTimeScale(1f);                                               // the Tempo is the controller's own
        Post(JsonUtility.ToJson(new StirlingReadyMessage()));
    }


    // after the controller's Update, so the state is this frame's; real time, so the page also hears while paused
    void LateUpdate() {
        sinceState += Time.unscaledDeltaTime;
        if (sinceState < stateInterval || controller.Model == null) return;
        sinceState = 0f;

        StirlingModel m = controller.Model;
        bool driven = controller.Operation == StirlingController.Mode.Driven;
        state.run = controller.Run;
        state.time = (float)m.Time;
        state.mode = driven ? "driven" : "engine";
        state.rpm = (float)m.Rpm;
        double deg = m.Angle * Mathf.Rad2Deg % 360;
        state.crankDeg = (float)(deg < 0 ? deg + 360 : deg);
        state.tHot = (float)(m.HotTemperature - 273.15);
        state.tCold = (float)(m.ColdTemperature - 273.15);
        state.tCoil = (float)(m.CoilTemperature - 273.15);
        state.pressure = (float)(m.Pressure / 1e5);
        state.volume = (float)(m.Volume * 1e6);
        state.phase = PhaseName(m.PhaseAt(m.Angle));

        state.turnValid = controller.TryGetTurn(out StirlingModel.Turn t);
        if (state.turnValid) {
            double f = t.Frequency;
            state.workPerTurn = (float)t.Work;
            state.qHot = (float)t.HeatHot;
            state.qCold = (float)t.HeatCold;
            state.power = (float)(t.Work * f);
            state.brakePower = (float)(t.BrakeWork * f);
            state.efficiency = t.HeatHot > 0 ? (float)(t.Work / t.HeatHot) : 0f;
            double hot = Math.Max(t.MeanHot, t.MeanCold), cold = Math.Min(t.MeanHot, t.MeanCold);
            state.carnot = (float)StirlingModel.CarnotEfficiency(t.MeanHot, t.MeanCold);
            state.motorPower = (float)(t.MotorWork * f);
            // refrigerator: the head is the cold side and gives heat; heat pump: the head is the warm side and takes it
            state.cop = t.MotorWork > 0 ? (float)(Math.Abs(t.HeatHot) / t.MotorWork) : 0f;
            bool cooling = t.HeatHot > 0;
            double carnotCop = hot - cold < 0.05 ? double.PositiveInfinity : (cooling ? cold : hot) / (hot - cold);
            state.carnotCop = double.IsInfinity(carnotCop) ? -1f : (float)carnotCop;     // −1: no temperature difference yet
        } else {
            state.workPerTurn = state.qHot = state.qCold = state.power = state.brakePower = 0f;
            state.efficiency = state.carnot = state.motorPower = state.cop = 0f;
            state.carnotCop = -1f;
        }
        state.stalled = controller.Stalled;
        state.strobe = controller.StrobeActive;
        state.displaySlowed = controller.DisplaySlowed;
        state.timeScale = controller.TimeFactor;
        state.actualTimeScale = controller.ActualTimeFactor;
        state.lagging = controller.Lagging;
        state.paused = simTime.Paused;
        Post(JsonUtility.ToJson(state));
    }

    public static string PhaseName(StirlingModel.Phase phase) => phase switch {
        StirlingModel.Phase.Compression => "compression",
        StirlingModel.Phase.Heating => "heating",
        StirlingModel.Phase.Expansion => "expansion",
        _ => "cooling",
    };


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
            Debug.LogWarning($"StirlingBridge: ignored malformed JSON ({e.Message}): {json}");
            return false;
        }
    }
}
