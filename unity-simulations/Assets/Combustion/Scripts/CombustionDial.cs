using TMPro;
using UnityEngine;


// A dial thermometer of the twin instrument beside the engine (the Stirling-Motor's Thermometer; planned from the start
// here, combustion_plan.md §8): thermocouples in the exhaust pipe and in the head. An instrument, not a helper. The
// needle sweeps the scale (min at the lower left, max at the lower right, the gap at the bottom), damped like a real
// movement; the exhaust's thermocouple itself lags by about two seconds (simulated). The number in the gap is the
// value. Sits on the dial: its local x-y plane is the face, facing −z (the viewer).
public class CombustionDial : MonoBehaviour {
    public enum Point { Exhaust, Head }

    [SerializeField] private CombustionController controller;
    [SerializeField] private Point point = Point.Exhaust;
    [SerializeField] private Transform needle;                                  // turns about local z; 0 = pointing up
    [SerializeField] private TextMeshPro readout;
    [SerializeField] private float minCelsius = 0f, maxCelsius = 1000f;
    [SerializeField] private float sweepDegrees = 270f;
    [SerializeField] private float damping = 0.3f;                              // s of real time: the needle
    [SerializeField] private float sensorLag = 2f;                              // s simulated: the exhaust thermocouple

    private float sensed = float.NaN, shown = float.NaN;
    private int shownText = int.MinValue;
    private int lastRun = -1;


    public static float NeedleAngle(float celsius, float min, float max, float sweep) =>
        sweep / 2 - sweep * Mathf.Clamp01(Mathf.InverseLerp(min, max, celsius));

    void LateUpdate() {
        CombustionModel m = controller.Model;
        if (m == null) return;
        if (controller.Run != lastRun) { lastRun = controller.Run; sensed = float.NaN; }
        float celsius;
        if (point == Point.Head) {
            celsius = (float)(m.WallTemperature - 273.15);
            sensed = celsius;
        } else {
            // no exhaust flowing (standing): the pipe cools towards the head's temperature
            float gas = controller.TryGetCycle(out CombustionModel.Cycle c)
                ? (float)(c.MeanExhaustTemperature - 273.15) : (float)(m.WallTemperature - 273.15);
            float dt = Time.deltaTime * controller.ActualTimeFactor;
            sensed = float.IsNaN(sensed) ? gas : Mathf.Lerp(sensed, gas, 1f - Mathf.Exp(-dt / sensorLag));
            celsius = sensed;
        }
        shown = float.IsNaN(shown) ? celsius : Mathf.Lerp(shown, celsius, 1f - Mathf.Exp(-Time.unscaledDeltaTime / damping));
        needle.localRotation = Quaternion.AngleAxis(NeedleAngle(shown, minCelsius, maxCelsius, sweepDegrees), Vector3.forward);

        int rounded = Mathf.RoundToInt(celsius);
        if (readout != null && rounded != shownText) {
            shownText = rounded;
            readout.text = rounded < 0 ? $"−{-rounded} °C" : $"{rounded} °C";
        }
    }
}
