using System.Collections.Generic;
using UnityEngine;


// The cradle's sound (cradle_plan.md §4.8; off by default, the toolbar's button, as on the Stirling-Motor): the clack of
// each impact, as loud as its speed; with gaps a short rattle, one click per two-ball collision, spaced as the
// collisions are (at the Tempo); with lead a dull knock. In the Zeitlupe a single clack, slowed down an octave and more.
// Clips synthesised (Unity Web has no OnAudioFilterRead).
public class CradleSound : MonoBehaviour {
    [SerializeField] private CradleController controller;
    [SerializeField] private float volume = 0.6f;
    [SerializeField] private float clackVolume = 0.55f;
    [SerializeField] private float slowedPitch = 0.4f;

    private const int SampleRate = 44100;
    private AudioSource source;
    private AudioClip clack, knock;
    private readonly Dictionary<int, AudioClip> rattles = new Dictionary<int, AudioClip>();
    private bool on;
    private CradleImpact heard;
    private int run = -1;

    public bool On => on;

    public void SetOn(bool value) {
        on = value;
        AudioListener.volume = on ? volume : 0f;
    }

    void Awake() {
        clack = Clip("Clack", 0.06f, Click);
        knock = Clip("Knock", 0.08f, (t, n) => Mathf.Exp(-t / 0.012f) * (0.7f * Mathf.Sin(2 * Mathf.PI * 420f * t) + 0.3f * n));
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        SetOn(false);
    }

    // two hard steel balls: a sharp click with a short ring of the balls' first modes (≈ 50 kHz for Ø 40 mm is far above
    // hearing; what one hears is the frame and the air: a few kHz)
    private static float Click(float t, float n) =>
        Mathf.Exp(-t / 0.0009f) * n * 0.6f +
        Mathf.Exp(-t / 0.006f) * (0.5f * Mathf.Sin(2 * Mathf.PI * 3400f * t) + 0.3f * Mathf.Sin(2 * Mathf.PI * 5150f * t)) +
        Mathf.Exp(-t / 0.02f) * 0.12f * Mathf.Sin(2 * Mathf.PI * 1250f * t);

    private static AudioClip Clip(string name, float seconds, System.Func<float, float, float> wave) {
        int n = Mathf.RoundToInt(SampleRate * seconds);
        var data = new float[n];
        var random = new System.Random(3);
        for (int i = 0; i < n; i++) data[i] = wave((float)i / SampleRate, (float)(random.NextDouble() * 2 - 1));
        Normalise(data);
        AudioClip clip = AudioClip.Create(name, n, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static void Normalise(float[] data) {
        float peak = 1e-6f;
        foreach (float v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
        for (int i = 0; i < data.Length; i++) data[i] /= peak;
    }

    // `count` clicks `spacing` ms apart (cached by both)
    private AudioClip Rattle(int count, float spacingMs) {
        int key = count * 1000 + Mathf.Clamp(Mathf.RoundToInt(spacingMs), 1, 999);
        if (rattles.TryGetValue(key, out AudioClip cached)) return cached;
        float spacing = Mathf.Clamp(spacingMs, 1, 999) / 1000f;
        int n = Mathf.RoundToInt(SampleRate * (0.06f + spacing * (count - 1)));
        var data = new float[n];
        var random = new System.Random(5);
        for (int c = 0; c < count; c++) {
            int start = Mathf.RoundToInt(c * spacing * SampleRate);
            float gain = 1f - 0.12f * c;
            for (int i = 0; start + i < n && i < SampleRate * 0.06f; i++) {
                data[start + i] += gain * Click((float)i / SampleRate, (float)(random.NextDouble() * 2 - 1));
            }
        }
        Normalise(data);
        AudioClip clip = AudioClip.Create("Rattle" + key, n, 1, SampleRate, false);
        clip.SetData(data, 0);
        rattles[key] = clip;
        return clip;
    }

    void Update() {
        CradleModel m = controller.Model;
        if (m == null) return;
        CradleImpact shown = m.Tally.Shown;
        if (controller.Run != run) {
            run = controller.Run;
            heard = shown;
            return;
        }
        if (shown == null || shown == heard) return;
        heard = shown;
        if (!on || Time.deltaTime <= 0f) return;
        float loudness = clackVolume * Mathf.Clamp01(Mathf.Sqrt((float)shown.IncomingSpeed / 1.2f));
        bool lead = false;
        foreach (CradleMaterial material in m.Materials) lead |= material.Plastic;
        bool slowed = controller.SlowMotionOn && controller.Slowdown < 0.05f;
        source.pitch = slowed ? slowedPitch : Random.Range(0.95f, 1.05f);
        if (lead) {
            source.PlayOneShot(knock, loudness);
        } else if (controller.Gaps && !slowed && m.Pairs > 1) {
            // the collisions follow each other a gap's flight apart, in real time at the Tempo
            float flight = (float)((m.Spacing - 2 * CradleGeometry.Radius) / System.Math.Max(0.05, shown.IncomingSpeed));
            source.PlayOneShot(Rattle(m.Pairs, 1000f * flight / Mathf.Max(controller.TimeFactor, 0.01f)), loudness);
        } else {
            source.PlayOneShot(clack, loudness);
        }
    }
}
