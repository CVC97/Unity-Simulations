using System.Collections.Generic;
using UnityEngine;


// The Magnetfeld helper's lines (motor_plan.md §4.4): closed loops through the magnet's circuit, faint yellow and drawn
// on top, with small marks for the direction: out of the north pole, across the gap into the south pole, back through
// the magnet. In the machine they cross the air gap radially into the armature (curved pole shoes) or straight across
// (flat poles, the uniform field); on the swing they cross the gap where the rod hangs. A schematic, in the plane of
// the magnet's front face (the machine) or its middle (the swing); rebuilt every frame (the ribbons face the eye).
[RequireComponent(typeof(MeshFilter))]
public class MotorFieldLines : MonoBehaviour {
    [SerializeField] private MotorController controller;
    [SerializeField] private Transform machineFrame, swingFrame;                // the apparatus' roots
    [SerializeField] private float machinePlaneZ = -0.047f;
    [SerializeField] private float swingGapY = 0.10f;
    [SerializeField] private float lineWidth = 0.0009f;
    [SerializeField] private Color color = new Color(1f, 0.85f, 0.05f, 1f);
    [SerializeField] private float brightness = 0.45f;

    private MotorLines lines;
    private Transform cam;
    private readonly List<Vector3> loop = new List<Vector3>();

    void Awake() {
        lines = new MotorLines(GetComponent<MeshFilter>(), "FieldLines");
        cam = Camera.main.transform;
    }

    void LateUpdate() {
        if (controller.Machine == null) return;
        lines.Clear();
        Color32 c = color * brightness;
        Vector3 eye = transform.InverseTransformPoint(cam.position);
        if (controller.IsSwing) SwingLines(c, eye); else MachineLines(c, eye);
        lines.Apply();
    }

    // the machine: five loops, nested; up the north leg (left), across the gap, down the south leg, back through the yoke
    private void MachineLines(Color32 c, Vector3 eye) {
        float axis = controller.AxisHeight;
        bool radial = controller.Field == MotorField.Radial;
        for (int k = 0; k < 5; k++) {
            float u = (k - 2) / 2f;                                             // −1 (the lowest through the gap) … 1
            float legX = 0.0815f + 0.008f * u;                                  // nested: the lowest loop innermost
            float yokeY = 0.0375f - 0.008f * u;
            loop.Clear();
            Add(-legX, yokeY);
            Add(-legX, axis + 0.006f * u);
            if (radial) {
                float a = 0.55f * u;                                            // rad from the horizontal
                Add(-0.058f * Mathf.Cos(a), axis + 0.058f * Mathf.Sin(a));
                Add(-0.036f * Mathf.Cos(a), axis + 0.036f * Mathf.Sin(a));
                Add(0.036f * Mathf.Cos(a), axis + 0.036f * Mathf.Sin(a));
                Add(0.058f * Mathf.Cos(a), axis + 0.058f * Mathf.Sin(a));
            } else {
                float y = axis + 0.03f * u;
                Add(-0.060f, y);
                Add(0.060f, y);
            }
            Add(legX, axis + 0.006f * u);
            Add(legX, yokeY);
            Add(-legX, yokeY);
            Draw(machineFrame, c, eye);
        }
    }

    private void Add(float x, float y) => loop.Add(new Vector3(x, y, machinePlaneZ));

    // the swing: three loops in the magnet's middle plane: down (or up) across the gap, back through the legs and
    // the yoke on the right
    private void SwingLines(Color32 c, Vector3 eye) {
        bool down = !controller.MagnetFlipped;
        for (int k = 0; k < 3; k++) {
            float x = -0.03f + 0.03f * k;
            float inner = 0.020f, outer = 0.048f - 0.006f * k;                // through the plates, back along the legs
            float yokeX = 0.117f - 0.006f * k;
            loop.Clear();
            // north above: down across the gap, along the lower leg to the yoke, up, back along the upper leg
            loop.Add(new Vector3(x, swingGapY + inner, 0f));
            loop.Add(new Vector3(x, swingGapY - inner, 0f));
            loop.Add(new Vector3(x, swingGapY - outer, 0f));
            loop.Add(new Vector3(yokeX, swingGapY - outer, 0f));
            loop.Add(new Vector3(yokeX, swingGapY + outer, 0f));
            loop.Add(new Vector3(x, swingGapY + outer, 0f));
            loop.Add(new Vector3(x, swingGapY + inner, 0f));
            if (!down) loop.Reverse();
            Draw(swingFrame, c, eye);
        }
    }

    // the loop (in the frame's local space) into this object's mesh, with a direction mark on each long piece
    private void Draw(Transform frame, Color32 c, Vector3 eye) {
        for (int i = 0; i < loop.Count; i++) loop[i] = transform.InverseTransformPoint(frame.TransformPoint(loop[i]));
        lines.Polyline(loop, lineWidth, c, eye);
        for (int i = 0; i + 1 < loop.Count; i++) {
            Vector3 a = loop[i], b = loop[i + 1];
            float length = Vector3.Distance(a, b);
            if (length < 0.02f) continue;
            Vector3 mid = (a + b) / 2, dir = (b - a) / length;
            Vector3 across = Vector3.Cross(dir, eye - mid).normalized;
            const float size = 0.004f;
            lines.Segment(mid, mid - dir * size + across * size * 0.8f, lineWidth, c, eye);
            lines.Segment(mid, mid - dir * size - across * size * 0.8f, lineWidth, c, eye);
        }
    }
}
