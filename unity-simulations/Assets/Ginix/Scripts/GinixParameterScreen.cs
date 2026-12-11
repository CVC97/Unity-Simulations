using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;


// The third monitor (ginix_plan.md §4.5): the setup and what follows from it, in a terminal's look (white and grey on
// black, every glyph the same width). Groups: the beam, the distances, the lattice, the object, the three pairs of
// planes (magnification, effective distance, Fresnel numbers, z_eff/z_T), the resolution, the lattice's visibility.
// A value that changed is brighter for a moment, so a slider's effect can be followed. Updated with the images.
public class GinixParameterScreen : MonoBehaviour {
    [SerializeField] private GinixController controller;
    [SerializeField] private TextMeshPro left, right;
    [SerializeField] private Color headColor = new Color(0.78f, 0.79f, 0.81f);
    [SerializeField] private Color labelColor = new Color(0.40f, 0.41f, 0.43f);
    [SerializeField] private Color valueColor = new Color(0.62f, 0.63f, 0.65f);
    [SerializeField] private Color changedColor = new Color(0.92f, 0.93f, 0.95f);
    [SerializeField] private float highlightSeconds = 1.6f;

    private const string Monospace = "<mspace=0.56em>";                        // a terminal: every glyph one width

    private readonly Dictionary<string, string> lastValue = new Dictionary<string, string>();
    private readonly Dictionary<string, float> changedAt = new Dictionary<string, float>();
    private bool first = true;
    private float lastChange = -10f;

    public void Refresh() => Build(true);

    void Update() {
        if (Time.unscaledTime - lastChange < highlightSeconds + 0.1f) Build(false);
    }

    private void Build(bool register) {
        GinixSetup s = controller.Shown;
        GinixGeometry g = controller.Geometry;
        if (s == null || g == null) return;
        var l = new StringBuilder();
        var r = new StringBuilder();
        bool lat = s.LatticeActive, obj = s.ObjectActive;
        bool carpet = controller.Tab == GinixTab.Carpet;

        Head(l, "STRAHL");
        Row(l, "Energie", "energy", GinixFormat.Num(s.EnergyKeV, 2) + " keV", register);
        Row(l, "Wellenlänge", "lambda", GinixFormat.Num(s.Wavelength * 1e9, 4) + " nm", register);
        Row(l, "Quelle", "source", s.Waveguide ? "Wellenleiter" : "KB-Fokus", register);
        Row(l, "Quellgröße", "sourceSize", GinixFormat.Length(s.SourceFwhm) + " (geschätzt)", register);
        l.Append('\n');
        Head(l, "ABSTÄNDE VON DER QUELLE");
        Row(l, "Gitter    z<sub>G</sub>", "zL", s.LatticeOn ? GinixFormat.Position(s.LatticeZ) : "aus", register);
        Row(l, "Objekt    z<sub>O</sub>", "zO", GinixFormat.Position(s.ObjectZ) + (obj || carpet ? "" : " (leer)"), register);
        Row(l, "Detektor  z<sub>D</sub>", "zD", GinixFormat.Position(s.DetectorZ), register);
        l.Append('\n');
        Head(l, "GITTER " + (s.LatticeOn ? $"{Material(s.LatticeMaterial)} · {GinixFormat.Length(s.Period)}" + (s.Inverse ? " · invers" : "") : "· aus"));
        if (s.LatticeOn) {
            Row(l, "Dicke · Steg", "latThick", GinixFormat.Length(s.LatticeThickness) + " · " + GinixFormat.Percent(s.Duty), register);
            Row(l, "Phasenschub", "latPhase", GinixFormat.Num(g.LatticePhase / Mathf.PI, 2) + " π", register);
            Row(l, "Absorption", "latAbs", GinixFormat.Percent(g.LatticeAbsorption), register);
            Row(l, "Talbot-Abstand", "talbot", GinixFormat.Length(g.Talbot), register);
        }
        l.Append('\n');
        if (!carpet) {
            Head(l, "OBJEKT " + (s.ObjectOn ? $"{Material(s.ObjectMaterial)} · {GinixFormat.Length(s.ObjectThickness)}" : "· aus"));
            if (s.ObjectOn) {
                if (s.ObjectCustom) {
                    (double d, double b) = s.ObjectIndex;
                    Row(l, "δ · β", "objIndex", GinixFormat.Number(d) + " · " + GinixFormat.Number(b), register);
                }
                Row(l, "Breite", "objWidth", GinixFormat.Length(s.ObjectWidth), register);
                Row(l, "Phasenschub", "objPhase", GinixFormat.Num(g.ObjectPhase, 2) + " rad", register);
                Row(l, "Absorption", "objAbs", GinixFormat.Percent(g.ObjectAbsorption), register);
            }
        }

        Head(r, Pad("", 9) + Pad("M", 7) + Pad("z<sub>eff</sub>", 10) + Pad("F<sub>Pixel</sub>", 11) + "F<sub>Periode</sub>");
        PairRow(r, "G → O", "lo", g.LatticeToObject, lat, true, register);
        PairRow(r, "G → D", "ld", g.LatticeToDetector, lat, true, register);
        PairRow(r, "O → D", "od", g.ObjectToDetector, true, false, register);
        if (lat) {
            Row(r, "z<sub>eff</sub>/z<sub>T</sub>  G → O", "lzt", GinixFormat.Number(g.LatticeToObject.OverTalbot), register);
            Row(r, "                G → D", "ldt", GinixFormat.Number(g.LatticeToDetector.OverTalbot), register);
        }
        r.Append('\n');
        Head(r, "AUFLÖSUNG AM OBJEKT");
        Row(r, "Pixel (zurückprojiziert)", "px", GinixFormat.Length(g.PixelAtObject), register);
        Row(r, "Quelle (projiziert)", "srcO", GinixFormat.Length(g.SourceBlurObjectAtObject), register);
        Row(r, "Feinste Streifen √(λz<sub>eff</sub>)", "fringe", GinixFormat.Length(g.FinestFringe), register);
        Row(r, "Sichtfeld", "fov", GinixFormat.Length(g.FieldOfViewObject), register);
        if (lat) {
            Row(r, "Gitterperiode am Objekt", "perO", GinixFormat.Length(g.PeriodAtObject), register);
            Row(r, "              am Detektor", "perD", GinixFormat.Length(g.PeriodAtDetector), register);
        }
        r.Append('\n');
        if (lat) {
            Head(r, "SICHTBARKEIT DES GITTERS");
            GinixHologramResult h = controller.Hologram;
            if (!carpet && h != null) {
                Row(r, "Objektebene", "visO", h.VisibilityObject >= 0 ? GinixFormat.Num(h.VisibilityObject, 2) : "–", register);
                Row(r, "Detektor", "visD", h.VisibilityDetector >= 0 ? GinixFormat.Num(h.VisibilityDetector, 2) : "–", register);
            } else if (carpet && controller.CarpetResult != null) {
                Row(r, "an der Marke", "visM", MarkVisibility(), register);
            }
            r.Append('\n');
        }
        string grid = carpet ? $"{GinixController.CarpetColumns} × {GinixController.CarpetRows}" : $"{GinixController.FullGrid}²";
        Row(r, "Rechnung", "compute", controller.Computing ? "rechnet …" :
            (controller.Preview ? "Vorschau" : grid) + " · " + GinixFormat.Num(controller.ComputeMs / 1000, 2) + " s", false);

        if (register) first = false;
        left.text = Monospace + l;
        right.text = Monospace + r;
    }

    private string MarkVisibility() {
        GinixCarpetResult c = controller.CarpetResult;
        double z = controller.ScannedPosition, best = double.MaxValue, v = -1;
        for (int i = 0; i < c.Columns; i++) {
            double d = System.Math.Abs(c.Positions[i] - z);
            if (d < best) { best = d; v = c.Visibility[i]; }
        }
        return v >= 0 ? GinixFormat.Num(v, 2) : "–";
    }

    private static string Material(string key) {
        if (key == GinixSetup.CustomMaterial) return "eigenes Material";
        MaterialData m = GinixMaterials.Find(key);
        return m != null ? m.Name : key;
    }

    private void Head(StringBuilder b, string text) => b.Append(Color(headColor)).Append(text).Append("</color>\n");

    private void Row(StringBuilder b, string label, string key, string value, bool register) {
        b.Append(Color(labelColor)).Append(Pad(label, 26, Visible(label))).Append("</color>")
         .Append(Color(ValueColor(key, value, register))).Append(value).Append("</color>\n");
    }

    private void PairRow(StringBuilder b, string name, string key, GinixGeometry.Pair p, bool active, bool period, bool register) {
        b.Append(Color(labelColor)).Append(Pad(name, 9)).Append("</color>");
        if (!active || !p.Valid) {
            b.Append(Color(valueColor)).Append("–").Append("</color>\n");
            return;
        }
        string m = GinixFormat.Sig(p.Magnification);
        string z = GinixFormat.Length(p.EffectiveDistance);
        string f = GinixFormat.Number(p.FresnelPixel);
        string fp = GinixFormat.Number(p.FresnelFeature) + (period ? "" : " (Obj.)");
        b.Append(Color(ValueColor(key + "M", m, register))).Append(Pad(m, 7)).Append("</color>")
         .Append(Color(ValueColor(key + "Z", z, register))).Append(Pad(z, 10)).Append("</color>")
         .Append(Color(ValueColor(key + "F", f, register))).Append(Pad(f, 11)).Append("</color>")
         .Append(Color(ValueColor(key + "P", fp, register))).Append(fp).Append("</color>\n");
    }

    private Color ValueColor(string key, string value, bool register) {
        if (register) {
            if (lastValue.TryGetValue(key, out string old) && old != value && !first) {
                changedAt[key] = Time.unscaledTime;
                lastChange = Time.unscaledTime;
            }
            lastValue[key] = value;
        }
        if (!changedAt.TryGetValue(key, out float at)) return valueColor;
        float t = Mathf.Clamp01((Time.unscaledTime - at) / highlightSeconds);
        return UnityEngine.Color.Lerp(changedColor, valueColor, t * t);
    }

    private static string Color(Color c) => $"<color=#{ColorUtility.ToHtmlStringRGB(c)}>";

    // pad to a width in glyphs; rich-text tags don't count (`visible` gives the glyph count)
    private static string Pad(string text, int width, int visible = -1) {
        if (visible < 0) visible = Visible(text);
        return visible >= width ? text + " " : text + new string(' ', width - visible);
    }

    private static int Visible(string text) {
        int count = 0;
        bool tag = false;
        foreach (char ch in text) {
            if (ch == '<') tag = true;
            else if (ch == '>') tag = false;
            else if (!tag) count++;
        }
        return count;
    }
}
