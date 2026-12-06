using UnityEngine;


// A small lamp's filament glows with its temperature (DipoleController.LampKelvin: the receiver's, or the Lecher line's
// two): the colour of a black body and the brightness from Planck's law at 580 nm, compressed, into the bloom (the
// Stirling-Motor's CoilGlow via the Elektromotor's MotorLamp); a small point light in the bulb lights its holder. The
// warm accent of the page.
public class DipoleLamp : MonoBehaviour {
    [SerializeField] private DipoleController controller;
    [SerializeField] private DipoleLampKind kind;
    [SerializeField] private Renderer filament;                                 // URP Unlit; its colour is set here
    [SerializeField] private Light glowLight;
    [SerializeField] private Color coldColor = new Color(0.08f, 0.08f, 0.085f);
    [SerializeField] private float referenceKelvin = 2500f;                     // the lamp's rating
    [SerializeField] private float compression = 0.35f;
    [SerializeField] private float emission = 3f;                               // HDR at the rating
    [SerializeField] private float lightIntensity = 0.03f;                      // at the rating
    [SerializeField] private float visibleFromKelvin = 800f;

    private MaterialPropertyBlock block;

    // a black body's colour, sRGB (Mitchell Charity's table, CIE 1964), max channel 1
    private static readonly (float kelvin, Color32 rgb)[] Table = {
        (800f, new Color32(255, 30, 0, 255)), (1000f, new Color32(255, 56, 0, 255)), (1200f, new Color32(255, 83, 0, 255)),
        (1400f, new Color32(255, 101, 0, 255)), (1600f, new Color32(255, 115, 0, 255)), (1800f, new Color32(255, 126, 0, 255)),
        (2000f, new Color32(255, 137, 18, 255)), (2500f, new Color32(255, 161, 72, 255)), (3000f, new Color32(255, 180, 107, 255)),
        (3500f, new Color32(255, 196, 137, 255)),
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
        if (controller.Bench == null) return;
        float kelvin = (float)controller.LampKelvin(kind);
        float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(visibleFromKelvin, visibleFromKelvin + 200f, kelvin));
        float brightness = Mathf.Pow(PlanckRatio(kelvin, referenceKelvin), compression) * fade;
        Color hue = BlackbodyColor(kelvin);
        Color c = coldColor.linear + hue * (emission * brightness);
        c.a = 1f;
        filament.GetPropertyBlock(block);
        block.SetColor("_BaseColor", c.gamma);
        filament.SetPropertyBlock(block);
        if (glowLight != null) {
            glowLight.color = hue.gamma;
            glowLight.intensity = lightIntensity * brightness;
            glowLight.enabled = glowLight.intensity > 0.002f;
        }
    }
}
