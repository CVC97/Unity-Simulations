using UnityEngine;


// Prepared camera views: the start view (the row, the frame and the oscilloscope), the close view of a contact ("Stoß
// heranholen", cradle_plan.md §4.7: low and from the side, at the contact the lifted balls strike, so the force arrows
// and the touching point fill the view) and the oscilloscope's screen. The stage button shows the struck contact; a
// double-click shows the contact nearest to where it points (or the screen, if it points there). The camera glides
// there as after a drag (OrbitCamera.SetView); the orbit's target is the ViewTarget object.
public class CradleViews : MonoBehaviour {
    [SerializeField] private OrbitCamera orbit;
    [SerializeField] private Camera cam;
    [SerializeField] private Transform orbitTarget;
    [SerializeField] private CradleController controller;
    [SerializeField] private Transform screen;                                  // the oscilloscope's screen (faces −z)
    [SerializeField] private float closeYaw = -24f, closePitch = 5f, closeDistance = 0.13f;
    [SerializeField] private float screenDistance = 0.3f, screenPitch = 6f;

    public string Current { get; private set; } = "start";

    public void Show(string name) {
        switch (name) {
            case "contact":
            case "close":
                ShowContact(StruckPair());
                break;
            case "scope": {
                Vector3 normal = -screen.forward;
                float yaw = Mathf.Atan2(-normal.x, -normal.z) * Mathf.Rad2Deg;
                orbit.SetView(yaw, screenPitch, screenDistance, screen.position - orbitTarget.position);
                Current = "scope";
                break;
            }
            default:
                orbit.ResetView();
                Current = "start";
                break;
        }
    }

    // the contact the lifted balls strike first (from the left, else from the right)
    private int StruckPair() {
        CradleModel m = controller.Model;
        if (m == null) return 0;
        int k = controller.LiftLeft > 0 ? controller.LiftLeft - 1 : controller.LiftRight > 0 ? m.N - controller.LiftRight - 1 : m.Pairs / 2;
        return Mathf.Clamp(k, 0, m.Pairs - 1);
    }

    // the contact between the hooks k and k + 1, where it is when the balls hang at rest
    private void ShowContact(int k) {
        CradleModel m = controller.Model;
        if (m == null) return;
        double x = 0.5 * (m.PivotX[k] + m.PivotX[k + 1]);
        Vector3 at = controller.World(x, -CradleGeometry.Length);
        orbit.SetView(closeYaw, closePitch, closeDistance, at - orbitTarget.position);
        Current = "contact";
    }

    // a double-click at a point of the stage (viewport 0…1, from the bottom left)
    public void ShowAt(float u, float v, string fallback) {
        CradleModel m = controller.Model;
        if (m == null) return;
        Ray ray = cam.ViewportPointToRay(new Vector3(u, v, 0f));
        // the screen?
        var screenPlane = new Plane(screen.forward, screen.position);
        if (screenPlane.Raycast(ray, out float s)) {
            Vector3 local = screen.InverseTransformPoint(ray.GetPoint(s));
            if (Mathf.Abs(local.x) < 0.09f && Mathf.Abs(local.y) < 0.075f) { Show("scope"); return; }
        }
        // the row: the contact nearest along it
        Transform t = controller.transform;
        if (new Plane(t.forward, t.position).Raycast(ray, out float enter)) {
            Vector3 p = t.InverseTransformPoint(ray.GetPoint(enter));
            float rowHalf = (float)(m.PivotX[m.N - 1] + 0.1);
            if (Mathf.Abs(p.x) < rowHalf + 0.15f) {
                int best = 0;
                double bestDistance = double.MaxValue;
                for (int k = 0; k < m.Pairs; k++) {
                    double d = System.Math.Abs(0.5 * (m.PivotX[k] + m.PivotX[k + 1]) - p.x);
                    if (d < bestDistance) { bestDistance = d; best = k; }
                }
                ShowContact(best);
                return;
            }
        }
        Show(fallback);
    }

    public void Pose(float yaw, float pitch, float distance, Vector3 offset) {
        orbit.SetView(yaw, pitch, distance, offset);
        Current = "pose";
    }
}
