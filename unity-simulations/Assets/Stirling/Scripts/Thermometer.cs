using TMPro;
using UnityEngine;


// A dial thermometer of the twin instrument beside the engine: thermocouples at the head and at the cooling jacket,
// as the lecture measures them (Carlo, 2026-11-28: the two reservoirs' temperatures came too short in the picture).
// An instrument, not a helper: it stays when the helpers are off, like the oscilloscope. The needle sweeps the scale
// (min at the lower left, max at the lower right, the gap at the bottom), damped like a real movement; the number in
// the gap is the exact value. Sits on the dial: its local x-y plane is the face, facing −z (the viewer).
public class Thermometer : MonoBehaviour {
    public enum Point { Head, ColdEnd }

    [SerializeField] private StirlingController controller;
    [SerializeField] private Point point = Point.Head;
    [SerializeField] private Transform needle;                                  // turns about local z; 0 = pointing up
    [SerializeField] private TextMeshPro readout;
    [SerializeField] private float minCelsius = -50f, maxCelsius = 500f;
    [SerializeField] private float sweepDegrees = 270f;
    [SerializeField] private float damping = 0.3f;                              // s of real time

    private float shown = float.NaN;
    private int shownText = int.MinValue;


    // the needle's angle about z for a temperature (positive = counter-clockwise as seen from the front)
    public static float NeedleAngle(float celsius, float min, float max, float sweep) =>
        sweep / 2 - sweep * Mathf.Clamp01(Mathf.InverseLerp(min, max, celsius));

    void LateUpdate() {
        StirlingModel m = controller.Model;
        if (m == null) return;
        float celsius = (float)((point == Point.Head ? m.HotTemperature : m.ColdTemperature) - 273.15);
        shown = float.IsNaN(shown) ? celsius : Mathf.Lerp(shown, celsius, 1f - Mathf.Exp(-Time.unscaledDeltaTime / damping));
        needle.localRotation = Quaternion.AngleAxis(NeedleAngle(shown, minCelsius, maxCelsius, sweepDegrees), Vector3.forward);

        int rounded = Mathf.RoundToInt(celsius);
        if (readout != null && rounded != shownText) {
            shownText = rounded;
            readout.text = rounded < 0 ? $"−{-rounded} °C" : $"{rounded} °C";
        }
    }
}
