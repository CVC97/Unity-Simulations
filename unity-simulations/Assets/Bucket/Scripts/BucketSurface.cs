using UnityEngine;


// The liquid's free surface (bucket_plan.md §4.1), the shot: a radial mesh (rings × segments) rebuilt from the model's
// h(r) whenever the profile changed, the normals from dh/dr = r ω²/g. A lit pearl grey, nearly matte (BucketInk, the
// old name), so it darkens where it tilts away from the light and shows the curve. The liquid's side (a tube of height 1, scaled to the
// rim's height) shows the column through the glass. Sits on the Surface object, under the Room at the axis, its
// origin at the liquid's bottom; axisymmetric, so it doesn't turn with the bucket.
// Cut ("Schnitt", BucketCut): only the half with local z ≥ 0 is drawn (BucketCut turns this object so that it is the
// half away from the camera), the side wall likewise, and the section face closes it: in the local x-y plane, from the
// bottom up to the profile h(|x|), facing the camera; an unlit grey a little darker than the lit surface.
[RequireComponent(typeof(MeshFilter))]
public class BucketSurface : MonoBehaviour {
    [SerializeField] private BucketController controller;
    [SerializeField] private Transform side;                                   // the liquid's side wall: y 0 … 1, scaled
    [SerializeField] private int rings = 64;
    [SerializeField] private int segments = 128;                                // even: the cut takes the first half
    [SerializeField] private MeshFilter section;                                // the cut face, shown while cut
    [SerializeField] private Mesh sideWhole, sideHalf;

    private Mesh mesh;
    private Vector3[] vertices, normals;
    private float[] cos, sin;
    private double lastTime = -1;
    private int lastRun = -1;
    private int[] trianglesWhole, trianglesHalf;
    private bool cut;
    private Mesh sectionMesh;
    private Vector3[] sectionVertices;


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
        trianglesWhole = triangles;
        // the half: the first segments / 2 sectors of every ring (angles 0 … π, i.e. z ≥ 0)
        var half = new System.Collections.Generic.List<int>(triangles.Length / 2 + 6);
        for (int j = 0; j < segments / 2; j++) half.AddRange(new[] { 0, Index(1, j + 1), Index(1, j) });
        for (int k = 1; k < rings; k++) {
            for (int j = 0; j < segments / 2; j++) {
                int innerA = Index(k, j), innerB = Index(k, j + 1), outerA = Index(k + 1, j), outerB = Index(k + 1, j + 1);
                half.AddRange(new[] { innerA, innerB, outerA, outerA, innerB, outerB });
            }
        }
        trianglesHalf = half.ToArray();

        // the section: columns at x = −R … R (2 rings + 1), each a bottom and a top vertex; front faces towards −z
        sectionMesh = new Mesh { name = "LiquidSection" };
        sectionMesh.MarkDynamic();
        int columns = 2 * rings + 1;
        sectionVertices = new Vector3[2 * columns];
        var sectionNormals = new Vector3[2 * columns];
        for (int i = 0; i < sectionNormals.Length; i++) sectionNormals[i] = Vector3.back;
        var sectionTriangles = new int[6 * (columns - 1)];
        for (int c = 0, t2 = 0; c < columns - 1; c++) {
            int b0 = 2 * c, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
            sectionTriangles[t2++] = b0; sectionTriangles[t2++] = t0; sectionTriangles[t2++] = t1;
            sectionTriangles[t2++] = b0; sectionTriangles[t2++] = t1; sectionTriangles[t2++] = b1;
        }
        sectionMesh.vertices = sectionVertices;
        sectionMesh.normals = sectionNormals;
        sectionMesh.triangles = sectionTriangles;
        if (section != null) {
            section.sharedMesh = sectionMesh;
            section.gameObject.SetActive(false);
        }
    }

    // Schnitt on or off (BucketCut); takes effect at once, also while paused
    public void SetCut(bool on) {
        if (mesh == null || cut == on) return;
        cut = on;
        mesh.triangles = on ? trianglesHalf : trianglesWhole;
        if (side != null) {
            Mesh m = on ? sideHalf : sideWhole;
            if (m != null) side.GetComponent<MeshFilter>().sharedMesh = m;
        }
        if (section != null) section.gameObject.SetActive(on);
        lastTime = -1;                                                          // rebuild the section now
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
        if (cut && section != null) {
            for (int c = 0; c <= 2 * rings; c++) {
                float x = radius * (c - rings) / rings;
                sectionVertices[2 * c] = new Vector3(x, 0f, 0f);
                sectionVertices[2 * c + 1] = new Vector3(x, vertices[c == rings ? 0 : Index(Mathf.Abs(c - rings), 0)].y, 0f);
            }
            sectionMesh.vertices = sectionVertices;
            sectionMesh.RecalculateBounds();
        }
        if (side != null) side.localScale = new Vector3(1f, Mathf.Max(0.001f, (float)m.RimHeight), 1f);
    }
}
