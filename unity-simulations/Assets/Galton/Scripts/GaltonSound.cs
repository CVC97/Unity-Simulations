using UnityEngine;


// The board's sound (galton_plan.md §4.8; off by default, the toolbar's button, as on the Stirling-Motor): a click for
// each ball meeting a pin, a duller tock when one lands on the pile, a softer one for a bead; many voices from a small
// pool of samples, and a rain of clicks whose loudness follows how many balls hit pins per second when single clicks
// can no longer be told apart. Everything follows the motion as seen (slow motion: single clicks). Clips synthesised
// once at the start (Unity Web has no OnAudioFilterRead).
public class GaltonSound : MonoBehaviour {
    [SerializeField] private GaltonController controller;
    [SerializeField] private float volume = 0.6f;
    [SerializeField] private float clickVolume = 0.16f, landVolume = 0.22f, beadVolume = 0.3f, rainVolume = 0.25f;
    [SerializeField] private int maxClicksPerFrame = 3;

    private AudioSource oneShots, rain;
    private AudioClip[] clicks;
    private AudioClip land, beadClip;
    private bool on;
    private float rate;                                                         // pin contacts per real second, smoothed

    public bool On => on;

    public void SetOn(bool value) {
        on = value;
        AudioListener.volume = on ? volume : 0f;
        if (on && !rain.isPlaying) rain.Play();
    }

    void Awake() {
        const int sampleRate = 44100;
        // a steel ball on a steel pin: a short ring at a few kHz; three tunings for variety
        float[] tones = { 3900f, 4700f, 5600f };
        clicks = new AudioClip[tones.Length];
        for (int i = 0; i < tones.Length; i++) {
            float f = tones[i];
            clicks[i] = Clip($"Click{i}", sampleRate, 0.03f, (t, n) => Mathf.Exp(-t / 0.0035f) * (0.7f * Mathf.Sin(2 * Mathf.PI * f * t) + 0.3f * Mathf.Sin(2 * Mathf.PI * 1.47f * f * t)) + 0.25f * Mathf.Exp(-t / 0.0008f) * n);
        }
        // a ball onto the pile: lower and duller
        land = Clip("Land", sampleRate, 0.05f, (t, n) => Mathf.Exp(-t / 0.008f) * (0.6f * Mathf.Sin(2 * Mathf.PI * 1700f * t) + 0.4f * n));
        beadClip = Clip("Bead", sampleRate, 0.06f, (t, n) => Mathf.Exp(-t / 0.012f) * (0.7f * Mathf.Sin(2 * Mathf.PI * 900f * t) + 0.3f * n));
        oneShots = Source(null, false);
        // the rain: a dense random crackle of clicks, looped
        rain = Source(RainClip(sampleRate), true);
        SetOn(false);
    }

    private AudioSource Source(AudioClip clip, bool loop) {
        var s = gameObject.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = loop;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.volume = 0f;
        return s;
    }

    private static AudioClip Clip(string name, int sampleRate, float seconds, System.Func<float, float, float> wave) {
        int n = Mathf.RoundToInt(sampleRate * seconds);
        var data = new float[n];
        var random = new System.Random(7);
        for (int i = 0; i < n; i++) data[i] = wave((float)i / sampleRate, (float)(random.NextDouble() * 2 - 1));
        AudioClip clip = AudioClip.Create(name, n, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // two seconds of clicks at random times (≈ 400 per second), each a short ring
    private static AudioClip RainClip(int sampleRate) {
        int n = sampleRate * 2;
        var data = new float[n];
        var random = new System.Random(11);
        for (int c = 0; c < 800; c++) {
            int at = random.Next(n);
            float f = 3500f + 2500f * (float)random.NextDouble(), a = 0.3f + 0.7f * (float)random.NextDouble();
            for (int i = 0; i < 600; i++) {
                float t = (float)i / sampleRate;
                data[(at + i) % n] += a * Mathf.Exp(-t / 0.003f) * Mathf.Sin(2 * Mathf.PI * f * t);
            }
        }
        float peak = 0f;
        foreach (float v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
        for (int i = 0; i < n; i++) data[i] /= peak;
        AudioClip clip = AudioClip.Create("Rain", n, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    void Update() {
        int pins = 0, lands = 0, beads = 0;
        foreach (GaltonEvent e in controller.FrameEvents) {
            if (e.Type == GaltonEvent.Kind.Pin) pins++;
            else if (e.Type == GaltonEvent.Kind.Land) lands++;
            else beads++;
        }
        if (Time.unscaledDeltaTime > 0f) rate = Mathf.Lerp(rate, pins / Mathf.Max(1e-3f, Time.unscaledDeltaTime), 1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.25f));
        bool running = on && Time.deltaTime > 0f;
        if (running) {
            // single clicks while they can be heard apart, the rain takes over above ≈ 60 per second
            float single = Mathf.Clamp01(1.5f - rate / 60f);
            for (int i = 0; i < Mathf.Min(pins, maxClicksPerFrame); i++) {
                oneShots.pitch = Random.Range(0.92f, 1.08f);
                oneShots.PlayOneShot(clicks[Random.Range(0, clicks.Length)], clickVolume * single);
            }
            for (int i = 0; i < Mathf.Min(lands, 2); i++) oneShots.PlayOneShot(land, landVolume * Mathf.Clamp01(1.3f - rate / 200f));
            if (beads > 0) oneShots.PlayOneShot(beadClip, beadVolume);
        }
        float target = running ? rainVolume * Mathf.Clamp01((rate - 30f) / 300f) : 0f;
        rain.volume = Mathf.MoveTowards(rain.volume, target, Time.unscaledDeltaTime * 0.8f);
    }
}
