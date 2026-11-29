using UnityEngine;


// The engine's sound (combustion_plan.md §4.6; off by default, the toolbar's button, as on the Stirling-Motor): once per
// two turns the firing — petrol a soft low thump, diesel a hard knock with a click on top (its premixed spike); a
// knocking cycle adds the metallic ping of the chamber's ringing (≈ 6.5 kHz); the exhaust's bark when its valve opens,
// louder the higher the pressure it releases; the intake's hiss, louder when throttled; the dynamometer's hum on the
// bench, the starter's whine while it cranks. Clips synthesised once at the start (Unity Web has no
// OnAudioFilterRead), triggered at the crank angles as seen: in slow motion the strokes come slowly.
public class CombustionSound : MonoBehaviour {
    [SerializeField] private CombustionController controller;
    [SerializeField] private float volume = 0.6f;
    [SerializeField] private float thumpVolume = 0.55f, clatterVolume = 0.45f, pingVolume = 0.25f, barkVolume = 0.3f;
    [SerializeField] private float hissVolume = 0.08f, humVolume = 0.06f, starterVolume = 0.12f;
    [SerializeField] private float minInterval = 0.03f;                         // s: faster, they'd only buzz

    private AudioSource oneShots, hiss, hum, starter;
    private AudioClip thump, clatter, ping, bark;
    private bool on;
    private double lastAngle;
    private float lastFiring, lastBark;
    private int lastRun = -1;

    public bool On => on;

    public void SetOn(bool value) {
        on = value;
        AudioListener.volume = on ? volume : 0f;
        if (on) foreach (AudioSource s in new[] { hiss, hum, starter }) if (!s.isPlaying) s.Play();
    }


    void Awake() {
        const int rate = 44100;
        thump = Clip("Thump", rate, 0.14f, (t, n) => 0.9f * Mathf.Exp(-t / 0.03f) * Mathf.Sin(2 * Mathf.PI * 70f * t) + 0.15f * Mathf.Exp(-t / 0.006f) * n, true);
        clatter = Clip("Clatter", rate, 0.12f, (t, n) => 0.7f * Mathf.Exp(-t / 0.02f) * Mathf.Sin(2 * Mathf.PI * 110f * t) + 0.5f * Mathf.Exp(-t / 0.004f) * n
                                                       + 0.25f * Mathf.Exp(-t / 0.01f) * Mathf.Sin(2 * Mathf.PI * 1900f * t), false);
        ping = Clip("Ping", rate, 0.08f, (t, n) => Mathf.Exp(-t / 0.015f) * (Mathf.Sin(2 * Mathf.PI * 6500f * t) + 0.4f * Mathf.Sin(2 * Mathf.PI * 10800f * t)), false);
        bark = Clip("Bark", rate, 0.1f, (t, n) => Mathf.Exp(-t / 0.025f) * (0.7f * n + 0.4f * Mathf.Sin(2 * Mathf.PI * 140f * t)), true);
        oneShots = Source(null, false);
        hiss = Source(Clip("Hiss", rate, 2f, (t, n) => 2.5f * n, true), true);
        hum = Source(Clip("Hum", rate, 1f, (t, n) => 0.5f * Mathf.Sin(2 * Mathf.PI * 100f * t) + 0.2f * Mathf.Sin(2 * Mathf.PI * 300f * t), false), true);
        starter = Source(Clip("Starter", rate, 1f, (t, n) => 0.4f * Mathf.Sin(2 * Mathf.PI * 420f * t) + 0.25f * Mathf.Sin(2 * Mathf.PI * 35f * t) + 0.1f * n, false), true);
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

    // noise low-passed for the hiss and the bark, white for the clicks; loops faded into themselves
    private static AudioClip Clip(string name, int rate, float seconds, System.Func<float, float, float> wave, bool lowPass) {
        int n = Mathf.RoundToInt(rate * seconds);
        var data = new float[n];
        var random = new System.Random(3);
        float state = 0f;
        for (int i = 0; i < n; i++) {
            float t = (float)i / rate;
            float noise = (float)(random.NextDouble() * 2 - 1);
            state = lowPass ? 0.92f * state + 0.08f * noise : noise;
            data[i] = wave(t, state);
        }
        if (seconds >= 1f) {
            int fade = rate / 50;
            for (int i = 0; i < fade; i++) {
                float a = (float)i / fade;
                data[i] = data[i] * a + data[n - fade + i] * (1 - a);
            }
            System.Array.Resize(ref data, n - fade);
            n -= fade;
        }
        AudioClip clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }


    void Update() {
        CombustionModel m = controller.Model;
        if (m == null) return;
        double angle = controller.DisplayAngle;
        if (controller.Run != lastRun) { lastRun = controller.Run; lastAngle = angle; }
        bool running = Time.deltaTime > 0f;
        float turnsPerSecond = Mathf.Abs(controller.SeenAngularSpeed) / (2 * Mathf.PI);

        if (on && running && angle > lastAngle) {
            CombustionGeometry g = m.Geometry;
            // the firing, just after its TDC (as seen); only if the cycle burnt
            if (Passed(lastAngle, angle, 372) && Time.unscaledTime - lastFiring > minInterval) {
                CombustionController.Moment s = controller.MomentAt(angle);
                if (s.BurntShare > 0.05f) {
                    bool diesel = s.Diesel;
                    float load = Mathf.Clamp01(controller.Load);
                    oneShots.pitch = Random.Range(0.95f, 1.05f);
                    oneShots.PlayOneShot(diesel ? clatter : thump, (diesel ? clatterVolume * (1.1f - 0.4f * load) : thumpVolume * (0.4f + 0.6f * load)));
                    if (s.SinceKnock >= 0f) oneShots.PlayOneShot(ping, pingVolume);
                    lastFiring = Time.unscaledTime;
                }
            }
            // the exhaust valve opens: a bark with the pressure it lets out
            if (Passed(lastAngle, angle, g.ExhaustOpensDeg) && Time.unscaledTime - lastBark > minInterval) {
                float pressure = controller.MomentAt(angle).Pressure;
                oneShots.PlayOneShot(bark, barkVolume * Mathf.Clamp01((pressure / 1e5f - 1f) / 5f));
                lastBark = Time.unscaledTime;
            }
        }
        lastAngle = angle;

        // the intake's hiss: with the speed, louder when the throttle is nearly shut (the plenum far below ambient)
        float throttled = Mathf.Clamp01(1f - (float)(m.PlenumPressure / m.Parameters.AmbientPressure));
        Fade(hiss, running ? hissVolume * Mathf.Clamp01(turnsPerSecond / 30f) * (0.4f + 1.2f * throttled) : 0f, 0.7f + 0.6f * Mathf.Clamp01(turnsPerSecond / 30f));
        bool bench = controller.Operation == CombustionController.Mode.Bench;
        Fade(hum, bench && running ? humVolume * Mathf.Clamp01(turnsPerSecond / 20f) : 0f, Mathf.Clamp(turnsPerSecond / 33f, 0.3f, 1.5f));
        Fade(starter, controller.Cranking && running ? starterVolume : 0f, Mathf.Clamp(0.5f + turnsPerSecond / 6f, 0.3f, 1.5f));
    }

    // crossed the cycle angle (deg) between two unwrapped crank angles
    private static bool Passed(double from, double to, double deg) {
        double a = deg * Mathf.Deg2Rad, cycle = 4 * Mathf.PI;
        return System.Math.Floor((from - a) / cycle) != System.Math.Floor((to - a) / cycle);
    }

    private static void Fade(AudioSource s, float target, float pitch) {
        s.volume = Mathf.MoveTowards(s.volume, target, Time.unscaledDeltaTime * 0.8f);
        s.pitch = pitch;
    }
}
