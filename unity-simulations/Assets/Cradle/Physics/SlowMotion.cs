using System;


// The Zeitlupe beim Stoß (cradle_plan.md §3): the controller's own time factor, never Unity's time scale. With it on,
// the factor follows the smallest gap between neighbours that approach or part with some speed:
//   f = clamp(g / (|v| τ), f_min, 1)
// so the gap shrinks exponentially in (Tempo-scaled) real time, τ apart: the swing brakes visibly over its last few
// centimetres. While a contact that began at speed presses, f = f_min (≈ 12 000 times slower: 120 µs take 1.5 s). The
// factor falls at once but rises at most by e per τ, so the run-up after a contact is as smooth as the braking.
// Pairs slower than `MinSpeed` don't count (the gentle touches of balls already moving together).
public sealed class SlowMotion {
    public double Tau = 0.05;                           // s of real time per e-fold of the gap
    public double MinFactor = 8e-5;
    public double MinSpeed = 0.05;                      // m/s; the controller sets ≈ a tenth of the release speed
    public bool Enabled = true;
    public double Factor { get; private set; } = 1;     // the present one: simulated seconds per real second (before the Tempo)
    public bool Lagging { get; private set; }

    private bool[] significant = new bool[0];           // per pair: pressed by a contact that began fast

    public void Reset() {
        Factor = 1;
        Array.Clear(significant, 0, significant.Length);
    }

    // the factor the state asks for
    public double Target(CradleModel m) {
        if (!Enabled) return 1;
        if (significant.Length != m.Pairs) significant = new bool[m.Pairs];
        double f = 1;
        for (int k = 0; k < m.Pairs; k++) {
            double w = Math.Abs(m.Closing[k]);
            bool pressed = m.Force[k] > m.Tally.ForceOn;
            if (!pressed) significant[k] = false;
            else if (!significant[k] && m.Closing[k] > MinSpeed) significant[k] = true;
            if (significant[k]) { f = MinFactor; continue; }
            if (w < MinSpeed) continue;
            double gap = Math.Max(0, -(m.Overlap[k] - m.Memory[k].DeltaP));
            f = Math.Min(f, gap / (w * Tau));
        }
        return Math.Max(MinFactor, Math.Min(1, f));
    }

    // advances the model by `realSeconds` of (Tempo-scaled) real time; at most `maxSteps` steps, else Lagging. Returns
    // the simulated seconds.
    public double Advance(CradleModel m, double realSeconds, int maxSteps) {
        double left = realSeconds, simulated = 0;
        int steps = 0;
        while (left > 1e-12) {
            if (steps >= maxSteps) {
                Lagging = true;
                return simulated;
            }
            double target = Target(m);
            if (target < Factor) Factor = target;
            double dt = Math.Min(m.NextStep(), left * Factor);
            m.Step(dt);
            simulated += dt;
            double used = dt / Factor;
            left -= used;
            Factor = Math.Min(target >= Factor ? target : Factor, Factor * Math.Exp(used / Tau));
            if (!Enabled) Factor = 1;
            steps++;
        }
        Lagging = false;
        return simulated;
    }
}
