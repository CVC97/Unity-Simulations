using TMPro;
using UnityEngine;


// Helper Energiefluss: the first law as three flat arrows, widths ∝ power (a Sankey picture of Q_H = W + |Q_C|):
//   Q_H at the head (into the gas while it runs as an engine or a refrigerator; out of it in the heat pump),
//   Q_C at the cooling jacket, W between the cylinder and the flywheel (out of the gas in the engine, into it driven).
// All three from the last full turn × its frequency, smoothed; signs give the direction (into the gas: the tip at the
// apparatus). Each arrow lies in the plane facing the camera, drawn additively in its colour; its label at the tail.
// Sits on the energy root; the arrows are its children (MeshFilter + MeshRenderer each), anchors in world space.
public class EnergyFlow : MonoBehaviour {
    [System.Serializable]
    public class Arrow {
        public MeshFilter mesh;
        public Transform anchor;                                                // where it meets the apparatus
        public Vector3 outward = Vector3.left;                                  // engine space: from the anchor away
        public TextMeshPro label;
        [HideInInspector] public float power;                                   // W into the gas, smoothed
    }

    [SerializeField] private StirlingController controller;
    [SerializeField] private Arrow hot = new Arrow(), cold = new Arrow(), work = new Arrow();
    // smaller than first (Carlo's screenshots, 2026-11-28: the arrows competed with the engine)
    [SerializeField] private float length = 0.07f;                              // m
    [SerializeField] private float metresPerWatt = 1.5e-4f;                     // width
    [SerializeField] private float minWidth = 0.0012f;
    [SerializeField] private float hideBelowWatts = 0.2f;
    [SerializeField] private float smoothing = 0.4f;                            // s of real time
    [SerializeField] private float labelGap = 0.012f;

    private Transform cam;


    void Awake() {
        cam = Camera.main.transform;
        foreach (Arrow a in new[] { hot, cold, work }) {
            var m = new Mesh { name = "FlowArrow" };
            m.MarkDynamic();
            a.mesh.sharedMesh = m;
        }
    }

    void OnDisable() {
        foreach (Arrow a in new[] { hot, cold, work }) a.power = 0f;
    }


    void LateUpdate() {
        double qh = 0, qc = 0, w = 0;
        if (controller.TryGetTurn(out StirlingModel.Turn t)) {
            double f = t.Frequency;
            qh = t.HeatHot * f;
            qc = t.HeatCold * f;
            w = -t.Work * f;                                                    // into the gas
        }
        float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / smoothing);
        Draw(hot, (float)qh, k);
        Draw(cold, (float)qc, k);
        Draw(work, (float)w, k);
    }


    private void Draw(Arrow a, float target, float k) {
        a.power = Mathf.Lerp(a.power, target, k);
        float magnitude = Mathf.Abs(a.power);
        bool visible = magnitude >= hideBelowWatts;
        a.mesh.GetComponent<MeshRenderer>().enabled = visible;
        if (a.label != null) a.label.enabled = visible && a.label.gameObject.activeInHierarchy;
        if (!visible) return;

        Vector3 apparatus = a.anchor.position;
        Vector3 outward = transform.TransformDirection(a.outward).normalized;
        Vector3 far = apparatus + outward * length;
        bool into = a.power > 0;                                                // into the gas: towards the apparatus
        Vector3 tail = into ? far : apparatus, tip = into ? apparatus : far;
        float width = Mathf.Max(minWidth, magnitude * metresPerWatt);

        Vector3 dir = (tip - tail).normalized;
        Vector3 toCamera = (cam.position - 0.5f * (tail + tip)).normalized;
        Vector3 side = Vector3.Cross(dir, toCamera).normalized;
        float headLength = Mathf.Min(0.45f * length, 0.012f + 0.9f * width);
        float headWidth = 1.8f * width + 0.006f;
        Vector3 neck = tip - dir * headLength;

        Transform frame = a.mesh.transform;
        Vector3 L(Vector3 world) => frame.InverseTransformPoint(world);
        var vertices = new[] {
            L(tail - side * width / 2), L(tail + side * width / 2), L(neck + side * width / 2), L(neck - side * width / 2),
            L(neck - side * headWidth / 2), L(neck + side * headWidth / 2), L(tip),
        };
        // the shaft brighter towards the tip: alpha from the vertex colour (additive)
        var colors = new[] {
            new Color(1, 1, 1, 0.35f), new Color(1, 1, 1, 0.35f), Color.white, Color.white, Color.white, Color.white, Color.white,
        };
        Mesh mesh = a.mesh.sharedMesh;
        mesh.Clear();
        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6 };
        mesh.RecalculateBounds();

        if (a.label != null && a.label.enabled) {
            a.label.transform.position = far + outward * labelGap;
            a.label.transform.rotation = cam.rotation;
        }
    }
}
