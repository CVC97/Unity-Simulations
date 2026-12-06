using UnityEngine;


// The Kräfte helper (motor_plan.md §4.3): the Lorentz force F = N I ℓ × B on each of the coil's sides (red, as the
// forces on every page), the torque D about the axis (red, along it, by the right-hand rule, as on the Kreisel), and on
// the swing the force on the rod. Drawn on top (Noir/Line), from the moment the shown armature stands for. The field
// vector B (faint yellow) belongs to the Magnetfeld helper and is drawn here too, so all arrows share one place.
// A force too small to draw is not drawn (Carlo, 2026-12-06: at the idle current, ≈ 0.1 A, the arrows were 3 mm, only
// red dots under their labels): an arrow shows from `showLength` on and hides below `hideLength` (no flicker at the
// threshold, e.g. while the commutator's current pulses), its label with it. Gated by physics, as the Kreisel's cones.
public class MotorForces : MonoBehaviour {
    [SerializeField] private MotorController controller;
    [SerializeField] private Transform rotor;                                   // the armature's frame: z along the axis
    [SerializeField] private Transform pendulum;                                // the swing: the rod at (0, −leadLength, 0)
    [SerializeField] private VectorArrow3D side1, side2, torque, rodForce;
    [SerializeField] private VectorArrow3D machineField, swingField;
    [SerializeField] private float sideRadius = 0.040f;                         // m, where the arrows start (the coil's sides)
    [SerializeField] private float metresPerNewton = 0.010f;                    // the coil's sides
    [SerializeField] private float metresPerNewtonMetre = 0.15f;                // the torque
    [SerializeField] private float rodMetresPerNewton = 1.2f;                   // the swing's rod
    [SerializeField] private float showLength = 0.013f, hideLength = 0.009f;    // m; the head is 11 mm long
    [SerializeField] private float axisFront = -0.11f;                         // m, the torque arrow's start along the axis
    [SerializeField] private Vector3 machineFieldFrom = new Vector3(-0.064f, 0.14f, -0.05f), machineFieldTo = new Vector3(0.064f, 0.14f, -0.05f);
    [SerializeField] private Vector3 swingFieldTop = new Vector3(-0.034f, 0.114f, -0.02f), swingFieldBottom = new Vector3(-0.034f, 0.086f, -0.02f);

    public bool ShowForces { get; set; }
    public bool ShowField { get; set; }

    private readonly bool[] large = new bool[4];                                // side 1, side 2, torque, rod: long enough now

    void LateUpdate() {
        if (controller.Machine == null) return;
        bool machine = !controller.IsSwing;
        Show(side1, ShowForces && machine);
        Show(side2, ShowForces && machine);
        Show(torque, ShowForces && machine);
        Show(rodForce, ShowForces && !machine);
        Show(machineField, ShowField && machine);
        Show(swingField, ShowField && !machine);

        if (machine) {
            MachineParameters p = controller.Machine.Parameters;
            MotorController.Moment m = controller.Shown;
            float perSide = (float)(p.Turns * p.CoilLength) * m.CoilCurrent;   // N I ℓ, times B below
            if (ShowForces) {
                float angle = (float)controller.DisplayAngle;
                // the sides at the top (1) and the bottom (2) at φ = 0; positive current along +z in side 1
                for (int k = 0; k < 2; k++) {
                    float theta = angle + Mathf.PI / 2 + k * Mathf.PI;
                    var at = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta)) * (float)p.CoilRadius;
                    Vector2 b = controller.FieldAt(at);
                    float sign = k == 0 ? 1f : -1f;
                    var f = new Vector3(b.y, -b.x, 0f) * (perSide * sign);
                    Vector3 start = rotor.parent.TransformPoint(rotor.localPosition + (Vector3)(at / (float)p.CoilRadius * sideRadius));
                    DrawGated(k == 0 ? side1 : side2, k, start, rotor.parent.TransformVector(f * metresPerNewton));
                }
                // counter-clockwise seen from the front = towards the viewer (−z)
                Vector3 axisStart = rotor.parent.TransformPoint(rotor.localPosition + new Vector3(0f, 0f, axisFront));
                DrawGated(torque, 2, axisStart, rotor.parent.TransformVector(new Vector3(0f, 0f, -m.Torque * metresPerNewtonMetre)));
            }
            if (ShowField) {
                Transform t = rotor.parent;
                machineField.Draw(t.TransformPoint(machineFieldFrom), t.TransformVector(machineFieldTo - machineFieldFrom));
            }
        } else {
            SwingModel s = controller.Swing;
            if (ShowForces) {
                Vector3 rod = pendulum.TransformPoint(new Vector3(0f, -(float)s.Parameters.LeadLength, 0f));
                DrawGated(rodForce, 3, rod, pendulum.parent.TransformVector(new Vector3((float)s.Force * rodMetresPerNewton, 0f, 0f)));
            }
            if (ShowField) {
                Transform t = pendulum.parent;
                bool down = !controller.MagnetFlipped;                          // north pole above: the field points down
                Vector3 from = down ? swingFieldTop : swingFieldBottom, to = down ? swingFieldBottom : swingFieldTop;
                swingField.Draw(t.TransformPoint(from), t.TransformVector(to - from));
            }
        }
    }

    // a zero vector hides the arrow and, through VectorArrow3D.Visible, its label
    private void DrawGated(VectorArrow3D arrow, int index, Vector3 start, Vector3 vector) {
        float length = vector.magnitude;
        large[index] = large[index] ? length >= hideLength : length >= showLength;
        arrow.Draw(start, large[index] ? vector : Vector3.zero);
    }

    private static void Show(VectorArrow3D arrow, bool on) {
        if (arrow != null && arrow.gameObject.activeSelf != on) arrow.gameObject.SetActive(on);
    }
}
