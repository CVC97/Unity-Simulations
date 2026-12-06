using System;
using System.Runtime.InteropServices;
using UnityEngine;


// A complete page state for the simulation. Fields missing in the page's JSON keep the defaults below, so a preset
// never depends on what ran before. The field names are the JSON keys.
[Serializable]
public class CombustionPreset {
    public string fuel = "petrol";                                              // "petrol" | "diesel"
    public float compression = 0f;                                              // ε; 0 = the fuel's usual (10 / 18)
    public float load = 1f;                                                     // 0 … 1: petrol throttle, diesel fuel quantity
    public float spark = 25f;                                                   // Zündzeitpunkt, ° before TDC (petrol)
    public string mode = "bench";                                               // "bench" (Prüfstand) | "free" (Leerlauf)
    public float benchRpm = 2000f;
    public bool firing = true;
    public float startRpm = 850f;                                               // free: > 0 running at the start, 0 standing
    public bool phases = false;                                                 // Viertakt: the stroke named on the scope
    public string scale = "linear";                                             // the oscilloscope: "linear" | "log"
    public float timeScale = 0.1f;                                              // Tempo, 1 = real time
    public bool paused = false;
    public CombustionHelperFlags show = new CombustionHelperFlags();
}


[Serializable]
public class CombustionReadyMessage {
    public string source = "combustion";
    public string type = "ready";
}


// ~10 Hz in real time, also while paused. Per-cycle values are of the last full cycle (cycleValid false while the
// engine stands or creeps). Temperatures in °C, pressures in bar, energies per cycle in J, powers in W.
[Serializable]
public class CombustionStateMessage {
    public string source = "combustion";
    public string type = "state";
    public int run;                                                             // +1 on every (re)start
    public float time;                                                          // s simulated since the start
    public string fuel;                                                         // "petrol" | "diesel"
    public string mode;                                                         // "bench" | "free"
    public float rpm;
    public float crankDeg;                                                      // 0 … 720, 0 = TDC at the start of intake
    public string stroke;                                                       // "intake" | "compression" | "power" | "exhaust"
    public float pressure, volume;                                              // bar, cm³ (now)
    public float tGas, tWall, tExhaust;                                         // °C: mean gas now, head, exhaust (last cycle)
    public float compression;                                                   // ε in use
    public float intakePressure;                                                // bar, the plenum after the throttle
    public float load, throttleDeg, spark;
    public bool firing, cranking, stopped, noStart;
    public bool cycleValid;
    public float workPerCycle;                                                  // J, ∮ p dV (net indicated)
    public float imep;                                                          // bar
    public float pumpingWork;                                                   // J (< 0)
    public float fuelMg;                                                        // mg per cycle
    public float fuelPower;                                                     // W, the fuel's heating value per s
    public float power;                                                         // W, indicated
    public float brakePower;                                                    // W, taken by the dynamometer (< 0: it drives)
    public float wallPower, exhaustPower;                                       // W, the losses
    public float efficiency;                                                    // indicated: W / fuel energy
    public float brakeEfficiency;
    public float idealEfficiency;                                               // the air-standard cycle's (Otto or Diesel)
    public float peakPressure;                                                  // bar
    public float peakAngle;                                                     // ° after the firing TDC
    public float lambda;
    public bool knocking, misfire;                                              // in the last cycle
    public bool strobe;
    public bool displaySlowed;
    public float timeScale, actualTimeScale;
    public bool lagging;
    public bool paused;
}


// The page ↔ simulation contract (design_notes.md, section 5). The page holds the Unity canvas itself and calls
//   unityInstance.SendMessage("WebBridge", method, value)
// with a number or a string, so switches come as 0/1 and structured data as a JSON string. Back to the page goes JSON
// through SimBridge.jslib → window.onSimMessage(message) (Assets/Shared/Plugins). Modelled on StirlingBridge.
public class CombustionBridge : MonoBehaviour {
    [SerializeField] private CombustionController controller;
    [SerializeField] private CombustionHelpers helpers;
    [SerializeField] private CombustionScope scope;
    [SerializeField] private CombustionSound sound;
    [SerializeField] private CombustionViews views;
    [SerializeField] private SimulationTime simTime;
    [SerializeField] private float stateInterval = 0.1f;                        // s of real time

    [Header("Editor test")]
    [SerializeField, TextArea(3, 8)] private string testPreset =
        "{\"fuel\":\"petrol\",\"mode\":\"free\",\"startRpm\":850,\"phases\":true,\"timeScale\":0.02,\"show\":{\"charge\":true,\"ideal\":false}}";
    [SerializeField, TextArea(3, 8)] private string lastMessage;

    private readonly CombustionStateMessage state = new CombustionStateMessage();
    private float sinceState;
    private float exhaustShown = float.NaN;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void SimPostToPage(string json);                     // Assets/Shared/Plugins/SimBridge.jslib
#endif


    public static float UsualCompression(CombustionFuel fuel) => fuel == CombustionFuel.Diesel ? 18f : 10f;


    // ---- called from JavaScript via SendMessage ----

    public void ApplyPreset(string json) {
        var preset = new CombustionPreset();
        if (!TryOverwrite(json, preset)) return;

        CombustionFuel fuel = preset.fuel == "diesel" ? CombustionFuel.Diesel : CombustionFuel.Petrol;
        controller.SetFuel(fuel);
        controller.SetCompressionRatio(preset.compression > 0 ? preset.compression : UsualCompression(fuel));
        controller.SetLoad(preset.load);
        controller.SetSpark(preset.spark);
        bool free = preset.mode == "free";
        controller.SetMode(free ? CombustionController.Mode.Free : CombustionController.Mode.Bench);
        controller.SetBenchRpm(preset.benchRpm);
        controller.SetStartRpm(free ? preset.startRpm : preset.benchRpm);
        controller.SetFiring(preset.firing);
        controller.SetTimeFactor(preset.timeScale);
        controller.Restart();                                                   // a preset is a fresh start
        scope.ShowPhases = preset.phases;
        scope.LogScale = preset.scale == "log";
        scope.Clear();

        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(preset.show), helpers.Show);
        simTime.SetUnityPaused(preset.paused);
        exhaustShown = float.NaN;
    }

    // partial: {"charge":false} changes only the charge
    public void SetHelpers(string json) => TryOverwrite(json, helpers.Show);

    // the fuel switch keeps the tab: the page sends the tab's preset again with the other fuel; alone, this restarts
    public void SetFuel(string name) {
        CombustionFuel fuel = name == "diesel" ? CombustionFuel.Diesel : CombustionFuel.Petrol;
        controller.SetFuel(fuel);
        controller.SetCompressionRatio(UsualCompression(fuel));
        Restart();
    }

    public void SetCompression(float ratio) => controller.SetCompressionRatio(ratio);
    public void SetLoad(float value) => controller.SetLoad(value);
    public void SetSpark(float degrees) => controller.SetSpark(degrees);
    public void SetBenchRpm(float rpm) => controller.SetBenchRpm(rpm);
    public void SetScale(string name) => scope.LogScale = name == "log";       // "linear" | "log"
    public void SetTimeScale(float factor) => controller.SetTimeFactor(factor);
    public void SetPaused(float on) => simTime.SetUnityPaused(on > 0.5f);
    public void SetSound(float on) => sound.SetOn(on > 0.5f);
    public void SetView(string name) => views.Show(name);                       // "engine" | "scope"
    public void SetFiring(float on) => controller.SetFiring(on > 0.5f);
    // (not "Start": Unity would call that itself when the scene starts)
    public void StartEngine() => controller.StartEngine();                      // Starten
    public void StopEngine() => controller.StopEngine();                        // Abstellen
    public void Restart() {
        controller.Restart();
        scope.Clear();
        exhaustShown = float.NaN;
    }


    [ContextMenu("Apply test preset")]
    private void ApplyTestPreset() => ApplyPreset(testPreset);


    void Awake() {
        simTime.SetUnityTimeScale(1f);                                               // the Tempo is the controller's own
    }

    void OnEnable() => Post(JsonUtility.ToJson(new CombustionReadyMessage()));


    // after the controller's Update, so the state is this frame's; real time, so the page also hears while paused
    void LateUpdate() {
        sinceState += Time.unscaledDeltaTime;
        if (sinceState < stateInterval || controller.Model == null) return;
        float elapsed = sinceState;
        sinceState = 0f;

        CombustionModel m = controller.Model;
        state.run = controller.Run;
        state.time = (float)m.Time;
        state.fuel = controller.Fuel == CombustionFuel.Diesel ? "diesel" : "petrol";
        state.mode = controller.Operation == CombustionController.Mode.Free ? "free" : "bench";
        state.rpm = (float)m.Rpm;
        state.crankDeg = (float)(m.CycleAngle * Mathf.Rad2Deg);
        state.stroke = StrokeName(m.CurrentStroke);
        state.pressure = (float)(m.Pressure / 1e5);
        state.volume = (float)(m.Volume * 1e6);
        state.tGas = (float)(m.Temperature - 273.15);
        state.tWall = (float)(m.WallTemperature - 273.15);
        state.compression = (float)m.CompressionRatio;
        state.intakePressure = (float)(m.PlenumPressure / 1e5);
        state.load = (float)m.EffectiveLoad;
        state.throttleDeg = (float)CombustionModel.ThrottleAngleDeg(controller.ShownThrottleShare);
        state.spark = controller.SparkAdvance;
        state.firing = controller.Firing;
        state.cranking = controller.Cranking;
        state.stopped = controller.Stopped;
        state.noStart = controller.NoStart;

        state.cycleValid = controller.TryGetCycle(out CombustionModel.Cycle c);
        if (state.cycleValid) {
            double f = c.Frequency;
            state.workPerCycle = (float)c.Work;
            state.imep = (float)(c.Work / m.Geometry.Displacement / 1e5);
            state.pumpingWork = (float)c.PumpingWork;
            state.fuelMg = (float)(c.FuelSupplied * 1e6);
            state.fuelPower = (float)(c.FuelEnergy * f);
            state.power = (float)(c.Work * f);
            state.brakePower = (float)c.BrakePower;
            state.wallPower = (float)(c.WallHeat * f);
            state.exhaustPower = (float)(c.ExhaustLoss * f);
            state.efficiency = (float)c.Efficiency;
            state.brakeEfficiency = (float)c.BrakeEfficiency;
            state.idealEfficiency = c.FuelEnergy > 0 ? (float)controller.IdealFor(c).Efficiency : 0f;
            state.peakPressure = (float)(c.PeakPressure / 1e5);
            state.peakAngle = (float)c.PeakAngleDeg;
            state.lambda = double.IsInfinity(c.Lambda) || double.IsNaN(c.Lambda) ? 0f : (float)c.Lambda;
            state.knocking = c.Knock;
            state.misfire = c.Misfire;
            // the exhaust thermocouple's lag (≈ 2 s)
            float tex = (float)(c.MeanExhaustTemperature - 273.15);
            exhaustShown = float.IsNaN(exhaustShown) ? tex : Mathf.Lerp(exhaustShown, tex, 1f - Mathf.Exp(-elapsed * controller.ActualTimeFactor / 2f));
        } else {
            state.workPerCycle = state.imep = state.pumpingWork = state.fuelMg = state.fuelPower = 0f;
            state.power = state.brakePower = state.wallPower = state.exhaustPower = 0f;
            state.efficiency = state.brakeEfficiency = state.idealEfficiency = 0f;
            state.peakPressure = state.peakAngle = state.lambda = 0f;
            state.knocking = state.misfire = false;
        }
        state.tExhaust = float.IsNaN(exhaustShown) ? state.tWall : exhaustShown;
        state.strobe = controller.StrobeActive;
        state.displaySlowed = controller.DisplaySlowed;
        state.timeScale = controller.TimeFactor;
        state.actualTimeScale = controller.ActualTimeFactor;
        state.lagging = controller.Lagging;
        state.paused = simTime.Paused;
        Post(JsonUtility.ToJson(state));
    }

    public static string StrokeName(CombustionModel.Stroke stroke) => stroke switch {
        CombustionModel.Stroke.Intake => "intake",
        CombustionModel.Stroke.Compression => "compression",
        CombustionModel.Stroke.Power => "power",
        _ => "exhaust",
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
            Debug.LogWarning($"CombustionBridge: ignored malformed JSON ({e.Message}): {json}");
            return false;
        }
    }
}
