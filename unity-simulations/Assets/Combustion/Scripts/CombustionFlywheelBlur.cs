using UnityEngine;


// The Stirling-Motor's FlywheelBlur for this engine: at speed the spokes alias (at 2000 rpm and 60 fps the wheel turns
// 200° per frame), so a blurred disc (the spokes smeared round, a radial alpha texture) takes over as the angle turned
// per frame grows; the spokes hide at half. From the true motion, not the drawn (slowed) one: the blur is what a camera
// at this frame rate would see. The stroboscope freezes the wheel: then the spokes are drawn sharp.
public class CombustionFlywheelBlur : MonoBehaviour {
    [SerializeField] private CombustionController controller;
    [SerializeField] private Renderer disc;
    [SerializeField] private Renderer[] spokes;
    [SerializeField] private int spokeCount = 6;
    [SerializeField] private float fromShare = 0.12f, fullShare = 0.45f;        // of the spoke spacing per frame
    [SerializeField] private float smoothing = 0.15f;                           // s

    private MaterialPropertyBlock block;
    private Color baseColor;
    private float amount;


    void Awake() {
        block = new MaterialPropertyBlock();
        baseColor = disc.sharedMaterial.GetColor("_BaseColor");
    }

    void LateUpdate() {
        float spacing = 2 * Mathf.PI / spokeCount;
        float perFrame = Mathf.Abs(controller.SeenDeltaAngle);
        float target = controller.StrobeActive ? 0f
            : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fromShare * spacing, fullShare * spacing, perFrame));
        if (Time.unscaledDeltaTime > 0f && Time.deltaTime > 0f) {
            amount = Mathf.Lerp(amount, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime / smoothing));
        }
        bool showDisc = amount > 0.01f;
        disc.enabled = showDisc;
        if (showDisc) {
            Color c = baseColor;
            c.a *= amount;
            block.SetColor("_BaseColor", c);
            disc.SetPropertyBlock(block);
        }
        bool showSpokes = amount < 0.5f;
        foreach (Renderer r in spokes) {
            if (r.enabled != showSpokes) r.enabled = showSpokes;
        }
    }
}
