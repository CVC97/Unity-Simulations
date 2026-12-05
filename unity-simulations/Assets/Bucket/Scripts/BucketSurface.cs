using UnityEngine;


// The liquid's free surface (bucket_plan.md §4.1), the shot: a radial mesh (rings × segments) rebuilt from the model's
// h(r) whenever the profile changed, the normals from dh/dr = r ω²/g. Dark and very glossy (BucketInk), so the spot
// and the studio reflection mirror in it and open up as it curves. The liquid's side (a tube of height 1, scaled to the
// rim's height) shows the column through the glass. Sits on the Surface object, under the Room at the axis, its
// origin at the liquid's bottom; axisymmetric, so it doesn't turn with the bucket.
[RequireComponent(typeof(MeshFilter))]
public class BucketSurface : MonoBehaviour {
    [SerializeField] private BucketController controller;
    [SerializeField] private Transform side;                                   // the liquid's side wall: y 0 … 1, scaled
    [SerializeField] private int rings = 64;
    [SerializeField] private int segments = 128;

    private Mesh mesh;
    private Vector3[] vertices, normals;
    private float[] cos, sin;
    private double lastTime = -1;
    private int lastRun = -1;


    void Awake() {
        mesh = new Mesh { name = "LiquidSurface" };
        mesh.MarkDynamic();
        int count = 1 + rings * (segments + 1);
        vertices = new Vector3[count];
        normals = new Vector3[count];
        cos = new float[segments + 1];
        sin = new float[segments + 1];
        for (int j = 0; j <= segments; j++) {
            float a = 2 * Mathf.PI * j / segments;
            cos[j] = Mathf.Cos(a);
            sin[j] = Mathf.Sin(a);
        }
        // the centre, then ring k (1 … rings) at radius R k / rings; seen from above, front faces wind clockwise
        var triangles = new int[3 * segments + 6 * segments * (rings - 1)];
        int t = 0;
        for (int j = 0; j < segments; j++) {
            triangles[t++] = 0;
            triangles[t++] = Index(1, j + 1);
            triangles[t++] = Index(1, j);
        }
        for (int k = 1; k < rings; k++) {
            for (int j = 0; j < segments; j++) {
                int innerA = Index(k, j), innerB = Index(k, j + 1), outerA = Index(k + 1, j), outerB = Index(k + 1, j + 1);
                triangles[t++] = innerA; triangles[t++] = innerB; triangles[t++] = outerA;
                triangles[t++] = outerA; triangles[t++] = innerB; triangles[t++] = outerB;
            }
        }
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.triangles = triangles;
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    private int Index(int ring, int segment) => 1 + (ring - 1) * (segments + 1) + segment;


    void LateUpdate() {
        BucketModel m = controller.Model;
        if (m == null) return;
        if (m.Time == lastTime && controller.Run == lastRun) return;            // unchanged (paused, or between steps)
        lastTime = m.Time;
        lastRun = controller.Run;

        float radius = (float)m.Radius;
        vertices[0] = new Vector3(0f, (float)m.CentreHeight, 0f);
        normals[0] = Vector3.up;
        for (int k = 1; k <= rings; k++) {
            float r = radius * k / rings;
            float h = (float)m.HeightAt(r), slope = (float)m.SlopeAt(r);
            float norm = 1f / Mathf.Sqrt(1f + slope * slope);
            for (int j = 0; j <= segments; j++) {
                int i = Index(k, j);
                vertices[i] = new Vector3(r * cos[j], h, r * sin[j]);
                normals[i] = new Vector3(-slope * cos[j] * norm, norm, -slope * sin[j] * norm);
            }
        }
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.RecalculateBounds();
        if (side != null) side.localScale = new Vector3(1f, Mathf.Max(0.001f, (float)m.RimHeight), 1f);
    }
}
