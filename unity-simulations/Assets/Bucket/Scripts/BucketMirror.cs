using System.Collections.Generic;
using UnityEngine;


// The liquid mirror (bucket_plan.md §4, the Flüssigkeitsspiegel tab): the collimated lamp above the axis sends its light
// straight down; the surface reflects it (BucketOptics, on the computed surface).
//  - The spot: the light arriving on the frosted screen, a disc of rings on the screen whose brightness is the light
//    per area (BucketOptics.ScreenSpot), bright enough to bloom only where the light is concentrated: a point at the
//    focus of a steady paraboloid, a dim disc or ring out of focus, a blur during spin-up. Part of the experiment (the
//    image on the screen), shown in the mirror tab with all helpers off.
//  - The rays (helper "Strahlen"): a few rays in the plane facing the camera, down from the lamp to the surface and back
//    up, ending on the screen, at the glass, back at the surface or after half a metre.
// Sits on the Mirror object at the world's origin, always active; the rays are its child (switched by the helpers), the
// spot's mesh a child of the screen (it moves with it, unscaled).
public class BucketMirror : MonoBehaviour {
    [SerializeField] private BucketController controller;
    [SerializeField] private MeshFilter spot;                                   // on the screen: its local x-z plane
    [SerializeField] private MeshFilter rays;                                   // the rays' lines, at the world's origin
    [SerializeField] private float lampHeight = 1.2f;                           // m, y where the drawn rays start
    [SerializeField] private int rayPairs = 6;
    [SerializeField] private float rayWidth = 0.0008f, rayBrightness = 0.3f;
    [SerializeField] private int spotRings = 24;
    [SerializeField] private int spotRays = 600;
    [SerializeField] private float spotGain = 0.012f;                          // brightness per √(light per area)

    private BucketLines lines;
    private Mesh spotMesh;
    private Vector3[] spotVertices;
    private Color32[] spotColors;
    private double[] intensity;
    private readonly List<Vector3> path = new List<Vector3>();
    private Camera cam;

    public BucketOptics.Spot LastSpot { get; private set; }
    public bool ShowRays { get; set; } = true;


    void Awake() {
        lines = new BucketLines(rays, "Rays");
        intensity = new double[spotRings];
        // the spot: centre + spotRings rings of 64, in the screen's x-z plane
        const int segments = 64;
        spotVertices = new Vector3[1 + spotRings * (segments + 1)];
        spotColors = new Color32[spotVertices.Length];
        var triangles = new List<int>();
        float rs = controller.ScreenRadius;
        for (int k = 1; k <= spotRings; k++) {
            float r = rs * k / spotRings;
            for (int j = 0; j <= segments; j++) {
                float a = 2 * Mathf.PI * j / segments;
                spotVertices[1 + (k - 1) * (segments + 1) + j] = new Vector3(r * Mathf.Cos(a), 0f, r * Mathf.Sin(a));
            }
        }
        int Index(int k, int j) => k == 0 ? 0 : 1 + (k - 1) * (segments + 1) + j;
        for (int j = 0; j < segments; j++) triangles.AddRange(new[] { 0, Index(1, j + 1), Index(1, j) });
        for (int k = 1; k < spotRings; k++) {
            for (int j = 0; j < segments; j++) {
                triangles.AddRange(new[] { Index(k, j), Index(k, j + 1), Index(k + 1, j) });
                triangles.AddRange(new[] { Index(k + 1, j), Index(k, j + 1), Index(k + 1, j + 1) });
            }
        }
        spotMesh = new Mesh { name = "ScreenSpot" };
        spotMesh.MarkDynamic();
        spotMesh.vertices = spotVertices;
        spotMesh.colors32 = spotColors;
        spotMesh.SetTriangles(triangles, 0);
        spotMesh.RecalculateBounds();
        spot.sharedMesh = spotMesh;
    }


    void LateUpdate() {
        BucketModel m = controller.Model;
        bool mirror = m != null && controller.Mirror;
        bool show = mirror && ShowRays;
        if (rays.gameObject.activeSelf != show) rays.gameObject.SetActive(show);
        if (!mirror) return;
        double screen = controller.ScreenHeight;
        UpdateSpot(m, screen);
        if (show) DrawRays(m, (float)screen);
    }

    private void UpdateSpot(BucketModel m, double screen) {
        LastSpot = BucketOptics.ScreenSpot(m, screen, controller.ScreenRadius, spotRays, intensity);
        const int segments = 64;
        // ring k lies between bin k − 1 and bin k: their mean (the centre: the innermost bin, the rim: the outermost)
        spotColors[0] = Brightness(intensity[0]);
        for (int k = 1; k <= spotRings; k++) {
            double light = k < spotRings ? 0.5 * (intensity[k - 1] + intensity[k]) : intensity[spotRings - 1];
            Color32 c = Brightness(light);
            for (int j = 0; j <= segments; j++) spotColors[1 + (k - 1) * (segments + 1) + j] = c;
        }
        spotMesh.colors32 = spotColors;
    }

    private Color32 Brightness(double light) => BucketLines.Grey(spotGain * Mathf.Sqrt((float)System.Math.Max(0, light)));

    private void DrawRays(BucketModel m, float screen) {
        if (cam == null) cam = Camera.main;
        BucketController.FacingPlane(cam, out Vector3 right, out _);
        Vector3 eye = cam.transform.position;
        float radius = (float)m.Radius, rs = controller.ScreenRadius, bottom = controller.LiquidBottom;
        float vertex = (float)m.CentreHeight;
        lines.Clear();
        Color32 color = BucketLines.Grey(rayBrightness);
        for (int k = 0; k < rayPairs; k++) {
            float r = rs + (radius - rs) * (k + 0.5f) / rayPairs;
            foreach (float side in new[] { -1f, 1f }) {
                float x = side * r, h = (float)m.HeightAt(r), slope = side * (float)m.SlopeAt(r);
                Vector3 hit = right * x + Vector3.up * (bottom + h);
                path.Clear();
                path.Add(right * x + Vector3.up * lampHeight);
                path.Add(hit);
                BucketOptics.Reflected(slope, out double radialD, out double upD);
                float dx = (float)radialD, dy = (float)upD;
                // where it ends: the screen, the glass, back at the surface's lowest level, or after 0.5 m
                float t = 0.5f;
                if (System.Math.Abs(dy) > 1e-6f) {
                    float ts = (screen - h) / dy;
                    if (ts > 0f && Mathf.Abs(x + ts * dx) <= rs) t = Mathf.Min(t, ts);
                    if (dy < 0f) t = Mathf.Min(t, (vertex - h) / dy);
                }
                if (Mathf.Abs(dx) > 1e-6f) {
                    float tw = ((dx > 0f ? radius : -radius) - x) / dx;
                    if (tw > 0f) t = Mathf.Min(t, tw);
                }
                path.Add(hit + (right * dx + Vector3.up * dy) * t);
                lines.Polyline(path, rayWidth, color, eye);
            }
        }
        lines.Apply();
    }
}
