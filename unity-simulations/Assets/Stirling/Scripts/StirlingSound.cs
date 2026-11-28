using UnityEngine;


// The engine's sound, the site's first (roadmap §5: off by default, a toolbar button; browsers start audio only after a
// click, and the button is one). Synced to the crank, from the state: a soft knock per turn at the piston's bottom
// dead centre, the gas hissing through the gap ∝ the flow, a low hum of the heater ∝ its power, the motor's whine in
// the driven tabs. Unity Web plays AudioClips through Web Audio but has no OnAudioFilterRead, so the clips are
// synthesised once at the start (AudioClip.Create) and only triggered, pitched and faded here.
// Everything follows the motion as seen: in slow motion the knocks come slowly and the hiss sinks.
public class StirlingSound : MonoBehaviour {
    [SerializeField] private StirlingController controller;
    [SerializeField] private float volume = 0.6f;
    [SerializeField] private float knockVolume = 0.5f;
    [SerializeField] private float hissVolume = 0.12f;
    [SerializeField] private float humVolume = 0.05f;
    [SerializeField] private float motorVolume = 0.08f;
    [SerializeField] private float minKnockInterval = 0.035f;                   // s: faster, they'd only buzz

    private AudioSource knock, hiss, hum, motor;
    private AudioClip knockClip;
    private bool on;
    private double lastAngle;
    private float lastKnock;
    private int lastRun = -1;

    public bool On => on;

    public void SetOn(bool value) {
        on = value;
        AudioListener.volume = on ? volume : 0f;
        if (on) {
            foreach (AudioSource s in new[] { hiss, hum, motor }) if (!s.isPlaying) s.Play();
        }
    }


    void Awake() {
        const int rate = 44100;
        knockClip = Clip("Knock", rate, 0.09f, Knock, false);
        knock = Source(null, false);
        hiss = Source(Clip("Hiss", rate, 2f, Hiss, true), true);
        hum = Source(Clip("Hum", rate, 1f, Hum, false), true);
        motor = Source(Clip("Motor", rate, 1f, Whine, false), true);
        SetOn(false);
    }

    private AudioSource Source(AudioClip clip, bool loop) {
        var s = gameObject.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = loop;
        s.playOnAwake = false;
        s.spatialBlend = 0f;                                                    // 2D: the page is the room
        s.volume = 0f;
        return s;
    }

    private static AudioClip Clip(string name, int rate, float seconds, System.Func<float, float, float> wave, bool lowPass) {
        int n = Mathf.RoundToInt(rate * seconds);
        var data = new float[n];
        var random = new System.Random(3);
        float state = 0f;
        for (int i = 0; i < n; i++) {
            float t = (float)i / rate;
            float noise = (float)(random.NextDouble() * 2 - 1);
            state = lowPass ? 0.92f * state + 0.08f * noise : noise;           // the hiss: noise, a little low-passed
            data[i] = wave(t, state);
        }
        // a seamless loop: fade the ends into each other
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

    // a damped low thump with a click on top
    private static float Knock(float t, float noise) =>
        0.8f * Mathf.Exp(-t / 0.018f) * Mathf.Sin(2 * Mathf.PI * 95f * t) + 0.25f * Mathf.Exp(-t / 0.003f) * noise;
    private static float Hiss(float t, float filtered) => 2.5f * filtered;
    // mains hum of the heater's transformer: 100 Hz and its harmonics
    private static float Hum(float t, float noise) =>
        0.6f * Mathf.Sin(2 * Mathf.PI * 100f * t) + 0.25f * Mathf.Sin(2 * Mathf.PI * 200f * t) + 0.1f * Mathf.Sin(2 * Mathf.PI * 300f * t);
    // the motor at 1500 rpm: 25 Hz rotation, 300 Hz slot whine
    private static float Whine(float t, float noise) =>
        0.35f * Mathf.Sin(2 * Mathf.PI * 300f * t) + 0.25f * Mathf.Sin(2 * Mathf.PI * 25f * t) + 0.05f * noise;


    void Update() {
        StirlingModel m = controller.Model;
        if (m == null) return;
        if (controller.Run != lastRun) {
            lastRun = controller.Run;
            lastAngle = m.Angle;
        }
        bool running = Time.deltaTime > 0f;                                     // paused: silence (but the hum)
        float seen = Mathf.Abs(controller.SeenAngularSpeed);                    // rad per real second
        float turnsPerSecond = seen / (2 * Mathf.PI);

        // a knock every time the piston passes its bottom dead centre (θ − α = π), in either sense
        double bottom = m.Geometry.PhaseLead + Mathf.PI;
        double a0 = (lastAngle - bottom) / (2 * Mathf.PI), a1 = (m.Angle - bottom) / (2 * Mathf.PI);
        if (on && running && System.Math.Floor(a0) != System.Math.Floor(a1) && Time.unscaledTime - lastKnock > minKnockInterval) {
            knock.pitch = Random.Range(0.94f, 1.06f);
            knock.PlayOneShot(knockClip, knockVolume * Mathf.Clamp01(0.4f + turnsPerSecond / 8f));
            lastKnock = Time.unscaledTime;
        }
        lastAngle = m.Angle;

        // the hiss with the gas flow through the gap: ∝ speed, its pitch rising with it
        float flow = Mathf.Clamp01(turnsPerSecond / 12f);
        Fade(hiss, running ? hissVolume * flow : 0f, 0.7f + 0.8f * flow);
        Fade(hum, humVolume * Mathf.Clamp01(controller.HeaterPower / 300f), 1f);
        bool driven = controller.Operation == StirlingController.Mode.Driven;
        float motorSpeed = Mathf.Abs((float)m.AngularVelocity) * 2.5f / (2 * Mathf.PI * 25f);   // share of 1500 rpm
        Fade(motor, driven && running ? motorVolume * Mathf.Clamp01(motorSpeed * 2f) : 0f,
             Mathf.Clamp(motorSpeed * controller.ActualTimeFactor, 0.2f, 3f));
    }

    private static void Fade(AudioSource s, float target, float pitch) {
        s.volume = Mathf.MoveTowards(s.volume, target, Time.unscaledDeltaTime * 0.8f);
        s.pitch = pitch;
    }
}
