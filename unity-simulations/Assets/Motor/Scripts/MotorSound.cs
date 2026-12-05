using UnityEngine;


// The machine's sound (motor_plan.md §4.7; off by default, the toolbar's button, as on the Stirling-Motor): the
// armature's whine rising with its speed, louder with the current (the magnetic hum of the loaded machine); the crackle
// of every spark drawn at the commutator, as loud as its energy; the drive's hum while the belt is on. The swing and the
// lamp are silent. Clips synthesised once at the start (Unity Web has no OnAudioFilterRead).
public class MotorSound : MonoBehaviour {
    [SerializeField] private MotorController controller;
    [SerializeField] private MotorSpark spark;
    [SerializeField] private float volume = 0.6f;
    [SerializeField] private float whineVolume = 0.09f, crackleVolume = 0.35f, driveVolume = 0.07f;

    private AudioSource oneShots, whine, drive;
    private AudioClip crackle;
    private bool on;
    private int lastSpark;

    public bool On => on;

    public void SetOn(bool value) {
        on = value;
        AudioListener.volume = on ? volume : 0f;
        if (on) foreach (AudioSource s in new[] { whine, drive }) if (!s.isPlaying) s.Play();
    }

    void Awake() {
        const int rate = 44100;
        crackle = Clip("Crackle", rate, 0.05f, (t, n) => Mathf.Exp(-t / 0.006f) * n + 0.3f * Mathf.Exp(-t / 0.002f) * Mathf.Sin(2 * Mathf.PI * 3200f * t), false);
        oneShots = Source(null, false);
        // the whine: the armature's two poles and the commutator's ticks at a nominal speed, pitched with the speed
        whine = Source(Clip("Whine", rate, 1f, (t, n) => 0.5f * Mathf.Sin(2 * Mathf.PI * 200f * t) + 0.25f * Mathf.Sin(2 * Mathf.PI * 400f * t) + 0.05f * n, true), true);
        drive = Source(Clip("Drive", rate, 1f, (t, n) => 0.45f * Mathf.Sin(2 * Mathf.PI * 100f * t) + 0.2f * Mathf.Sin(2 * Mathf.PI * 300f * t) + 0.04f * n, true), true);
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

    // noise low-passed or white; loops faded into themselves
    private static AudioClip Clip(string name, int rate, float seconds, System.Func<float, float, float> wave, bool lowPass) {
        int n = Mathf.RoundToInt(rate * seconds);
        var data = new float[n];
        var random = new System.Random(5);
        float state = 0f;
        for (int i = 0; i < n; i++) {
            float t = (float)i / rate;
            float noise = (float)(random.NextDouble() * 2 - 1);
            state = lowPass ? 0.9f * state + 0.1f * noise : noise;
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
        MachineModel m = controller.Machine;
        if (m == null) return;
        bool running = Time.deltaTime > 0f && !controller.IsSwing;
        float turnsPerSecond = Mathf.Abs(controller.SeenAngularSpeed) / (2 * Mathf.PI);
        if (spark != null && spark.Shown != lastSpark) {
            lastSpark = spark.Shown;
            if (on && running) {
                oneShots.pitch = Random.Range(0.85f, 1.15f);
                oneShots.PlayOneShot(crackle, crackleVolume * Mathf.Sqrt(Mathf.Clamp01(spark.LastShownEnergy / 0.02f)));
            }
        }
        float load = Mathf.Clamp01(Mathf.Abs(controller.TerminalCurrent) / 2f);
        Fade(whine, running ? whineVolume * Mathf.Clamp01(turnsPerSecond / 4f) * (0.5f + 0.5f * load) : 0f, Mathf.Clamp(turnsPerSecond / 12f, 0.2f, 2f));
        bool driving = running && controller.DriveFitted && controller.DriveEngaged;
        Fade(drive, driving ? driveVolume * Mathf.Clamp01(turnsPerSecond / 4f) : 0f, Mathf.Clamp(turnsPerSecond / 10f, 0.3f, 2f));
    }

    private static void Fade(AudioSource s, float target, float pitch) {
        s.volume = Mathf.MoveTowards(s.volume, target, Time.unscaledDeltaTime * 0.8f);
        s.pitch = pitch;
    }
}
