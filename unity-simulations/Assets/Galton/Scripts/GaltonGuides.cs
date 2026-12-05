using System.Collections.Generic;
using UnityEngine;


// The helpers drawn on the glass (galton_plan.md §4.3, §4.5), rebuilt every frame into one mesh (GaltonLines, Noir/Line,
// additive):
//   Verteilung    the binomial distribution as a tick in every bin at the height its count will reach (a prediction the
//                 pile grows into: for all the balls in the hopper at the start; in the sample tab for one sample), its
//                 normal approximation dashed; in the sample tab also the means' Gauss curve over the beads, for the
//                 samples so far. With real collisions the binomial for p = ½, to compare.
//   Streuung      ± √(N p_k (1 − p_k)) about each bin's expectation: how far a count may scatter
//   Mittelwert    under the bins: the measured mean (red) with ± σ, the expected n p ± √(n p q) (grey); in the sample tab
//   und σ         on the rail the means' mean ± their scatter against σ/√N
public class GaltonGuides : MonoBehaviour {
    [SerializeField] private GaltonController controller;
    [SerializeField] private float width = 0.0007f;
    [SerializeField] private float z = -0.0047f;                               // just in front of the glass

    public bool ShowCurve, ShowStats, ShowErrors;

    private static readonly Color32 Red = new Color32(224, 25, 47, 255);
    private GaltonLines lines;
    private readonly List<Vector2> points = new List<Vector2>();


    void Awake() {
        lines = new GaltonLines(GetComponent<MeshFilter>(), "Guides", z);
    }

    void LateUpdate() {
        lines.Clear();
        GaltonMachine m = controller.Machine;
        if (m != null && !controller.Flipping) {
            if (ShowCurve) Curve(m);
            if (ShowErrors) Errors(m);
            if (ShowStats) Stats(m);
        }
        lines.Apply();
    }

    // the balls the bins will hold at the end: all of the hopper's, or one sample
    private static int Expected(GaltonMachine m) => m.Settings.SampleMode ? m.Settings.SampleSize : m.Total;

    private static float X(GaltonMachine m, double k) => (float)((k - m.Board.Rows / 2.0) * GaltonGeometry.Spacing);
    private static float Level(double count) => (float)GaltonGeometry.PileTop(count);

    private void Curve(GaltonMachine m) {
        int n = m.Board.Rows, total = Expected(m);
        GaltonTally tally = m.Tally;
        float inner = (float)((GaltonGeometry.Spacing - GaltonGeometry.WallThickness) / 2 - 0.0008);
        Color32 tick = GaltonLines.Grey(0.95f), dashed = GaltonLines.Grey(0.55f);
        for (int k = 0; k <= n; k++) {
            double e = tally.ExpectedCount(k, total);
            if (e < 0.05) continue;
            float x = X(m, k), y = Level(e);
            lines.Segment(new Vector2(x - inner, y), new Vector2(x + inner, y), width * 1.4f, tick);
        }
        // the normal approximation, a smooth dashed curve across the bins, where it rises above the floor
        points.Clear();
        double sd = tally.ExpectedSd, mean = tally.ExpectedMean;
        double from = System.Math.Max(-0.5, mean - 4.5 * sd), to = System.Math.Min(n + 0.5, mean + 4.5 * sd);
        for (int i = 0; i <= 160; i++) {
            double k = from + (to - from) * i / 160;
            points.Add(new Vector2(X(m, k), Level(tally.NormalCount(k, total))));
        }
        lines.Polyline(points, width, dashed, 0.003f, 0.002f);

        // the means' distribution over the rail (magnified), for the samples so far: S · (column width in k) · φ(z)/σ_m
        // beads high
        if (m.Settings.SampleMode && m.Samples.Count > 0) {
            double sm = sd / System.Math.Sqrt(m.Settings.SampleSize);
            double columnK = GaltonGeometry.BeadDiameter / (GaltonGeometry.Spacing * GaltonGeometry.RailMagnification);
            points.Clear();
            double a = mean - 4 * sm, b = mean + 4 * sm;
            for (int i = 0; i <= 120; i++) {
                double k = a + (b - a) * i / 120, zz = (k - mean) / sm;
                double beads = m.Samples.Count * columnK * System.Math.Exp(-0.5 * zz * zz) / (sm * System.Math.Sqrt(2 * System.Math.PI));
                points.Add(new Vector2((float)m.RailX(k), (float)(GaltonGeometry.RailY + beads * GaltonGeometry.BeadDiameter)));
            }
            lines.Polyline(points, width, tick);
        }
    }

    private void Errors(GaltonMachine m) {
        int n = m.Board.Rows, total = Expected(m);
        Color32 c = GaltonLines.Grey(0.7f);
        float cap = 0.0022f;
        for (int k = 0; k <= n; k++) {
            double e = m.Tally.ExpectedCount(k, total);
            if (e < 0.5) continue;
            double s = m.Tally.ExpectedScatter(k, total);
            float x = X(m, k), lo = Level(System.Math.Max(0, e - s)), hi = Level(e + s);
            lines.Segment(new Vector2(x, lo), new Vector2(x, hi), width, c);
            lines.Segment(new Vector2(x - cap, lo), new Vector2(x + cap, lo), width, c);
            lines.Segment(new Vector2(x - cap, hi), new Vector2(x + cap, hi), width, c);
        }
    }

    private void Stats(GaltonMachine m) {
        GaltonTally tally = m.Tally;
        // under the bins, over the slide
        float yMid = (float)(GaltonGeometry.SlideBottom + GaltonGeometry.SlideHeight / 2);
        System.Func<double, float> bins = k => X(m, k);
        Bracket(bins, tally.ExpectedMean, tally.ExpectedSd, yMid - 0.004f, 0.0035f, GaltonLines.Grey(0.6f));
        if (tally.N > 1) Bracket(bins, tally.Mean, tally.StandardDeviation, yMid + 0.004f, 0.0035f, Red);
        // the means on the rail, under its ledge, on the rail's magnified scale
        if (m.Settings.SampleMode) {
            System.Func<double, float> rail = k => (float)m.RailX(k);
            float y = (float)GaltonGeometry.RailY - 0.008f;
            Bracket(rail, tally.ExpectedMean, tally.ExpectedSd / System.Math.Sqrt(m.Settings.SampleSize), y - 0.0035f, 0.0025f, GaltonLines.Grey(0.6f));
            if (m.Samples.Count > 1) Bracket(rail, m.Samples.Mean, m.Samples.StandardDeviation, y + 0.0035f, 0.0025f, Red);
        }
    }

    // a tick at the mean and a bracket from mean − σ to mean + σ, on the bins' scale or the rail's
    private void Bracket(System.Func<double, float> x, double mean, double sd, float y, float h, Color32 c) {
        if (double.IsNaN(mean)) return;
        float at = x(mean);
        lines.Segment(new Vector2(at, y - h), new Vector2(at, y + h), width * 1.6f, c);
        if (double.IsNaN(sd) || sd <= 0) return;
        float a = x(mean - sd), b = x(mean + sd);
        lines.Segment(new Vector2(a, y), new Vector2(b, y), width, c);
        lines.Segment(new Vector2(a, y - h * 0.6f), new Vector2(a, y + h * 0.6f), width, c);
        lines.Segment(new Vector2(b, y - h * 0.6f), new Vector2(b, y + h * 0.6f), width, c);
    }
}
