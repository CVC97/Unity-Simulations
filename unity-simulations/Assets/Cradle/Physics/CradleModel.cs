using System;


// The apparatus' numbers (cradle_plan.md §2; estimated): balls Ø 40 mm, each 40 cm below the line between its two wires'
// suspension points on the top bars; at rest neighbours just touch (no preload) or, with gaps, the hooks are moved apart.
public static class CradleGeometry {
    public const double Radius = 0.020;                 // m
    public const double Length = 0.40;                 // m, the pivot line to the ball's centre
    public const int Places = 7;                        // the frame's places; 2 … 7 balls hang in the middle
    public const int MinBalls = 2, MaxBalls = 7;
    public const double Gravity = 9.81;
    public const double AirDensity = 1.2, DragCoefficient = 0.47;

    // the speed at the bottom after a release from θ₀ (a physical pendulum: I = m (L² + 2/5 R²))
    public static double ReleaseSpeed(double angleDeg) {
        double t = angleDeg * Math.PI / 180;
        double l2 = Length * Length;
        return Math.Sqrt(2 * Gravity * Length * (1 - Math.Cos(t)) * l2 / (l2 + 0.4 * Radius * Radius));
    }
}


// One run's settings: a preset or the sliders. Copied into the model, so later changes don't reach a running one.
public sealed class CradleSettings {
    public int Balls = 5;
    public int LiftLeft = 1, LiftRight = 0;
    public double AngleDeg = 30;
    public double GapMm = 0;                            // 0 = touching
    public CradleMaterialKind OddMaterial = CradleMaterialKind.Steel;
    public bool OddMiddle = false;                      // the other ball in the middle, else at the left end
    public bool Dissipation = true;                     // false: purely elastic contacts (the tests' e = 1); lead stays plastic
    public bool AirDrag = true;
    public bool LinearLaw = false;                      // soft springs instead of Hertz (tests only)
    public double StepFraction = 1.0 / 300;             // the small step, of the local contact period, at speed
    public double FreeStep = 5e-4;                      // s

    public CradleSettings Clone() => (CradleSettings)MemberwiseClone();

    public int OddIndex => OddMaterial == CradleMaterialKind.Steel ? -1 : OddMiddle ? Balls / 2 : 0;
}


// The row of balls (cradle_plan.md §3): each a physical pendulum in the row's plane, its angle θ about its own pivot line
// (the bifilar V rigid; θ > 0 = swung to the right, +x), I = m (L² + 2/5 R²) about it; gravity, air drag and the contact
// forces of its neighbours along the line of centres as generalised torques. Positions in 2D (x along the row, y up, the
// pivot line at y = 0), so contacts away from the bottom are exact. Only neighbours can touch.
//
// Two time scales: the swing (1.27 s) and a contact (≈ 120 µs). RK4 with a step chosen from the state before each step
// (NextStep): 0.5 ms while every pair is apart; approaching pairs at most half their time to contact (the step halves
// down into the contact); in contact a small fraction of the contact's local period from its stiffest point
// (Hertz: dF/dδ at the overlap where it turns), 1/300 at speed, coarser for the gentle touches (< 1 cm/s) of a row
// swinging together, whose energy is tiny. Plastic memory changes only between steps.
public sealed class CradleModel {
    public readonly CradleSettings Settings;
    public readonly int N, Pairs;
    public readonly double Spacing;                     // m, between neighbouring pivots
    public readonly double[] PivotX, Mass, Inertia, Radius;
    public readonly CradleMaterial[] Materials;
    public readonly ContactLaw[] Laws;                  // pair k: balls k and k + 1
    public readonly double[] ReducedMass;               // kg, of a pair along the row (I/L² each)
    public readonly ContactMemory[] Memory;
    public readonly double[] Theta, Omega;              // rad, rad/s
    public double Time { get; private set; }
    public long StepCount { get; private set; }
    public double LastStep { get; private set; }

    // the current state's contacts (refreshed after every step)
    public readonly double[] Overlap;                   // m, geometric (> 0 = pressed)
    public readonly double[] Closing;                   // m/s, rate of the overlap (> 0 = approaching)
    public readonly double[] Force;                     // N
    public readonly double[] CloseAccel;                // m/s², the overlap's acceleration without contact forces' change

    public readonly CradleTally Tally;

    private readonly double dragFactor;                 // N m s², the air's torque per ω²
    private readonly double[] s, c, vx, vy, q;
    private readonly double[] k1t, k1w, k2t, k2w, k3t, k3w, k4t, k4w, tt, tw;
    private bool k1Valid;

    public CradleModel(CradleSettings settings) {
        Settings = settings.Clone();
        N = Math.Max(CradleGeometry.MinBalls, Math.Min(CradleGeometry.MaxBalls, Settings.Balls));
        Settings.Balls = N;
        Pairs = N - 1;
        double r = CradleGeometry.Radius, l = CradleGeometry.Length;
        Spacing = 2 * r + Math.Max(0, Settings.GapMm) * 1e-3;
        PivotX = new double[N];
        Mass = new double[N];
        Inertia = new double[N];
        Radius = new double[N];
        Materials = new CradleMaterial[N];
        int odd = Settings.OddIndex;
        for (int i = 0; i < N; i++) {
            PivotX[i] = (i - 0.5 * (N - 1)) * Spacing;
            Materials[i] = i == odd ? CradleMaterial.Of(Settings.OddMaterial) : CradleMaterial.Steel;
            Radius[i] = r;
            Mass[i] = Materials[i].MassOfBall(r);
            Inertia[i] = Mass[i] * (l * l + 0.4 * r * r);
        }
        Laws = new ContactLaw[Pairs];
        ReducedMass = new double[Pairs];
        Memory = new ContactMemory[Pairs];
        for (int k = 0; k < Pairs; k++) {
            double ma = Inertia[k] / (l * l), mb = Inertia[k + 1] / (l * l);
            ReducedMass[k] = ma * mb / (ma + mb);
            ContactLaw law = ContactLaw.Between(Materials[k], Materials[k + 1], Radius[k], Radius[k + 1], Settings.Dissipation);
            if (Settings.LinearLaw) law = ContactLaw.LinearLike(law, ReducedMass[k], 1.0);
            Laws[k] = law;
            Memory[k] = law.FreshMemory();
        }
        dragFactor = Settings.AirDrag ? 0.5 * CradleGeometry.AirDensity * CradleGeometry.DragCoefficient * Math.PI * r * r * l * l * l : 0;

        Theta = new double[N];
        Omega = new double[N];
        Overlap = new double[Pairs];
        Closing = new double[Pairs];
        Force = new double[Pairs];
        CloseAccel = new double[Pairs];
        s = new double[N]; c = new double[N]; vx = new double[N]; vy = new double[N]; q = new double[N];
        k1t = new double[N]; k1w = new double[N]; k2t = new double[N]; k2w = new double[N];
        k3t = new double[N]; k3w = new double[N]; k4t = new double[N]; k4w = new double[N];
        tt = new double[N]; tw = new double[N];
        Tally = new CradleTally(this) { MinSpeed = Math.Max(0.02, 0.1 * CradleGeometry.ReleaseSpeed(Settings.AngleDeg)) };
        Lift();
    }

    // the release pose: the left ones out to −θ₀, the right ones to +θ₀, at rest
    public void Lift() {
        double a = Settings.AngleDeg * Math.PI / 180;
        int left = Math.Max(0, Math.Min(N, Settings.LiftLeft));
        int right = Math.Max(0, Math.Min(N - left, Settings.LiftRight));
        var pose = new double[N];
        for (int i = 0; i < N; i++) pose[i] = i < left ? -a : i >= N - right ? a : 0;
        Hold(pose);
    }

    // held at these angles, at rest (lifting, or the display's easing to the lifted pose); the clock starts at 0
    public void Hold(double[] angles) {
        for (int i = 0; i < N; i++) {
            Theta[i] = angles[i];
            Omega[i] = 0;
        }
        Time = 0;
        Tally.Reset();
        k1Valid = false;
        Refresh();
    }


    // ---- the dynamics ----

    // dθ/dt = ω, dω/dt from (θ, ω); `live`: also store the pairs' overlap, rate and force
    private void Evaluate(double[] theta, double[] omega, double[] dTheta, double[] dOmega, bool live) {
        double l = CradleGeometry.Length, g = CradleGeometry.Gravity;
        for (int i = 0; i < N; i++) {
            s[i] = Math.Sin(theta[i]);
            c[i] = Math.Cos(theta[i]);
            vx[i] = l * c[i] * omega[i];
            vy[i] = l * s[i] * omega[i];
            q[i] = -Mass[i] * g * l * s[i] - dragFactor * omega[i] * Math.Abs(omega[i]);
            dTheta[i] = omega[i];
        }
        for (int k = 0; k < Pairs; k++) {
            int i = k, j = k + 1;
            double dx = (PivotX[j] - PivotX[i]) + l * (s[j] - s[i]);
            double dy = -l * (c[j] - c[i]);
            double d = Math.Sqrt(dx * dx + dy * dy);
            double nx = dx / d, ny = dy / d;
            double delta = Radius[i] + Radius[j] - d;
            double closing = -(nx * (vx[j] - vx[i]) + ny * (vy[j] - vy[i]));
            double f = Laws[k].Force(delta, closing, Memory[k]);
            if (f != 0) {
                q[i] -= f * l * (nx * c[i] + ny * s[i]);
                q[j] += f * l * (nx * c[j] + ny * s[j]);
            }
            if (live) {
                Overlap[k] = delta;
                Closing[k] = closing;
                Force[k] = f;
            }
        }
        for (int i = 0; i < N; i++) dOmega[i] = q[i] / Inertia[i];
        if (!live) return;
        // the pairs' approach without a change of the contact forces: from the balls' accelerations (gravity, drag and
        // the present forces), along the line of centres
        for (int k = 0; k < Pairs; k++) {
            int i = k, j = k + 1;
            double dx = (PivotX[j] - PivotX[i]) + l * (s[j] - s[i]);
            double dy = -l * (c[j] - c[i]);
            double d = Math.Sqrt(dx * dx + dy * dy);
            double nx = dx / d, ny = dy / d;
            double axi = l * (c[i] * dOmega[i] - s[i] * omega[i] * omega[i]), ayi = l * (s[i] * dOmega[i] + c[i] * omega[i] * omega[i]);
            double axj = l * (c[j] * dOmega[j] - s[j] * omega[j] * omega[j]), ayj = l * (s[j] * dOmega[j] + c[j] * omega[j] * omega[j]);
            CloseAccel[k] = -(nx * (axj - axi) + ny * (ayj - ayi));
        }
    }

    private void Refresh() {
        Evaluate(Theta, Omega, k1t, k1w, true);
        k1Valid = true;
    }


    // ---- the step size ----

    // the step for the present state, s
    public double NextStep() {
        if (!k1Valid) Refresh();
        double dt = Settings.FreeStep;
        for (int k = 0; k < Pairs; k++) {
            double delta = Overlap[k] - Memory[k].DeltaP;                       // the effective overlap (a dent opens a gap)
            double w = Closing[k];
            if (delta <= 0) {
                double gap = -delta;
                double a = Math.Max(0, CloseAccel[k]);
                if (w <= 0 && a <= 0) continue;                                 // separating, not drawn together
                double wEff = Math.Max(0, w) + Math.Sqrt(2 * a * gap);
                if (wEff <= 0) continue;
                double hitSpeed = Math.Sqrt(Math.Max(0, w * Math.Abs(w)) + 2 * a * gap);
                double toContact = gap / wEff;
                dt = Math.Min(dt, Math.Max(0.5 * toContact, ContactStep(k, hitSpeed, 0)));
            } else {
                dt = Math.Min(dt, ContactStep(k, w, Overlap[k]));
            }
        }
        return Math.Max(dt, 1e-9);
    }

    // a small fraction of the contact's local period at its turning point (energy: the closing motion and what is stored)
    private double ContactStep(int k, double w, double overlap) {
        ContactLaw law = Laws[k];
        double energy = 0.5 * ReducedMass[k] * w * w + law.ElasticEnergy(overlap, Memory[k]);
        double turn = Math.Max(overlap - Memory[k].DeltaP, law.TurningOverlap(energy));
        double stiffness = law.Stiffness(Math.Max(turn, overlap), Memory[k]) * (1 + law.Alpha * Math.Abs(w));
        if (stiffness <= 0) return Settings.FreeStep;
        double period = 2 * Math.PI * Math.Sqrt(ReducedMass[k] / stiffness);
        // 1/300 of it at speed (the impacts' energy to 1e-6), up to 1/40 for touches below ≈ 1 cm/s; the speed from the
        // contact's energy, so the turning point of a hard impact counts as fast
        double speed = Math.Sqrt(2 * energy / ReducedMass[k]);
        double fraction = Settings.StepFraction * Math.Max(1, Math.Min(7.5, 0.1 / Math.Max(speed, 1e-12)));
        return Math.Min(Settings.FreeStep, fraction * period);
    }


    // ---- integration ----

    public void Step(double dt) {
        if (!k1Valid) Refresh();
        for (int i = 0; i < N; i++) { tt[i] = Theta[i] + 0.5 * dt * k1t[i]; tw[i] = Omega[i] + 0.5 * dt * k1w[i]; }
        Evaluate(tt, tw, k2t, k2w, false);
        for (int i = 0; i < N; i++) { tt[i] = Theta[i] + 0.5 * dt * k2t[i]; tw[i] = Omega[i] + 0.5 * dt * k2w[i]; }
        Evaluate(tt, tw, k3t, k3w, false);
        for (int i = 0; i < N; i++) { tt[i] = Theta[i] + dt * k3t[i]; tw[i] = Omega[i] + dt * k3w[i]; }
        Evaluate(tt, tw, k4t, k4w, false);
        for (int i = 0; i < N; i++) {
            Theta[i] += dt / 6 * (k1t[i] + 2 * k2t[i] + 2 * k3t[i] + k4t[i]);
            Omega[i] += dt / 6 * (k1w[i] + 2 * k2w[i] + 2 * k3w[i] + k4w[i]);
        }
        Time += dt;
        StepCount++;
        LastStep = dt;
        Refresh();
        // a plastic contact pressed further than before flattens; the force at the new state follows the new memory
        bool remembered = false;
        for (int k = 0; k < Pairs; k++) {
            if (!Laws[k].Plastic || Overlap[k] <= Memory[k].DeltaMax) continue;
            Laws[k].Remember(Overlap[k], ref Memory[k]);
            remembered = true;
        }
        if (remembered) Refresh();
        Tally.Observe(dt);
    }

    // `seconds` simulated, in steps of NextStep (the last one shortened)
    public void Advance(double seconds) {
        double end = Time + seconds;
        while (Time < end - 1e-15) Step(Math.Min(NextStep(), end - Time));
    }


    // ---- what is shown and measured ----

    public double BallX(int i) => PivotX[i] + CradleGeometry.Length * Math.Sin(Theta[i]);
    public double BallY(int i) => -CradleGeometry.Length * Math.Cos(Theta[i]);
    // m/s, along the row (+x), and up
    public double VelocityX(int i) => CradleGeometry.Length * Math.Cos(Theta[i]) * Omega[i];
    public double VelocityY(int i) => CradleGeometry.Length * Math.Sin(Theta[i]) * Omega[i];
    public double Speed(int i) => CradleGeometry.Length * Math.Abs(Omega[i]);

    public double KineticEnergy(int i) => 0.5 * Inertia[i] * Omega[i] * Omega[i];
    public double PotentialEnergy(int i) => Mass[i] * CradleGeometry.Gravity * CradleGeometry.Length * (1 - Math.Cos(Theta[i]));
    public double ElasticEnergy(int k) => Laws[k].ElasticEnergy(Overlap[k], Memory[k]);

    public double MomentumX() {
        double p = 0;
        for (int i = 0; i < N; i++) p += Mass[i] * VelocityX(i);
        return p;
    }

    public double Energy() {
        double e = 0;
        for (int i = 0; i < N; i++) e += KineticEnergy(i) + PotentialEnergy(i);
        for (int k = 0; k < Pairs; k++) e += ElasticEnergy(k);
        return e;
    }

    // the energy of the common swing: the row moving as one (the inertia-weighted mean angle and rate; for pendulums of
    // one length this mode is orthogonal to the relative motions in the linear limit); the rest is relative motion
    public double CommonEnergy() {
        double iSum = 0, theta = 0, omega = 0, mgl = 0;
        for (int i = 0; i < N; i++) {
            iSum += Inertia[i];
            theta += Inertia[i] * Theta[i];
            omega += Inertia[i] * Omega[i];
            mgl += Mass[i] * CradleGeometry.Gravity * CradleGeometry.Length;
        }
        theta /= iSum;
        omega /= iSum;
        return 0.5 * iSum * omega * omega + mgl * (1 - Math.Cos(theta));
    }

    public double ReleaseSpeed => CradleGeometry.ReleaseSpeed(Settings.AngleDeg);

    // J, the energy of the release pose (what the lifted balls bring)
    public double LiftedEnergy() {
        double a = Settings.AngleDeg * Math.PI / 180, e = 0;
        int left = Math.Max(0, Math.Min(N, Settings.LiftLeft));
        int right = Math.Max(0, Math.Min(N - left, Settings.LiftRight));
        for (int i = 0; i < N; i++) {
            if (i < left || i >= N - right) e += Mass[i] * CradleGeometry.Gravity * CradleGeometry.Length * (1 - Math.Cos(a));
        }
        return e;
    }
}
