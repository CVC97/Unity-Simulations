using System;
using TMPro;
using UnityEngine;


// The two image monitors on the desk (ginix_plan.md §4.4, §4.7), in place of the other pages' oscilloscope: an
// instrument, not a helper. Left the object plane (its intensity just behind the object, or the object's phase),
// right the detector's hologram, flat-field corrected as at the beamline; in the carpet tab the carpet with its
// visibility curve on the left and the lattice's pattern at the marked position on the right. Grey pictures (R8
// textures through Noir/GinixScreen, white below the bloom), contrast set as the beamline's viewers do (0.5 / 99.5 %
// percentiles; the object plane's intensity from 0, so a pure phase object stays white), a scale bar in the picture,
// the captions in the panel beside it.
public class GinixMonitors : MonoBehaviour {
    public const int TextureSize = 1024;

    [SerializeField] private GinixController controller;
    [SerializeField] private Renderer objectImage, detectorImage;
    [SerializeField] private TextMeshPro objectText, detectorText;
    [SerializeField] private TextMeshPro objectScale, detectorScale;            // over the picture's scale bar
    [SerializeField] private Color titleColor = new Color(0.82f, 0.83f, 0.85f);
    [SerializeField] private Color textColor = new Color(0.55f, 0.56f, 0.58f);

    private Texture2D objectTexture, detectorTexture, carpetTexture;          // the carpet in colour: RGBA32
    private readonly byte[] buffer = new byte[TextureSize * TextureSize];
    private readonly bool[] overlay = new bool[TextureSize * TextureSize];     // the carpet's plot and lines: grey, not inferno
    private byte[] colour;
    private Material objectMaterial;
    private float sinceRefresh;
    private bool wasComputing;

    void Awake() {
        objectTexture = MakeTexture("ObjectPlane");
        detectorTexture = MakeTexture("Detector");
        carpetTexture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, true) {
            name = "Carpet", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4,
        };
        colour = new byte[4 * TextureSize * TextureSize];
        objectMaterial = objectImage.material;
        objectMaterial.SetTexture("_MainTex", objectTexture);
        detectorImage.material.SetTexture("_MainTex", detectorTexture);
    }

    private static Texture2D MakeTexture(string name) {
        var t = new Texture2D(TextureSize, TextureSize, TextureFormat.R8, true) {
            name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4,
        };
        var black = new byte[TextureSize * TextureSize];
        t.SetPixelData(black, 0);
        t.Apply(true);
        return t;
    }

    // the captions say "rechnet …" while the full grid is on its way
    void Update() {
        bool computing = controller.Computing;
        sinceRefresh += Time.unscaledDeltaTime;
        if (computing != wasComputing && sinceRefresh > 0.25f) {
            wasComputing = computing;
            Captions();
        }
    }

    public void Refresh() {
        sinceRefresh = 0f;
        wasComputing = controller.Computing;
        if (controller.Tab == GinixTab.Carpet) ShowCarpet(); else ShowHologram();
        Captions();
    }


    // ---- the hologram tabs ----

    private void ShowHologram() {
        GinixHologramResult r = controller.Hologram;
        GinixSetup s = controller.Shown;
        if (r == null || s == null) return;
        objectMaterial.SetTexture("_MainTex", objectTexture);
        objectMaterial.SetFloat("_RGB", 0f);
        bool phase = controller.ObjectMonitor == "phase";
        if (phase) {
            Range(r.ObjectPhase, 0.5, 99.5, 0.2, out double a, out double b);
            Fill(r.ObjectPhase, r.N, a, b, objectTexture);
        } else {
            Range(r.ObjectIntensity, 0.5, 99.5, 0.02, out _, out double b);
            Fill(r.ObjectIntensity, r.N, 0, Math.Max(b, 1.0), objectTexture);
        }
        objectScale.text = ScaleBar(objectTexture, r.Geometry.FieldOfViewObject);       // into the shared buffer: in turn
        objectTexture.Apply(true);
        Range(r.Detector, 0.5, 99.5, 0.02, out double c, out double d);
        Fill(r.Detector, r.N, c, d, detectorTexture);
        detectorScale.text = ScaleBar(detectorTexture, s.Window);
        detectorTexture.Apply(true);
    }


    // ---- the carpet tab ----

    private void ShowCarpet() {
        GinixCarpetResult c = controller.CarpetResult;
        if (c != null) {
            DrawCarpet(c);
            objectScale.text = "";
            carpetTexture.Apply(true);
            objectMaterial.SetTexture("_MainTex", carpetTexture);
            objectMaterial.SetFloat("_RGB", 1f);
        }
        if (controller.Strip != null) {
            float[] strip = controller.Strip;
            Range(strip, 0.5, 99.5, 0.02, out double a, out double b);
            Fill(strip, controller.StripSize, a, b, detectorTexture);
            detectorScale.text = ScaleBar(detectorTexture, StripWidthAtPlane());
            detectorTexture.Apply(true);
        }
    }

    // the strip's width at its plane: StripPeriods periods of the lattice, magnified to the plane
    private double StripWidthAtPlane() {
        double zl = controller.Lattice.z, plane = controller.Carpet.mode == "lattice" ? controller.CarpetPlane : controller.Object.z;
        return GinixCarpet.StripPeriods * controller.Lattice.period * plane / zl;
    }

    // the carpet above (columns along z, the profile across), the visibility below; the Talbot orders as broken lines,
    // the marked position as a black-and-white line through both
    private void DrawCarpet(GinixCarpetResult c) {
        const int n = TextureSize;
        const int plotTop = 290, plotBottom = 24, carpetBottom = 316;
        Array.Clear(buffer, 0, buffer.Length);
        Array.Clear(overlay, 0, overlay.Length);
        Range(c.Carpet, 0.5, 99.5, 0.02, out double a, out double b);
        double scale = 1 / (b - a);
        for (int y = carpetBottom; y < n; y++) {
            int row = (int)((n - 1 - y) / (double)(n - carpetBottom) * c.Rows);
            row = Math.Min(c.Rows - 1, Math.Max(0, row));
            for (int x = 0; x < n; x++) {
                int col = Math.Min(c.Columns - 1, x * c.Columns / n);
                float v = c.Carpet[row * c.Columns + col];
                buffer[y * n + x] = float.IsNaN(v) ? (byte)0 : (byte)(255 * Math.Max(0, Math.Min(1, (v - a) * scale)));
            }
        }
        // the plot's frame: a base line and ticks at 0, ½, 1
        for (int x = 0; x < n; x++) Set(x, plotBottom, 70);
        foreach (double t in new[] { 0.0, 0.5, 1.0 }) {
            int y = plotBottom + (int)(t * (plotTop - plotBottom));
            for (int x = 0; x < 18; x++) Set(x, y, 140);
            for (int x = 18; x < n; x += 12) Set(x, y, 45);
        }
        // the orders
        for (int k = 0; k < c.OrderPositions.Length; k++) {
            int x = ColumnPixel(c, c.OrderPositions[k]);
            if (x < 0) continue;
            for (int y = plotBottom; y < n; y++) {
                if ((y / 8) % 2 == 0) Set(x, y, 150);
            }
        }
        // the visibility
        int lastY = -1;
        for (int x = 0; x < n; x++) {
            int col = Math.Min(c.Columns - 1, x * c.Columns / n);
            double v = c.Visibility[col];
            if (v < 0) { lastY = -1; continue; }
            int y = plotBottom + (int)Math.Round(Math.Max(0, Math.Min(1, v)) * (plotTop - plotBottom));
            int y0 = lastY < 0 ? y : lastY;
            for (int yy = Math.Min(y0, y) - 1; yy <= Math.Max(y0, y) + 1; yy++) Set(x, yy, 235);
            lastY = y;
        }
        // the marker
        int mx = ColumnPixel(c, controller.ScannedPosition);
        if (mx >= 0) {
            for (int y = plotBottom; y < n; y++) {
                byte v = (byte)((y / 6) % 2 == 0 ? 255 : 0);
                Set(mx - 1, y, v);
                Set(mx, y, v);
                Set(mx + 1, y, v);
            }
        }
        // the carpet's pixels through inferno (as in Carlo's carpet app), the plot and the lines grey
        for (int i = 0; i < buffer.Length; i++) {
            int k = 4 * i;
            if (!overlay[i] && i / n >= carpetBottom) {
                int g = 3 * buffer[i];
                colour[k] = GinixInferno.Rgb[g];
                colour[k + 1] = GinixInferno.Rgb[g + 1];
                colour[k + 2] = GinixInferno.Rgb[g + 2];
            } else {
                colour[k] = colour[k + 1] = colour[k + 2] = buffer[i];
            }
            colour[k + 3] = 255;
        }
        carpetTexture.SetPixelData(colour, 0);
    }

    // the texture column of a position in the scan (the columns' positions are monotonic, not evenly spaced in z)
    private static int ColumnPixel(GinixCarpetResult c, double z) {
        double[] p = c.Positions;
        if (p.Length < 2 || z < Math.Min(p[0], p[p.Length - 1]) || z > Math.Max(p[0], p[p.Length - 1])) return -1;
        for (int i = 0; i < p.Length - 1; i++) {
            if ((z - p[i]) * (z - p[i + 1]) <= 0) {
                double t = p[i + 1] != p[i] ? (z - p[i]) / (p[i + 1] - p[i]) : 0;
                return (int)Math.Round((i + 0.5 + t) / p.Length * TextureSize);
            }
        }
        return -1;
    }

    private void Set(int x, int y, byte v) {
        if (x < 0 || y < 0 || x >= TextureSize || y >= TextureSize) return;
        buffer[y * TextureSize + x] = v;
        overlay[y * TextureSize + x] = true;
    }


    // ---- pictures ----

    // the picture (n × n, row 0 at the top) into the texture (row 0 at the bottom), mapped a … b → 0 … 255; a smaller
    // picture (the preview) is enlarged
    private void Fill(float[] data, int n, double a, double b, Texture2D texture) {
        const int N = TextureSize;
        double scale = 1 / Math.Max(1e-9, b - a);
        for (int y = 0; y < N; y++) {
            int j = (N - 1 - y) * n / N;
            for (int x = 0; x < N; x++) {
                int i = x * n / N;
                double v = (data[j * n + i] - a) * scale;
                buffer[y * N + x] = (byte)(255 * (v < 0 ? 0 : v > 1 ? 1 : v));
            }
        }
        texture.SetPixelData(buffer, 0);
    }

    // a bar of a round length (1-2-5) near a fifth of the width, bottom left in the picture; returns its label
    private string ScaleBar(Texture2D texture, double width) {
        if (!(width > 0)) return "";
        double target = width / 5;
        double decade = Math.Pow(10, Math.Floor(Math.Log10(target)));
        double length = decade;
        foreach (double m in new[] { 1.0, 2.0, 5.0 }) if (m * decade <= target) length = m * decade;
        int pixels = (int)Math.Round(length / width * TextureSize);
        const int x0 = 40, y0 = 36, thick = 7;
        for (int y = y0 - 2; y < y0 + thick + 2; y++) {
            for (int x = x0 - 2; x < x0 + pixels + 2; x++) Set(x, y, 0);         // a dark rim, so it reads on white
        }
        for (int y = y0; y < y0 + thick; y++) {
            for (int x = x0; x < x0 + pixels; x++) Set(x, y, 250);
        }
        texture.SetPixelData(buffer, 0);
        return GinixFormat.Length(length);
    }

    // a and b at the percentiles (from a sample of the values), at least `span` apart around their middle
    private static void Range(float[] data, double lo, double hi, double span, out double a, out double b) {
        int step = Math.Max(1, data.Length / 65536);
        int count = 0;
        var sample = new float[(data.Length + step - 1) / step];
        for (int i = 0; i < data.Length; i += step) {
            float v = data[i];
            if (!float.IsNaN(v)) sample[count++] = v;
        }
        if (count == 0) { a = 0; b = 1; return; }
        Array.Sort(sample, 0, count);
        a = sample[(int)Math.Floor(lo / 100 * (count - 1))];
        b = sample[(int)Math.Ceiling(hi / 100 * (count - 1))];
        if (b - a < span) {
            double m = 0.5 * (a + b);
            a = m - span / 2;
            b = m + span / 2;
        }
    }


    // ---- captions ----

    private string Title(string text) => $"<color=#{ColorUtility.ToHtmlStringRGB(titleColor)}><b>{text}</b></color>";

    private void Captions() {
        GinixSetup s = controller.Shown;
        if (s == null) return;
        string status = controller.Computing ? "rechnet …" : controller.Preview ? "Vorschau" : "";
        string grey = $"<color=#{ColorUtility.ToHtmlStringRGB(textColor)}>";
        if (controller.Tab == GinixTab.Carpet) {
            GinixCarpetResult c = controller.CarpetResult;
            bool objectScan = controller.Carpet.mode != "lattice";
            string axis = objectScan ? "z<sub>O</sub>" : "z<sub>G</sub>";
            objectText.text = Title("TALBOT-TEPPICH") + "\n" + grey +
                (objectScan ? "Objektebene wandert\nGitter bei " + GinixFormat.Position(controller.Lattice.z)
                            : "Gitter wandert\nam " + (controller.Carpet.at == "detector" ? "Detektor" : "Objekt") + ", " + GinixFormat.Position(controller.CarpetPlane)) +
                (c != null ? $"\n{axis}: {GinixFormat.Position(c.From)} … {GinixFormat.Position(c.To)}" : "") +
                "\n\nunten: Sichtbarkeit\n- - Talbot-Ordnungen\nMarke: " + GinixFormat.Position(controller.ScannedPosition) +
                $"\nAusschnitt: {GinixCarpet.StripPeriods} Perioden" + "\n\n" + status + "</color>";
            bool atDetector = !objectScan && controller.Carpet.at == "detector";
            detectorText.text = Title(atDetector ? "DETEKTOR" : "OBJEKTEBENE") + "\n" + grey +
                "z = " + GinixFormat.Position(atDetector ? s.DetectorZ : controller.Object.z) +
                "\nGitter allein\n" + $"{GinixCarpet.StripPeriods} × {GinixCarpet.StripPeriods} Perioden" +
                "\nPixel 3,76 µm" + "\n\n" + status + "</color>";
            return;
        }
        GinixGeometry g = controller.Geometry;
        bool objectIn = s.ObjectActive;
        string mode = controller.ObjectMonitor == "phase"
            ? (objectIn ? "Phase des Objekts" : s.LatticeActive ? "Phase der Welle" : "Phase")
            : "Intensität";
        string grid = controller.Hologram != null ? $"{controller.Hologram.N}² Punkte" : "";
        objectText.text = Title("OBJEKTEBENE") + "\n" + grey + "z = " + GinixFormat.Position(s.ObjectZ) + "\n" + mode +
            (g != null ? "\nSichtfeld " + GinixFormat.Length(g.FieldOfViewObject) : "") +
            (!objectIn ? "\n(ohne Objekt)" : "") + "\n\n" + grid + "\n" + status + "</color>";
        detectorText.text = Title("DETEKTOR") + "\n" + grey + "z = " + GinixFormat.Position(s.DetectorZ) +
            "\nHologramm" + "\n2048² Pixel à " + GinixFormat.Length(s.BinnedPixel) +
            (g != null && objectIn ? "\nVergrößerung " + GinixFormat.Sig(g.ObjectToDetector.Magnification) + "×" : "") +
            "\n\n" + grid + "\n" + status + "</color>";
    }
}
