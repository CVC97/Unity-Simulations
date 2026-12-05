using System.Collections.Generic;
using UnityEngine;


// The helper "Geschwindigkeitsprofil": the liquid's velocity along the radius that points to the camera, as flat white
// arrows lying on the surface (across that radius, so they are seen side-on), the line through their tips the profile.
// In the lab's frame v = r ω(r): a straight line from the axis for a rigid rotation, a front coming in from the wall
// during spin-up. In the bucket's frame the velocity relative to the bucket, r (ω − Ω_b): none at all once it turns
// rigidly. Sits at the world's origin (not under the turning Room).
[RequireComponent(typeof(MeshFilter))]
public class BucketVelocity : MonoBehaviour {
    [SerializeField] private BucketController controller;
    [SerializeField] private int arrows = 10;
    [SerializeField] private float scale = 0.06f;                               // m of arrow per m/s
    [SerializeField] private float width = 0.0012f, headWidth = 0.005f, headLength = 0.006f;
    [SerializeField] private float lift = 0.002f;                               // m above the surface
    [SerializeField] private float brightness = 0.75f, lineBrightness = 0.35f;

    private BucketLines lines;
    private readonly List<Vector3> tips = new List<Vector3>();
    private Camera cam;


    void Awake() => lines = new BucketLines(GetComponent<MeshFilter>(), "Velocity");

    void LateUpdate() {
        BucketModel m = controller.Model;
        if (m == null) return;
        if (cam == null) cam = Camera.main;
        BucketController.FacingPlane(cam, out _, out Vector3 towards);
        Vector3 eye = cam.transform.position;
        // counter-clockwise from above, at a point in the direction d = (cos θ, sin θ): (−sin θ, cos θ)
        var tangent = new Vector3(-towards.z, 0f, towards.x);
        bool relative = controller.SelectedFrame == BucketController.Frame.Bucket;
        float radius = (float)m.Radius, wb = relative ? (float)m.BucketRate : 0f;
        lines.Clear();
        tips.Clear();
        tips.Add(controller.SurfacePoint(towards, 0f) + Vector3.up * lift);
        for (int k = 1; k <= arrows; k++) {
            float r = radius * (k - 0.5f) / arrows;
            float v = r * ((float)m.RateAt(r) - wb);
            Vector3 at = controller.SurfacePoint(towards, r) + Vector3.up * lift;
            Vector3 tip = at + tangent * (scale * v);
            lines.Arrow(at, tip, Vector3.up, width, headWidth, headLength, BucketLines.Grey(brightness));
            tips.Add(tip);
        }
        tips.Add(controller.SurfacePoint(towards, radius) + Vector3.up * lift + tangent * (scale * radius * ((float)m.BucketRate - wb)));
        lines.Polyline(tips, 0.6f * width, BucketLines.Grey(lineBrightness), eye);
        lines.Apply();
    }
}
