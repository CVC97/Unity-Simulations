using TMPro;
using UnityEngine;


// A moving-coil meter with the zero in the middle (motor_plan.md §2): it swings both ways, so the generator's
// alternating current shows as a needle swinging to and fro while the machine turns slowly, and as a trembling needle
// near zero when it turns fast (a real meter averages, damped). The ammeter in the circuit, the voltmeter at the
// apparatus' terminals; the current or voltage as it is, not averaged by the physics. The range switches itself, as on
// an auto-ranging meter (1-3-10 steps from 1 mA or 1 mV): up at once when the needle passes full scale, down when it
// has stayed below a quarter for two seconds; the scale's numbers and the unit change with it. An instrument, not a
// helper. Sits on the dial: its local x-y plane is the face, facing −z (the viewer).
public class MotorMeter : MonoBehaviour {
    public enum Quantity { Current, Voltage }

    [SerializeField] private MotorController controller;
    [SerializeField] private Quantity quantity = Quantity.Current;
    [SerializeField] private Transform needle;                                  // turns about local z; 0 = up (the zero)
    [SerializeField] private TextMeshPro[] numbers;                             // −R, −R/2, 0, R/2, R
    [SerializeField] private TextMeshPro unitLabel;
    [SerializeField] private float halfSweepDegrees = 50f;
    [SerializeField] private float damping = 0.2f;                              // s of real time

    private static readonly float[] Ranges = { 1e-3f, 3e-3f, 1e-2f, 3e-2f, 0.1f, 0.3f, 1f, 3f, 10f, 30f };
    private int rangeIndex = 7;
    private float shown;
    private float lowSince = -1f;
    private int labelledRange = -1;

    public float Range => Ranges[rangeIndex];                                   // A or V at full scale

    public static float NeedleAngle(float value, float range, float halfSweep) => -halfSweep * Mathf.Clamp(value / range, -1.08f, 1.08f);

    void LateUpdate() {
        if (controller.Machine == null) return;
        float value = quantity == Quantity.Current ? controller.TerminalCurrent : controller.TerminalVoltage;
        if (Time.unscaledDeltaTime > 0f && Time.deltaTime > 0f) {
            shown = Mathf.Lerp(shown, value, 1f - Mathf.Exp(-Time.unscaledDeltaTime / damping));
        }
        // the range: up at once, down after two seconds below a quarter
        float now = Time.unscaledTime;
        float magnitude = Mathf.Max(Mathf.Abs(shown), Mathf.Abs(value) * 0.8f);
        while (rangeIndex < Ranges.Length - 1 && magnitude > Ranges[rangeIndex] * 1.02f) { rangeIndex++; lowSince = -1f; }
        if (rangeIndex > 0 && magnitude < 0.25f * Ranges[rangeIndex]) {
            if (lowSince < 0f) lowSince = now;
            if (now - lowSince > 2f) { rangeIndex--; lowSince = -1f; }
        } else {
            lowSince = -1f;
        }
        needle.localRotation = Quaternion.AngleAxis(NeedleAngle(shown, Range, halfSweepDegrees), Vector3.forward);
        if (labelledRange != rangeIndex) Label();
    }

    private void Label() {
        labelledRange = rangeIndex;
        float r = Range;
        bool milli = r < 0.999f;
        float scale = milli ? 1000f : 1f;
        string unit = (milli ? "m" : "") + (quantity == Quantity.Current ? "A" : "V");
        if (unitLabel != null) unitLabel.text = unit;
        if (numbers == null) return;
        for (int i = 0; i < numbers.Length; i++) {
            float v = r * scale * (i - (numbers.Length - 1) / 2f) / ((numbers.Length - 1) / 2f);
            string text = Mathf.Abs(v - Mathf.Round(v)) < 1e-3f ? Mathf.RoundToInt(v).ToString() : v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
            numbers[i].text = text.Replace("-", "−");
        }
    }
}
