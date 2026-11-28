using UnityEngine;


// The heating coil glows with its temperature (StirlingModel.CoilTemperature): the colour of a black body, the
// brightness from Planck's law at 580 nm (compressed: the eye and the camera adapt, raw Planck would leave a running
// engine's coil all but dark), into the bloom. A small point light at the coil lights the inside of the glass, the
// displacer's top and the cap from within: the one warm light in a grey world (roadmap §5). So the glow is physics,
// not decoration: it dims when the engine is loaded hard and draws more heat from the head.
// Also gives the hue to the gas motes, so "warm = hot" means the same everywhere on the page.
public class CoilGlow : MonoBehaviour {
    [SerializeField] private StirlingController controller;
    [SerializeField] private Renderer coil;                                     // URP Unlit; its colour is set here
    [SerializeField] private Light glowLight;
    [SerializeField] private Color coldColor = new Color(0.16f, 0.16f, 0.17f);  // the bare wire, unlit
    [SerializeField] private float referenceKelvin = 1100f;                     // brightness 1 here (running at 200 W ≈ 1030 K, at rest ≈ 1260 K)
    [SerializeField] private float compression = 0.4f;                          // power on Planck's ratio
    // Carlo's screenshots (2026-11-28): at 3.5 / 8 / 0.35 the coil at rest was 8 × the bloom threshold (1) and its
    // light turned the whole head and the jacket orange. Now it blooms a little when running, at most 2.5 × at rest.
    [SerializeField] private float emission = 2f;                               // HDR at the reference
    [SerializeField] private float maxEmission = 2.5f;
    [SerializeField] private float lightIntensity = 0.06f;                      // at the reference
    [SerializeField] private float visibleFromKelvin = 750f;                    // below: no glow at all (Draper point ≈ 800 K)

    private MaterialPropertyBlock block;

    // the hue of the glow now (linear, max channel 1), for the gas motes
    public static Color Hue { get; private set; } = new Color(1f, 0.35f, 0.08f);

    // a black body's colour, sRGB (Mitchell Charity's table, CIE 1964), max channel 1; from 800 K on
    private static readonly (float kelvin, Color32 rgb)[] Table = {
        (800f, new Color32(255, 30, 0, 255)), (1000f, new Color32(255, 56, 0, 255)), (1200f, new Color32(255, 83, 0, 255)),
        (1400f, new Color32(255, 101, 0, 255)), (1600f, new Color32(255, 115, 0, 255)), (1800f, new Color32(255, 126, 0, 255)),
        (2000f, new Color32(255, 137, 18, 255)), (2500f, new Color32(255, 161, 72, 255)), (3000f, new Color32(255, 180, 107, 255)),
    };

    public static Color BlackbodyColor(float kelvin) {
        if (kelvin <= Table[0].kelvin) return ((Color)Table[0].rgb).linear;
        for (int i = 1; i < Table.Length; i++) {
            if (kelvin <= Table[i].kelvin) {
                float t = Mathf.InverseLerp(Table[i - 1].kelvin, Table[i].kelvin, kelvin);
                return Color.Lerp(Table[i - 1].rgb, Table[i].rgb, t).linear;
            }
        }
        return ((Color)Table[Table.Length - 1].rgb).linear;
    }

    // Planck's spectral radiance at 580 nm relative to the reference temperature (hc/λk = 24 800 K)
    public static float PlanckRatio(float kelvin, float reference) {
        const float c2 = 24800f;
        if (kelvin < 300f) return 0f;
        return (Mathf.Exp(c2 / reference) - 1f) / (Mathf.Exp(c2 / kelvin) - 1f);
    }


    void Awake() => block = new MaterialPropertyBlock();

    void LateUpdate() {
        if (controller.Model == null) return;
        float kelvin = (float)controller.Model.CoilTemperature;
        float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(visibleFromKelvin, visibleFromKelvin + 150f, kelvin));
        float brightness = Mathf.Pow(PlanckRatio(kelvin, referenceKelvin), compression) * fade;
        Color hue = BlackbodyColor(kelvin);
        Hue = hue;

        Color c = coldColor.linear + hue * Mathf.Min(maxEmission, emission * brightness);
        c.a = 1f;
        coil.GetPropertyBlock(block);
        block.SetColor("_BaseColor", c.gamma);                                  // Unlit takes sRGB; HDR above 1 blooms
        coil.SetPropertyBlock(block);

        if (glowLight != null) {
            glowLight.color = hue.gamma;
            glowLight.intensity = lightIntensity * Mathf.Min(maxEmission / emission, brightness);
            glowLight.enabled = glowLight.intensity > 0.002f;
        }
    }
}
