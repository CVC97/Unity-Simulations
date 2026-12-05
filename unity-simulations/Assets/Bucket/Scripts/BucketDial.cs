using TMPro;
using UnityEngine;


// The tachometer on the motor's control box (the Verbrennungsmotor's CombustionDial; planned from the start here,
// bucket_plan.md §2): the turntable's speed, 0 … 200 U/min. An instrument, not a helper. The needle sweeps the scale
// (min at the lower left, max at the lower right), damped like a real movement; the number in the gap is the value.
// Sits on the dial: its local x-y plane is the face, facing −z (the viewer).
public class BucketDial : MonoBehaviour {
    [SerializeField] private BucketController controller;
    [SerializeField] private Transform needle;                                  // turns about local z; 0 = pointing up
    [SerializeField] private TextMeshPro readout;
    [SerializeField] private float min = 0f, max = 200f;
    [SerializeField] private float sweepDegrees = 270f;
    [SerializeField] private float damping = 0.25f;                             // s of real time

    private float shown = float.NaN;
    private int shownText = int.MinValue;


    public static float NeedleAngle(float value, float min, float max, float sweep) =>
        sweep / 2 - sweep * Mathf.Clamp01(Mathf.InverseLerp(min, max, value));

    void LateUpdate() {
        BucketModel m = controller.Model;
        if (m == null) return;
        float rpm = Mathf.Abs((float)(m.BucketRate * 30 / System.Math.PI));
        shown = float.IsNaN(shown) ? rpm : Mathf.Lerp(shown, rpm, 1f - Mathf.Exp(-Time.unscaledDeltaTime / damping));
        needle.localRotation = Quaternion.AngleAxis(NeedleAngle(shown, min, max, sweepDegrees), Vector3.forward);
        int rounded = Mathf.RoundToInt(rpm);
        if (readout != null && rounded != shownText) {
            shownText = rounded;
            readout.text = $"{rounded} U/min";
        }
    }
}
