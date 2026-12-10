using System.Collections.Generic;
using UnityEngine;


// The Energie helper (cradle_plan.md §4.5): under each ball's hook a bar of its kinetic energy (white) on its potential
// energy (grey); between the hooks a thin bar of the elastic energy stored in that contact (red, as the forces); at the
// right the total, stacked the same way, with a tick at the release's energy, so what the impacts dissipated shows as
// the gap below it. In the Zeitlupe the energy goes into a contact and comes out on the other side.
// One scale per run: the release's energy is `fullHeight` tall. Flat quads in the row's plane, in front of the balls,
// drawn on top (Noir/Line, opaque, vertex colours). Sits on an object under the Cradle at identity: local coordinates
// are the Cradle's.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class CradleEnergyBars : MonoBehaviour {
    [SerializeField] private CradleController controller;
    [SerializeField] private float baseHeight = 0.034f;                         // m, the bars' foot (on the base plate)
    [SerializeField] private float fullHeight = 0.065f;                         // m, the release's energy
    [SerializeField] private float z = -0.03f;                                  // m, in front of the balls
    [SerializeField] private float barWidth = 0.014f, contactWidth = 0.006f;
    [SerializeField] private float totalOffset = 0.07f;                         // m right of the last hook
    [SerializeField] private Color kinetic = new Color(0.95f, 0.95f, 0.95f);
    [SerializeField] private Color potential = new Color(0.38f, 0.39f, 0.41f);
    [SerializeField] private Color elastic = new Color(0.88f, 0.1f, 0.18f);
    [SerializeField] private Color frame = new Color(0.25f, 0.25f, 0.26f);

    public bool Show { get; set; }

    private Mesh mesh;
    private MeshRenderer meshRenderer;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<int> triangles = new List<int>();

    void Awake() {
        mesh = new Mesh { name = "EnergyBars" };
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        meshRenderer = GetComponent<MeshRenderer>();
    }

    void LateUpdate() {
        CradleModel m = controller.Model;
        meshRenderer.enabled = Show && m != null;
        if (!meshRenderer.enabled) return;
        double e0 = System.Math.Max(1e-6, m.LiftedEnergy());
        float scale = fullHeight / (float)e0;
        vertices.Clear();
        colors.Clear();
        triangles.Clear();
        double kSum = 0, pSum = 0, eSum = 0;
        for (int i = 0; i < m.N; i++) {
            double k = m.KineticEnergy(i), p = m.PotentialEnergy(i);
            kSum += k;
            pSum += p;
            float x = (float)m.PivotX[i];
            Stack(x, barWidth, (float)p * scale, (float)k * scale, 0f);
        }
        for (int k = 0; k < m.Pairs; k++) {
            double e = m.ElasticEnergy(k);
            eSum += e;
            float x = 0.5f * (float)(m.PivotX[k] + m.PivotX[k + 1]);
            if (e > 0) Rect(x - contactWidth / 2, baseHeight, x + contactWidth / 2, baseHeight + (float)e * scale, elastic);
        }
        // the total: potential, kinetic, elastic, and a tick at the release's energy
        float xt = (float)m.PivotX[m.N - 1] + totalOffset;
        Stack(xt, barWidth, (float)pSum * scale, (float)kSum * scale, (float)eSum * scale);
        Rect(xt - barWidth / 2 - 0.003f, baseHeight + fullHeight - 0.0004f, xt + barWidth / 2 + 0.003f, baseHeight + fullHeight + 0.0004f, kinetic);
        Rect(xt - barWidth / 2 - 0.0006f, baseHeight - 0.0006f, xt + barWidth / 2 + 0.0006f, baseHeight, frame);

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
    }

    private void Stack(float x, float width, float p, float k, float e) {
        float y = baseHeight;
        float x0 = x - width / 2, x1 = x + width / 2;
        if (p > 1e-5f) { Rect(x0, y, x1, y + p, potential); y += p; }
        if (k > 1e-5f) { Rect(x0, y, x1, y + k, kinetic); y += k; }
        if (e > 1e-5f) Rect(x0, y, x1, y + e, elastic);
        // a thin foot, so an empty bar still shows where it stands
        Rect(x0, baseHeight - 0.0006f, x1, baseHeight, frame);
    }

    private void Rect(float x0, float y0, float x1, float y1, Color c) {
        int i = vertices.Count;
        vertices.Add(new Vector3(x0, y0, z));
        vertices.Add(new Vector3(x0, y1, z));
        vertices.Add(new Vector3(x1, y1, z));
        vertices.Add(new Vector3(x1, y0, z));
        for (int q = 0; q < 4; q++) colors.Add(c);
        triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
        triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 3);
    }
}
