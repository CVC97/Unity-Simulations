using System;


// One impact (cradle_plan.md §3, outputs): from the first contact that closes faster than `MinSpeed` until no contact
// has pressed for `QuietSeconds`. With gaps that is the whole sequence of two-ball collisions; touching, the pulse
// through the row and whatever small knocks follow at once.
public sealed class CradleImpact {
    public double StartTime, LastContactTime;           // s simulated
    public double IncomingSpeed;                        // m/s, the fastest ball as it began
    public double[] ContactSeconds;                     // per pair, its longest single contact in the impact
    public double PeakForce;                            // N, of any pair
    public double MaxOverlap;                           // m, of any pair
    public double[] VelocitiesAfter;                    // m/s along the row, each ball's as its last contact opened
    public double EnergyBefore, EnergyAfter;            // J
    public double MomentumBefore, MomentumAfter;        // kg m/s along the row
    public bool Finished;
    public double Duration => LastContactTime - StartTime;
}


// The impacts' bookkeeping and the record for the bench oscilloscope (the contact forces against time from the first
// contact), updated after every step of the model.
public sealed class CradleTally {
    public double ForceOn = 1.0;                        // N: a pair counts as pressed above this
    public double QuietSeconds = 0.1;                   // s: an impact ends after this without a pressed pair (a broken-up
                                                        // row meets in groups tens of ms apart: one clack per half swing)
    public double MinSpeed = 0.02;                      // m/s: only a contact closing faster starts an impact (the model
                                                        // sets a tenth of the release speed: the touches of balls
                                                        // already moving together are not impacts)

    public int Impacts { get; private set; }
    public CradleImpact Current { get; private set; }   // null between impacts
    public CradleImpact Last { get; private set; }      // the last finished one
    public CradleImpact First { get; private set; }     // the first finished one of the run
    public CradleImpact Shown => Current ?? Last;
    public readonly CradleRecord Record;

    private readonly CradleModel model;
    private readonly bool[] pressed;
    private readonly bool[] ballPressed;
    private readonly double[] pressedFor;               // s, the running contact of each pair
    private bool wasActive;
    private double lastActive;

    public CradleTally(CradleModel model) {
        this.model = model;
        pressed = new bool[model.Pairs];
        ballPressed = new bool[model.N];
        pressedFor = new double[model.Pairs];
        Record = new CradleRecord(model.Pairs);
    }

    public void Reset() {
        Impacts = 0;
        Current = null;
        Last = null;
        First = null;
        Array.Clear(pressed, 0, pressed.Length);
        wasActive = false;
        Record.Clear();
    }

    // after a step of dt
    public void Observe(double dt) {
        CradleModel m = model;
        bool active = false, startNow = false;
        for (int k = 0; k < m.Pairs; k++) {
            bool p = m.Force[k] > ForceOn;
            if (p && !pressed[k] && m.Closing[k] > MinSpeed && Current == null) startNow = true;
            pressed[k] = p;
            active |= p;
        }
        if (startNow) Begin();
        if (Current == null) return;

        CradleImpact im = Current;
        for (int k = 0; k < m.Pairs; k++) {
            if (!pressed[k]) { pressedFor[k] = 0; continue; }
            pressedFor[k] += dt;
            im.ContactSeconds[k] = Math.Max(im.ContactSeconds[k], pressedFor[k]);
            im.PeakForce = Math.Max(im.PeakForce, m.Force[k]);
            im.MaxOverlap = Math.Max(im.MaxOverlap, m.Overlap[k]);
        }
        // a ball whose contacts all opened leaves with the velocity it has now (later the swing changes it)
        for (int i = 0; i < m.N; i++) {
            bool now = (i > 0 && pressed[i - 1]) || (i < m.Pairs && pressed[i]);
            if (ballPressed[i] && !now) im.VelocitiesAfter[i] = m.VelocityX(i);
            ballPressed[i] = now;
        }
        if (active) {
            lastActive = m.Time;
            im.LastContactTime = m.Time;
        } else if (wasActive) {
            im.EnergyAfter = m.Energy();
            im.MomentumAfter = m.MomentumX();
        }
        wasActive = active;
        Record.Add(m.Time - im.StartTime, m.Force);
        if (!active && m.Time - lastActive > QuietSeconds) {
            im.Finished = true;
            Last = im;
            if (First == null) First = im;
            Current = null;
            Impacts++;
        }
    }

    private void Begin() {
        CradleModel m = model;
        var im = new CradleImpact {
            StartTime = m.Time - m.LastStep,
            ContactSeconds = new double[m.Pairs],
            VelocitiesAfter = new double[m.N],
        };
        for (int i = 0; i < m.N; i++) {
            im.IncomingSpeed = Math.Max(im.IncomingSpeed, Math.Abs(m.VelocityX(i)));
            im.VelocitiesAfter[i] = m.VelocityX(i);                       // a ball never touched keeps its own
            ballPressed[i] = false;
        }
        im.EnergyBefore = m.Energy();
        im.MomentumBefore = m.MomentumX();
        im.LastContactTime = m.Time;
        Array.Clear(pressedFor, 0, pressedFor.Length);
        Current = im;
        lastActive = m.Time;
        wasActive = false;
        Record.Clear();
        Record.Add(0, m.Force);
    }
}


// The forces of every pair against the time since the impact began, as a storage oscilloscope keeps them: a sample
// per step while the steps are small, thinned to every other one (and the interval doubled) when it fills up.
public sealed class CradleRecord {
    public const int Capacity = 4096;
    public readonly int Pairs;
    public readonly double[] Times = new double[Capacity];
    public readonly float[][] Forces;
    public int Count { get; private set; }
    public double Interval { get; private set; } = 2.5e-7;
    public int Version { get; private set; }              // +1 on every clear (a new trace)

    public CradleRecord(int pairs) {
        Pairs = pairs;
        Forces = new float[pairs][];
        for (int k = 0; k < pairs; k++) Forces[k] = new float[Capacity];
    }

    public void Clear() {
        Count = 0;
        Interval = 2.5e-7;
        Version++;
    }

    public void Add(double time, double[] force) {
        if (Count > 0 && time - Times[Count - 1] < Interval) return;
        if (Count == Capacity) {
            for (int i = 0; i < Capacity / 2; i++) {
                Times[i] = Times[2 * i];
                for (int k = 0; k < Pairs; k++) Forces[k][i] = Forces[k][2 * i];
            }
            Count = Capacity / 2;
            Interval *= 2;
            if (time - Times[Count - 1] < Interval) return;
        }
        Times[Count] = time;
        for (int k = 0; k < Pairs; k++) Forces[k][Count] = (float)force[k];
        Count++;
    }
}
