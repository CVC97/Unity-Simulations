using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;


// The monitor beside the stand (thin_films_plan.md §4.7), an instrument for the helpers Dicke, Spektrum and Strahlen:
//   Dicke: the film's thickness (or the gap) along the object, on a log axis 10 nm – 100 µm, the colour each thickness
//   shows in the current light as a band under the axis, the measured point red;
//   Spektrum: the measured point's reflectance R(λ) over the visible, filled with the spectral colours, brighter where
//   the light has more (sodium: its two lines), the minima named with their λ;
//   Strahlen: a cut through the layer at the measured point, the two reflected rays, which face jumps by λ/2, the path
//   difference and how much the layer is magnified.
// Drawn into an RGBA32 texture a few times a second (white below the bloom: the material's tint 0.8), the words in
// TextMeshPro labels over it (a pool the setup makes, placed here). The monitor shows only when one of the three is on.
public class ThinFilmMonitor : MonoBehaviour {
    public const int Width = 1024, Height = 400;
    private const int PanelWidth = 328, Gap = 12, Top = 52, Bottom = 64;       // the three panels; titles above, axes below

    [SerializeField] private ThinFilmController controller;
    [SerializeField] private Renderer picture;                                  // a quad, scaled to the screen
    [SerializeField] private Transform labelRoot;                               // unscaled, the screen's centre, facing like the quad
    [SerializeField] private Vector2 screenSize = new Vector2(0.24f, 0.09375f);
    [SerializeField] private TextMeshPro[] labels = new TextMeshPro[0];
    [SerializeField] private GameObject body;                                   // the whole monitor (hidden when no panel is on)
    [SerializeField] private float refreshInterval = 0.2f;
    [SerializeField] private Color textColor = new Color(0.58f, 0.59f, 0.61f);
    [SerializeField] private Color titleColor = new Color(0.8f, 0.81f, 0.83f);

    public bool ShowThickness { get; set; }
    public bool ShowSpectrum { get; set; }
    public bool ShowRays { get; set; }

    private Texture2D texture;
    private Color32[] pixels;
    private float sinceRefresh = 99f;
    private int nextLabel;
    private static readonly Color32 Background = new Color32(3, 3, 4, 255);
    private static readonly Color32 Frame = new Color32(40, 41, 44, 255);
    private static readonly Color32 Grid = new Color32(26, 27, 29, 255);
    private static readonly Color32 Curve = new Color32(225, 226, 230, 255);
    private static readonly Color32 Dim = new Color32(110, 111, 115, 255);
    private static readonly Color32 Red = new Color32(224, 25, 47, 255);

    void Awake() {
        texture = new Texture2D(Width, Height, TextureFormat.RGBA32, true) {
            name = "ThinFilmMonitor", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4,
        };
        pixels = new Color32[Width * Height];
        picture.material.SetTexture("_BaseMap", texture);
    }

    void Update() {
        bool any = ShowThickness || ShowSpectrum || ShowRays;
        if (body != null && body.activeSelf != any) body.SetActive(any);
        if (!any) return;
        sinceRefresh += Time.unscaledDeltaTime;
        if (sinceRefresh < refreshInterval) return;
        sinceRefresh = 0f;
        Draw();
    }

    public void Refresh() => sinceRefresh = 99f;


    // ---- the picture ----

    private void Draw() {
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Background;
        nextLabel = 0;
        int x0 = 14;
        if (ShowThickness) { DrawThickness(new RectInt(x0, Bottom, PanelWidth, Height - Top - Bottom)); }
        x0 += PanelWidth + Gap;
        if (ShowSpectrum) { DrawSpectrum(new RectInt(x0, Bottom, PanelWidth, Height - Top - Bottom)); }
        x0 += PanelWidth + Gap;
        if (ShowRays) { DrawRays(new RectInt(x0, Bottom, PanelWidth, Height - Top - Bottom)); }
        for (int i = nextLabel; i < labels.Length; i++) if (labels[i] != null && labels[i].gameObject.activeSelf) labels[i].gameObject.SetActive(false);
        texture.SetPixels32(pixels);
        texture.Apply(true);
    }

    // a label at a texture pixel (x, y from the bottom left), anchored by `align`
    private void Label(string text, float x, float y, float size, Color color, TextAlignmentOptions align) {
        if (nextLabel >= labels.Length) return;
        TextMeshPro t = labels[nextLabel++];
        if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
        t.text = text;
        t.color = color;
        t.fontSize = size;
        t.alignment = align;
        t.rectTransform.sizeDelta = new Vector2(screenSize.x * 0.4f, screenSize.y * 0.2f);
        float lx = (x / Width - 0.5f) * screenSize.x, ly = (y / Height - 0.5f) * screenSize.y;
        // move the box so its anchor point sits at (lx, ly)
        Vector2 half = t.rectTransform.sizeDelta / 2;
        float ox = align == TextAlignmentOptions.Left || align == TextAlignmentOptions.TopLeft || align == TextAlignmentOptions.BottomLeft ? half.x
                 : align == TextAlignmentOptions.Right || align == TextAlignmentOptions.TopRight || align == TextAlignmentOptions.BottomRight ? -half.x : 0;
        float oy = align == TextAlignmentOptions.Top || align == TextAlignmentOptions.TopLeft || align == TextAlignmentOptions.TopRight ? -half.y
                 : align == TextAlignmentOptions.Bottom || align == TextAlignmentOptions.BottomLeft || align == TextAlignmentOptions.BottomRight ? half.y : 0;
        t.transform.localPosition = new Vector3(lx + ox, ly + oy, -0.0006f);
    }

    private void Title(RectInt r, string text) => Label(text, r.x, Height - 14, 0.05f, titleColor, TextAlignmentOptions.TopLeft);


    // ---- Dicke ----

    private const double LogMin = 1, LogMax = 5;                                // 10 nm … 100 µm

    private static float LogX(RectInt r, double nm) {
        double l = Math.Log10(Math.Max(10, nm));
        return r.x + (float)((l - LogMin) / (LogMax - LogMin)) * (r.width - 1);
    }

    private void DrawThickness(RectInt r) {
        string tab = controller.Tab;
        Title(r, tab == "soap" ? "Dicke der Haut" : "Dicke des Spalts");
        Box(r, Frame);
        // decades
        for (int e = 1; e <= 5; e++) {
            int x = Mathf.RoundToInt(LogX(r, Math.Pow(10, e)));
            VLine(x, r.y, r.yMax, Grid);
            string text = e == 1 ? "10 nm" : e == 2 ? "100 nm" : e == 3 ? "1 µm" : e == 4 ? "10 µm" : "100 µm";
            Label(text, x, r.y - 22, 0.036f, textColor, TextAlignmentOptions.Top);
        }
        // the colour band under the axis: what each thickness looks like in this light (at normal incidence)
        var band = new Color[r.width];
        float bandMax = 0.02f;
        for (int i = 0; i < r.width; i++) {
            double nm = Math.Pow(10, LogMin + (LogMax - LogMin) * i / (r.width - 1.0));
            (double cr, double cg, double cb) = Colour(nm);
            band[i] = new Color((float)cr, (float)cg, (float)cb);
            bandMax = Mathf.Max(bandMax, band[i].maxColorComponent);
        }
        for (int i = 0; i < r.width; i++) {
            Color c = band[i] / bandMax;
            var c32 = (Color32)new Color(LinearToDisplay(c.r), LinearToDisplay(c.g), LinearToDisplay(c.b));
            for (int y = r.y - 14; y < r.y - 3; y++) Set(r.x + i, y, c32);
        }
        // the curve: the thickness along the object, from the top (or the contact, or the touching edge) down
        double length = PositionLength(tab);
        int lastX = -1, lastY = -1;
        for (int j = 0; j < r.height; j++) {
            double s = length * j / (r.height - 1.0);
            if (!ThicknessAlong(tab, s, out double nm)) { lastX = -1; continue; }
            int x = Mathf.RoundToInt(LogX(r, nm)), y = r.yMax - 1 - j;
            if (lastX >= 0) Line(lastX, lastY, x, y, Curve, 1);
            else Set(x, y, Curve);
            lastX = x; lastY = y;
        }
        string along = tab == "soap" ? "Höhe, von oben" : tab == "newton" ? "Abstand vom Kontakt" : "vom Rand, an dem die Gläser sich berühren";
        string scale = tab == "soap" ? "0 … 8 cm" : tab == "newton" ? "0 … 30 mm" : "0 … 76 mm";
        Label($"{along}: {scale}", r.x + 4, r.yMax - 4, 0.033f, textColor, TextAlignmentOptions.TopLeft);
        if (tab == "soap" && !controller.FilmShown) Label("kein Film im Ring", r.center.x, r.center.y, 0.045f, titleColor, TextAlignmentOptions.Center);
        // the measured point
        if (controller.HasPick && controller.ThicknessAt(controller.PickLocal, out double pickNm)) {
            double s = PickPosition(tab, controller.PickLocal);
            int x = Mathf.RoundToInt(LogX(r, pickNm)), y = r.yMax - 1 - Mathf.RoundToInt((float)(s / length) * (r.height - 1));
            Disc(x, y, 5, Red);
        }
    }

    private double PositionLength(string tab) => tab == "soap" ? 2 * Drainage.Radius : tab == "newton" ? NewtonGlass.GlassRadius : Wedge.SlideLength;

    private bool ThicknessAlong(string tab, double s, out double nm) {
        switch (tab) {
            case "newton":
                nm = controller.Glass.GapAtRadius(s);
                return true;
            case "wedge":
                nm = Wedge.GapAt(s, controller.SpacerUm);
                return true;
            default:
                nm = 0;
                if (!controller.FilmShown) return false;
                double y = Drainage.Radius - s;
                return controller.ThicknessAt(new Vector2(0f, (float)y), out nm);
        }
    }

    private double PickPosition(string tab, Vector2 p) {
        switch (tab) {
            case "newton": {
                (double cx, double cy) = controller.Glass.Contact;
                return Math.Min(NewtonGlass.GlassRadius, Math.Sqrt((p.x - cx) * (p.x - cx) + (p.y - cy) * (p.y - cy)));
            }
            case "wedge": return p.x + Wedge.SlideLength / 2;
            default: return Drainage.Radius - p.y;
        }
    }

    private (double r, double g, double b) Colour(double nm) =>
        ThinFilmColour.FilmColour(controller.Kind, nm, 1, controller.LightSource, controller.FilterNm);


    // ---- Spektrum ----

    private void DrawSpectrum(RectInt r) {
        Title(r, "Spektrum am Messpunkt");
        Box(r, Frame);
        for (int nm = 400; nm <= 700; nm += 100) {
            int x = r.x + Mathf.RoundToInt((nm - 380f) / 400f * (r.width - 1));
            VLine(x, r.y, r.yMax, Grid);
            Label(nm == 700 ? "700 nm" : nm.ToString(), x, r.y - 6, 0.036f, textColor, TextAlignmentOptions.Top);
        }
        if (!controller.HasPick || !controller.ThicknessAt(controller.PickLocal, out double d)) {
            Label("Doppelklick auf den Film:\nhier erscheint das Spektrum\ndes Lichts, das er dort\nzurückwirft", r.center.x, r.center.y, 0.04f, textColor, TextAlignmentOptions.Center);
            return;
        }
        FilmKind kind = controller.Kind;
        double cos0 = controller.PickCos;
        var reflect = new double[r.width];
        var light = new double[r.width];
        double max = 0, lightMax = 0;
        for (int i = 0; i < r.width; i++) {
            double nm = 380 + 400.0 * i / (r.width - 1);
            reflect[i] = ThinFilmOptics.Reflectance(kind, d, cos0, nm);
            light[i] = ThinFilmColour.Spectrum(controller.LightSource, controller.FilterNm, nm);
            max = Math.Max(max, reflect[i]);
            lightMax = Math.Max(lightMax, light[i]);
        }
        double top = Math.Max(0.02, max * 1.1);
        int lastY = -1;
        for (int i = 0; i < r.width; i++) {
            double nm = 380 + 400.0 * i / (r.width - 1);
            (double sr, double sg, double sb) = ThinFilmColour.SpectralColour(nm);
            float weight = 0.22f + 0.78f * (float)(light[i] / Math.Max(1e-9, lightMax));
            var c = (Color32)new Color(LinearToDisplay((float)sr * weight * 0.8f), LinearToDisplay((float)sg * weight * 0.8f), LinearToDisplay((float)sb * weight * 0.8f));
            int h = Mathf.RoundToInt((float)(reflect[i] / top) * (r.height - 2));
            for (int y = r.y + 1; y < r.y + 1 + h; y++) Set(r.x + i, y, c);
            int yc = r.y + 1 + h;
            if (lastY >= 0) Line(r.x + i - 1, lastY, r.x + i, yc, Curve, 1);
            lastY = yc;
        }
        // the light's own spectrum, dashed (scaled to the panel)
        for (int i = 0; i < r.width; i += 2) {
            if ((i / 6) % 2 == 1) continue;
            int y = r.y + 1 + Mathf.RoundToInt((float)(light[i] / Math.Max(1e-9, lightMax)) * (r.height - 4));
            Set(r.x + i, y, Dim);
        }
        // the minima: the colours that cancel
        int named = 0;
        for (int i = 2; i < r.width - 2 && named < 3; i++) {
            if (reflect[i] < reflect[i - 1] && reflect[i] <= reflect[i + 1] && reflect[i] < 0.5 * max) {
                double nm = 380 + 400.0 * i / (r.width - 1);
                if (nm < 395 || nm > 765) continue;
                int y = r.y + 4 + Mathf.RoundToInt((float)(reflect[i] / top) * (r.height - 2));
                Label($"{nm:0} nm", r.x + i, y + 8, 0.034f, titleColor, TextAlignmentOptions.Bottom);
                named++;
            }
        }
        Label($"R bis {100 * top / 1.1:0.#} %".Replace('.', ','), r.xMax - 4, r.yMax - 4, 0.033f, textColor, TextAlignmentOptions.TopRight);
    }


    // ---- Strahlen ----

    private void DrawRays(RectInt r) {
        Title(r, "Zwei Reflexionen");
        Box(r, Frame);
        if (!controller.HasPick || !controller.ThicknessAt(controller.PickLocal, out double d)) {
            Label("Doppelklick auf den Film:\nhier erscheint ein Schnitt\ndurch die Schicht", r.center.x, r.center.y, 0.04f, textColor, TextAlignmentOptions.Center);
            return;
        }
        FilmKind kind = controller.Kind;
        bool soap = kind == FilmKind.Soap;
        double n1 = ThinFilmMedia.Layer(kind, 589), nOut = ThinFilmMedia.Surround(kind, 589);
        const int layer = 64;
        int yTop = r.y + r.height / 2 + layer / 2 + 6, yBottom = yTop - layer;
        // the media: air black, glass and the soap solution grey
        var outside = soap ? Background : new Color32(30, 31, 34, 255);
        var inside = soap ? new Color32(34, 35, 38, 255) : kind == FilmKind.GapWater ? new Color32(18, 19, 21, 255) : Background;
        Fill(new RectInt(r.x + 1, yTop, r.width - 2, r.yMax - yTop - 1), outside);
        Fill(new RectInt(r.x + 1, r.y + 1, r.width - 2, yBottom - r.y - 1), outside);
        Fill(new RectInt(r.x + 1, yBottom, r.width - 2, layer), inside);
        HLine(r.x + 1, r.xMax - 1, yTop, Dim);
        HLine(r.x + 1, r.xMax - 1, yBottom, Dim);
        // the rays at 25° in the outer medium (schematic), refracted by Snell in the layer
        double a0 = 25 * Math.PI / 180, a1 = Math.Asin(Math.Sin(a0) * nOut / n1);
        int xa = r.x + 90;                                                     // where the incoming ray meets the front face
        int xb = xa + Mathf.RoundToInt((float)(Math.Tan(a1) * layer)), xc = xb + Mathf.RoundToInt((float)(Math.Tan(a1) * layer));
        int rise = r.yMax - 8 - yTop;
        int run = Mathf.RoundToInt((float)(Math.Tan(a0) * rise));
        Line(xa - run, yTop + rise, xa, yTop, Curve, 2);                       // in
        Line(xa, yTop, xa + run, yTop + rise, Curve, 2);                       // 1: at the front face
        Line(xa, yTop, xb, yBottom, Dim, 1);                                   // through the layer
        Line(xb, yBottom, xc, yTop, Dim, 1);
        Line(xc, yTop, xc + run, yTop + rise, Curve, 2);                       // 2: from the back face
        Line(xa, yTop, xb, yBottom - 40, Grid, 1);                             // the part going on, faint
        Label("1", xa + run + 4, yTop + rise - 2, 0.038f, titleColor, TextAlignmentOptions.TopLeft);
        Label("2", xc + run + 4, yTop + rise - 2, 0.038f, titleColor, TextAlignmentOptions.TopLeft);
        // which face jumps: into the denser medium
        string front = soap ? "Phasensprung λ/2" : "ohne Phasensprung";
        string back = soap ? "ohne Phasensprung" : "Phasensprung λ/2";
        Label(front, r.xMax - 6, yTop + 4, 0.032f, soap ? titleColor : textColor, TextAlignmentOptions.BottomRight);
        Label(back, r.xMax - 6, yBottom - 4, 0.032f, soap ? textColor : titleColor, TextAlignmentOptions.TopRight);
        Label(soap ? "Luft" : "Glas", r.x + 6, r.yMax - 6, 0.032f, textColor, TextAlignmentOptions.TopLeft);
        Label(soap ? "Seifenlösung" : kind == FilmKind.GapWater ? "Wasser" : "Luft", r.x + 6, yBottom + layer / 2, 0.032f, textColor, TextAlignmentOptions.Left);
        // the numbers
        double path = ThinFilmOptics.PathDifference(kind, d, controller.PickCos, 589);
        string thickness = d < 0.5 ? "Kontakt: keine Schicht" : $"d = {FormatNm(d)}";
        string extra = d < 0.5 ? "nur Glas an Glas" : $"2nd = {FormatNm(path)} + λ/2";
        double pixelMetres = screenSize.y / Height;
        double factor = d > 0.5 ? layer * pixelMetres / (d * 1e-9) : 0;
        Label(thickness, r.x + 6, r.y + 46, 0.036f, titleColor, TextAlignmentOptions.BottomLeft);
        Label(extra, r.x + 6, r.y + 26, 0.034f, textColor, TextAlignmentOptions.BottomLeft);
        if (factor > 0) Label($"Schicht {Magnification(factor)}-fach vergrößert", r.x + 6, r.y + 6, 0.03f, textColor, TextAlignmentOptions.BottomLeft);
    }

    public static string FormatNm(double nm) {
        if (nm >= 10000) return $"{nm / 1000:0.0} µm".Replace('.', ',');
        if (nm >= 1000) return $"{nm / 1000:0.00} µm".Replace('.', ',');
        return $"{nm:0} nm";
    }

    // one significant digit with thin spaces: 50 000
    private static string Magnification(double f) {
        double p = Math.Pow(10, Math.Floor(Math.Log10(f)));
        double v = Math.Round(f / p) * p;
        return v.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", " ");
    }


    // ---- drawing ----

    private static float LinearToDisplay(float v) => Mathf.Pow(Mathf.Clamp01(v), 1f / 2.2f);

    private void Set(int x, int y, Color32 c) {
        if (x < 0 || y < 0 || x >= Width || y >= Height) return;
        pixels[y * Width + x] = c;
    }

    private void Fill(RectInt r, Color32 c) {
        for (int y = r.y; y < r.yMax; y++) for (int x = r.x; x < r.xMax; x++) Set(x, y, c);
    }

    private void HLine(int x0, int x1, int y, Color32 c) { for (int x = x0; x <= x1; x++) Set(x, y, c); }
    private void VLine(int x, int y0, int y1, Color32 c) { for (int y = y0; y <= y1; y++) Set(x, y, c); }

    private void Box(RectInt r, Color32 c) {
        HLine(r.x, r.xMax, r.y, c); HLine(r.x, r.xMax, r.yMax, c);
        VLine(r.x, r.y, r.yMax, c); VLine(r.xMax, r.y, r.yMax, c);
    }

    private void Line(int x0, int y0, int x1, int y1, Color32 c, int width) {
        int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
        for (int i = 0; i <= steps; i++) {
            float t = steps == 0 ? 0 : (float)i / steps;
            int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
            for (int dy = 0; dy < width; dy++) for (int dx = 0; dx < width; dx++) Set(x + dx, y + dy, c);
        }
    }

    private void Disc(int cx, int cy, int radius, Color32 c) {
        for (int y = -radius; y <= radius; y++) for (int x = -radius; x <= radius; x++) if (x * x + y * y <= radius * radius) Set(cx + x, cy + y, c);
    }
}
