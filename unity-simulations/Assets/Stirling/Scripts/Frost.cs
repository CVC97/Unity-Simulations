using UnityEngine;


// Frost on the head in the Kältemaschine tab: below 0 °C white crystals grow on the glass around the expansion space
// and on the cap, melting again when it warms. A shell just outside the glass with an alpha-clipped noise texture: the
// clip threshold falls as the frost grows, so it spreads from the noise's peaks (a dissolve). Grows and melts in
// simulated time, faster the further the head is from 0 °C.
public class Frost : MonoBehaviour {
    [SerializeField] private StirlingController controller;
    [SerializeField] private Renderer[] shells;                                 // URP Lit, alpha clipping
    [SerializeField] private float growPerKelvinSecond = 0.004f;                // amount per s and K below freezing
    [SerializeField] private float meltPerKelvinSecond = 0.01f;
    [SerializeField] private float maxCover = 0.92f;

    private MaterialPropertyBlock block;
    private float amount;
    private int lastRun = -1;

    public float Amount => amount;


    void Awake() => block = new MaterialPropertyBlock();

    void LateUpdate() {
        StirlingModel m = controller.Model;
        if (m == null) return;
        if (controller.Run != lastRun) {                                        // a fresh start: no frost
            lastRun = controller.Run;
            amount = 0f;
        }
        float dt = Time.deltaTime * controller.ActualTimeFactor;
        float below = 273.15f - (float)m.HotTemperature;
        amount += below > 0 ? growPerKelvinSecond * below * dt * (1f - amount) : meltPerKelvinSecond * below * dt;
        amount = Mathf.Clamp01(amount);

        bool visible = amount > 0.01f;
        foreach (Renderer r in shells) {
            r.enabled = visible;
            if (!visible) continue;
            r.GetPropertyBlock(block);
            block.SetFloat("_Cutoff", 1f - maxCover * amount);
            r.SetPropertyBlock(block);
        }
    }
}
