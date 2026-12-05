using UnityEngine;


// A conductor the Strom helper draws its dots along: points in this object's local space (it may turn, as the
// armature and the swing do), ordered in the direction of the positive current, and which current flows in it.
public class MotorPath : MonoBehaviour {
    public enum Kind { Coil, Machine, Swing, Supply, Lamp }

    [SerializeField] private Kind kind;
    [SerializeField] private Vector3[] points;
    [SerializeField] private float lift = 0.003f;                               // m towards the eye: out of the wire's mesh

    public Kind PathKind => kind;
    public Vector3[] Points => points;
    public float Lift => lift;

    private float[] lengths;                                                     // cumulative, m

    public float Length {
        get {
            Prepare();
            return lengths.Length > 0 ? lengths[lengths.Length - 1] : 0f;
        }
    }

    private void Prepare() {
        if (lengths != null && lengths.Length == points.Length) return;
        lengths = new float[points.Length];
        for (int i = 1; i < points.Length; i++) lengths[i] = lengths[i - 1] + Vector3.Distance(points[i - 1], points[i]);
    }

    // the point at the distance s along the path, local
    public Vector3 At(float s) {
        Prepare();
        if (points.Length == 1) return points[0];
        int lo = 0, hi = lengths.Length - 1;
        while (hi - lo > 1) {
            int mid = (lo + hi) / 2;
            if (lengths[mid] <= s) lo = mid; else hi = mid;
        }
        float span = lengths[hi] - lengths[lo];
        return Vector3.Lerp(points[lo], points[hi], span > 1e-7f ? (s - lengths[lo]) / span : 0f);
    }
}
