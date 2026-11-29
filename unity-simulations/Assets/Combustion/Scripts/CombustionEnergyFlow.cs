using TMPro;
using UnityEngine;


// Helper Energiefluss: the energy balance of the last cycle as four flat arrows, widths ∝ power (a Sankey picture):
//   Q_B the fuel's heating value, into the cylinder at the head;  W the indicated work, out to the flywheel;
//   Q_W the heat through the wall, out of the head's fins;  Q_A the exhaust (its enthalpy and any unburnt fuel), out
//   of the exhaust pipe. Q_B = W + Q_W + Q_A per cycle (CombustionModelTests.EnergyIsKeptPerCycle).
// From the last full cycle × its frequency, smoothed. Each arrow lies in the plane facing the camera, additive in its
// colour; its label at the tail. Modelled on the Stirling-Motor's EnergyFlow.
public class CombustionEnergyFlow : MonoBehaviour {
    [System.Serializable]
    public class Arrow {
        public MeshFilter mesh;
        public Transform anchor;                                                // where it meets the apparatus
        public Vector3 outward = Vector3.left;                                  // engine space: from the anchor away
        public bool inward;                                                     // drawn towards the anchor
        public TextMeshPro label;
        [HideInInspector] public float power;                                   // W, smoothed
    }

    [SerializeField] private CombustionController controller;
    [SerializeField] private Arrow fuel = new Arrow(), work = new Arrow(), wall = new Arrow(), exhaust = new Arrow();
    [SerializeField] private float length = 0.08f;                              // m
    [SerializeField] private float metresPerWatt = 1.1e-6f;                     // width: 20 kW of fuel ≈ 22 mm
    [SerializeField] private float minWidth = 0.0012f;
    [SerializeField] private float hideBelowWatts = 20f;
    [SerializeField] private float smoothing = 0.4f;                            // s of real time
    [SerializeField] private float labelGap = 0.012f;

    private Transform cam;


    void Awake() {
        cam = Camera.main.transform;
        foreach (Arrow a in new[] { fuel, work, wall, exhaust }) {
            var m = new Mesh { name = "FlowArrow" };
            m.MarkDynamic();
            a.mesh.sharedMesh = m;
        }
    }

    void OnDisable() {
        foreach (Arrow a in new[] { fuel, work, wall, exhaust }) a.power = 0f;
    }


    void LateUpdate() {
        double qb = 0, w = 0, qw = 0, qa = 0;
        if (controller.TryGetCycle(out CombustionModel.Cycle c)) {
            double f = c.Frequency;
            qb = c.FuelEnergy * f;
            w = c.Work * f;
            qw = c.WallHeat * f;
            qa = c.ExhaustLoss * f;
        }
        float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / smoothing);
        Draw(fuel, (float)qb, k);
        Draw(work, (float)w, k);
        Draw(wall, (float)qw, k);
        Draw(exhaust, (float)qa, k);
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
        // negative work (motored): the arrow turns round, the machine does the work
        bool into = a.inward ^ (a.power < 0);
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
