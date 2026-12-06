using System.Collections.Generic;
using UnityEngine;


// Abstrahlcharakteristik: the far field's power pattern about the transmitter, r(θ) ∝ sin²θ for the Hertzian dipole,
// [cos(π/2 cos θ) / sin θ]² for λ/2 (Antenna.Pattern): a faint surface of revolution (Noir/LightShaft: it fades at its
// silhouette, so the "doughnut" reads as a volume) and its outline in the bench's vertical plane (Noir/Line). The
// surface is rebuilt when the antenna changes, the outline (ribbons facing the eye) every frame.
public class DipolePattern : MonoBehaviour {
    [SerializeField] private DipoleController controller;
    [SerializeField] private MeshFilter surface;
    [SerializeField] private MeshFilter outline;
    [SerializeField] private float radius = 0.5f;                               // m on the equator
    [SerializeField] private float outlineWidth = 0.002f;
    [SerializeField] private Color32 outlineColor = new Color32(150, 152, 156, 255);

    private Mesh surfaceMesh;
    private DipoleLines lines;
    private Antenna built;
    private Camera cam;
    private readonly List<Vector3> curve = new List<Vector3>();

    void Awake() {
        surfaceMesh = new Mesh { name = "PatternSurface" };
        surface.sharedMesh = surfaceMesh;
        lines = new DipoleLines(outline, "PatternOutline");
        cam = Camera.main;
    }

    void LateUpdate() {
        Antenna a = controller.Transmitter;
        if (a == null) return;
        Vector3 c = controller.TransmitterCentre;
        surface.transform.position = c;
        if (a != built) {
            Build(a);
            built = a;
        }
        if (cam == null) cam = Camera.main;
        Vector3 eye = cam != null ? cam.transform.position : c + new Vector3(0f, 0.5f, -3f);
        curve.Clear();
        for (int i = 0; i <= 240; i++) {
            float t = 2 * Mathf.PI * i / 240;
            float r = radius * (float)a.Pattern(System.Math.Acos(Mathf.Cos(t)));   // θ from the axis (up)
            curve.Add(c + new Vector3(r * Mathf.Sin(t), r * Mathf.Cos(t), 0f));
        }
        lines.Clear();
        lines.Polyline(curve, outlineWidth, outlineColor, eye);
        lines.Apply();
    }

    private void Build(Antenna a) {
        const int rings = 72, sectors = 96;
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var tri = new List<int>();
        for (int i = 0; i <= rings; i++) {
            double theta = System.Math.PI * i / rings;
            float r = radius * (float)a.Pattern(theta);
            float y = r * Mathf.Cos((float)theta), rho = r * Mathf.Sin((float)theta);
            for (int j = 0; j <= sectors; j++) {
                float phi = 2 * Mathf.PI * j / sectors;
                v.Add(new Vector3(rho * Mathf.Cos(phi), y, rho * Mathf.Sin(phi)));
                uv.Add(new Vector2((float)j / sectors, 1f));                    // v = 1: no fade along the shaft
            }
        }
        for (int i = 0; i < rings; i++) {
            for (int j = 0; j < sectors; j++) {
                int p = i * (sectors + 1) + j, q = p + sectors + 1;
                tri.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 });
            }
        }
        surfaceMesh.Clear();
        surfaceMesh.SetVertices(v);
        surfaceMesh.SetUVs(0, uv);
        surfaceMesh.SetTriangles(tri, 0);
        surfaceMesh.RecalculateNormals();
        surfaceMesh.RecalculateBounds();
    }
}
