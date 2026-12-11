using System.Collections.Generic;
using UnityEngine;


// The helper "Ideale Parabel" (bucket_plan.md §5, the Parabel tab): in the plane through the axis that faces the
// camera, drawn on top of everything (so it shows through the liquid from the side, the lecture's view of the profile):
//  - dashed white: the steady paraboloid at the bucket's rate, z = H − Ω²R²/4g + Ω²r²/2g,
//  - dashed grey: the rest level H (the centre sinks as far below it as the rim rises above it),
//  - thin grey: the liquid's own surface in that plane (during spin-up or spin-down it is not the paraboloid).
// The ticks of the ruler on the glass give the heights. Sits at the world's origin (not under the turning Room).
[RequireComponent(typeof(MeshFilter))]
public class BucketGuides : MonoBehaviour {
    [SerializeField] private BucketController controller;
    [SerializeField] private int points = 64;
    [SerializeField] private float width = 0.0012f;
    [SerializeField] private float dash = 0.006f, gap = 0.004f;
    [SerializeField] private float idealBrightness = 0.8f, restBrightness = 0.35f, surfaceBrightness = 0.45f;

    private BucketLines lines;
    private readonly List<Vector3> path = new List<Vector3>();
    private Camera cam;


    void Awake() => lines = new BucketLines(GetComponent<MeshFilter>(), "Guides");

    void LateUpdate() {
        BucketModel m = controller.Model;
        if (m == null) return;
        if (cam == null) cam = Camera.main;
        BucketController.FacingPlane(cam, out Vector3 right, out _);
        Vector3 eye = cam.transform.position;
        float radius = (float)m.Radius, bottom = controller.LiquidBottom, g = (float)m.Parameters.Gravity;
        float rest = bottom + (float)m.Parameters.FillDepth;
        float w = (float)m.BucketRate, drop = (float)m.IdealDrop(w);
        lines.Clear();

        path.Clear();
        for (int i = 0; i <= points; i++) {
            float x = -radius + 2 * radius * i / points;
            path.Add(right * x + Vector3.up * (rest - drop + w * w * x * x / (2 * g)));
        }
        lines.Polyline(path, width, BucketLines.Grey(idealBrightness), eye, dash, gap);

        path.Clear();
        path.Add(right * -(radius + 0.012f) + Vector3.up * rest);
        path.Add(right * (radius + 0.012f) + Vector3.up * rest);
        lines.Polyline(path, 0.8f * width, BucketLines.Grey(restBrightness), eye, dash / 2, gap);

        path.Clear();
        for (int i = 0; i <= points; i++) {
            float x = -radius + 2 * radius * i / points;
            path.Add(controller.SurfacePoint(right, x));
        }
        lines.Polyline(path, 0.6f * width, BucketLines.Grey(surfaceBrightness), eye);
        lines.Apply();
    }
}
