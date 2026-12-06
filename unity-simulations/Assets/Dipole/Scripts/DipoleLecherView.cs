using System.Collections.Generic;
using UnityEngine;
using Complex = System.Numerics.Complex;


// Spannung und Strom on the Lecher line (dipole_plan.md §4.3): over the wires, in one strip, the voltage across them
// (white) and the current in them (copper, as on the Elektromotor's oscilloscope), each as its envelope (dashed, ± the
// amplitude: the standing wave's nodes and antinodes) and its value now (solid, moving within the envelope). The
// current is drawn as Z₀ I, so both share one scale and a travelling wave would show them equal. Built into one mesh
// every frame (DipoleLines, Noir/Line additive).
public class DipoleLecherView : MonoBehaviour {
    [SerializeField] private DipoleController controller;
    [SerializeField] private MeshFilter filter;
    [SerializeField] private float wireY = 0.9f;                                // world y of the wires
    [SerializeField] private float lift = 0.1f;                                 // the strip's middle above the wires
    [SerializeField] private float amplitude = 0.055f;                          // m for the largest voltage on the line
    [SerializeField] private float width = 0.0022f, envelopeWidth = 0.0013f;
    [SerializeField] private Color32 voltageColor = new Color32(240, 242, 245, 255);
    [SerializeField] private Color32 currentColor = new Color32(255, 140, 77, 255);
    [SerializeField] private float envelopeShare = 0.45f;                       // the envelopes' brightness
    [SerializeField] private int samples = 240;

    private DipoleLines lines;
    private Camera cam;
    private readonly List<Vector3> upperV = new List<Vector3>(), lowerV = new List<Vector3>(), nowV = new List<Vector3>();
    private readonly List<Vector3> upperI = new List<Vector3>(), lowerI = new List<Vector3>(), nowI = new List<Vector3>();

    void Awake() {
        lines = new DipoleLines(filter, "LecherCurves");
        cam = Camera.main;
    }

    void LateUpdate() {
        LecherLine line = controller.Line;
        if (line == null) return;
        if (cam == null) cam = Camera.main;
        Vector3 eye = cam != null ? cam.transform.position : new Vector3(0f, 2f, -3f);
        double length = line.Length, vMax = line.MaxVoltage(), z0 = line.Impedance;
        double level = controller.TransmitterLevel;
        Complex rotation = Complex.Exp(-2 * System.Math.PI * Complex.ImaginaryOne * controller.Tau);
        float x0 = controller.LecherStartX, y0 = wireY + lift;

        foreach (List<Vector3> list in new[] { upperV, lowerV, nowV, upperI, lowerI, nowI }) list.Clear();
        for (int i = 0; i <= samples; i++) {
            double s = length * i / samples;
            Complex v = line.Voltage(s) / vMax, c = line.Current(s) * z0 / vMax;
            float x = x0 + (float)s;
            float ev = amplitude * (float)(v.Magnitude * level), ec = amplitude * (float)(c.Magnitude * level);
            upperV.Add(new Vector3(x, y0 + ev, 0f));
            lowerV.Add(new Vector3(x, y0 - ev, 0f));
            upperI.Add(new Vector3(x, y0 + ec, 0f));
            lowerI.Add(new Vector3(x, y0 - ec, 0f));
            nowV.Add(new Vector3(x, y0 + amplitude * (float)((v * rotation).Real * level), 0f));
            nowI.Add(new Vector3(x, y0 + amplitude * (float)((c * rotation).Real * level), 0f));
        }

        lines.Clear();
        Color32 dimV = Scale(voltageColor, envelopeShare), dimI = Scale(currentColor, envelopeShare);
        lines.Polyline(upperV, envelopeWidth, dimV, eye, 0.008f, 0.006f);
        lines.Polyline(lowerV, envelopeWidth, dimV, eye, 0.008f, 0.006f);
        lines.Polyline(upperI, envelopeWidth, dimI, eye, 0.008f, 0.006f);
        lines.Polyline(lowerI, envelopeWidth, dimI, eye, 0.008f, 0.006f);
        lines.Polyline(nowI, width, currentColor, eye);
        lines.Polyline(nowV, width, voltageColor, eye);
        // the strip's zero line, faint
        lines.Segment(new Vector3(x0, y0, 0f), new Vector3(x0 + (float)length, y0, 0f), 0.0008f, DipoleLines.Grey(0.18f), eye);
        lines.Apply();
    }

    private static Color32 Scale(Color32 c, float s) =>
        new Color32((byte)(c.r * s), (byte)(c.g * s), (byte)(c.b * s), c.a);
}
