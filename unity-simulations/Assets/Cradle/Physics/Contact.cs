using System;
using System.Collections.Generic;


// What a contact remembers between steps: only an elastic-plastic one has a history (Thornton: the largest overlap
// reached, the dent it left, the stiffer elastic unloading from the flattened contact). Updated once per accepted step,
// never inside the integrator's stages.
public struct ContactMemory {
    public double DeltaMax;                         // m, the largest overlap so far
    public double DeltaP;                           // m, the permanent dent (no force below it)
    public double KUnload;                          // N/m^1.5, (4/3) E* √R_p of the unloading curve
}


// The force between two touching balls along their line of centres (cradle_plan.md §3), as a function of the overlap δ
// (m, > 0 = pressed) and its rate δ̇ (m/s, > 0 = closing):
//   Hertz            F = (4/3) E* √R* δ^{3/2}, E* and R* from both balls
//   Hunt–Crossley    F = F_Hertz (1 + α δ̇): viscoelastic loss, α a constant of the pair, so the restitution falls with
//                    the impact speed as for real balls; α is calibrated to the pair's restitution at 1 m/s
//   Thornton         elastic-plastic (lead): Hertz until the contact pressure reaches p_y, then F = F_y + π p_y R* (δ − δ_y)
//                    while loading; unloading elastic from the flattened contact (radius R_p > R*), down to the dent δ_p
//   linear           F = k δ (1 + α δ̇): soft springs, a counterfactual for the tests only (the law decides the outcome)
// Never pulling: F ≥ 0.
public sealed class ContactLaw {
    public readonly double EStar, RStar, K;         // Pa, m, N/m^1.5
    public readonly double Alpha;                   // s/m (Hunt–Crossley)
    public readonly double YieldPressure;           // Pa; 0 = elastic
    public readonly double DeltaYield, ForceYield;  // where the plastic branch starts
    public readonly double LinearStiffness;         // N/m; > 0 = the linear law
    public readonly double Restitution;             // the calibration target at 1 m/s (elastic laws)

    private ContactLaw(double eStar, double rStar, double alpha, double yieldPressure, double linearStiffness, double restitution) {
        EStar = eStar;
        RStar = rStar;
        K = 4.0 / 3.0 * eStar * Math.Sqrt(rStar);
        Alpha = alpha;
        YieldPressure = yieldPressure;
        LinearStiffness = linearStiffness;
        Restitution = restitution;
        if (yieldPressure > 0) {
            double a = Math.PI * yieldPressure * rStar / (2 * eStar);         // the contact radius at yield
            DeltaYield = a * a / rStar;
            ForceYield = K * Math.Pow(DeltaYield, 1.5);
        }
    }

    public bool Plastic => YieldPressure > 0;
    public bool Linear => LinearStiffness > 0;

    public static double EffectiveModulus(CradleMaterial a, CradleMaterial b) =>
        1.0 / ((1 - a.Poisson * a.Poisson) / a.Young + (1 - b.Poisson * b.Poisson) / b.Young);

    // the pair's law; `dissipation` false: purely elastic (the tests' e = 1). Lead is plastic either way.
    public static ContactLaw Between(CradleMaterial a, CradleMaterial b, double radiusA, double radiusB, bool dissipation) {
        double eStar = EffectiveModulus(a, b);
        double rStar = radiusA * radiusB / (radiusA + radiusB);
        double yieldPressure = Math.Max(a.YieldPressure, b.YieldPressure);
        if (yieldPressure > 0) return new ContactLaw(eStar, rStar, 0, yieldPressure, 0, 0);
        double e = PairRestitution(a, b);
        double alpha = dissipation ? CalibratedAlpha(e) : 0;
        return new ContactLaw(eStar, rStar, alpha, 0, 0, dissipation ? e : 1);
    }

    // soft springs (tests only): F = k δ with k chosen so that a contact at `speed` lasts as long as Hertz's
    public static ContactLaw LinearLike(ContactLaw hertz, double reducedMass, double speed) {
        double t = HertzContactTime(hertz, reducedMass, speed);
        double k = reducedMass * Math.PI * Math.PI / (t * t);
        return new ContactLaw(hertz.EStar, hertz.RStar, hertz.Alpha, 0, k, hertz.Restitution);
    }

    public static double PairRestitution(CradleMaterial a, CradleMaterial b) {
        if (a.Kind == CradleMaterialKind.Steel) return b.RestitutionOnSteel;
        if (b.Kind == CradleMaterialKind.Steel) return a.RestitutionOnSteel;
        return Math.Min(a.RestitutionOnSteel, b.RestitutionOnSteel);
    }


    // ---- the force ----

    // with the memory as it was at the start of the step (an integrator's stages don't change it)
    public double Force(double delta, double closing, in ContactMemory memory) {
        if (Linear) {
            if (delta <= 0) return 0;
            return Math.Max(0, LinearStiffness * delta * (1 + Alpha * closing));
        }
        if (!Plastic) {
            if (delta <= 0) return 0;
            return Math.Max(0, K * delta * Math.Sqrt(delta) * (1 + Alpha * closing));
        }
        if (delta <= memory.DeltaP) return 0;
        if (delta >= memory.DeltaMax) return Loading(delta);
        double u = delta - memory.DeltaP;
        return memory.KUnload * u * Math.Sqrt(u);
    }

    // the loading curve of an elastic-plastic contact: Hertz, then linear
    private double Loading(double delta) =>
        delta <= DeltaYield ? K * delta * Math.Sqrt(delta) : ForceYield + Math.PI * YieldPressure * RStar * (delta - DeltaYield);

    public ContactMemory FreshMemory() => new ContactMemory { DeltaMax = 0, DeltaP = 0, KUnload = K };

    // after an accepted step: a plastic contact pressed further than ever before flattens
    public void Remember(double delta, ref ContactMemory memory) {
        if (!Plastic || delta <= memory.DeltaMax) return;
        memory.DeltaMax = delta;
        if (delta <= DeltaYield) return;
        double fMax = Loading(delta);
        double contactRadius = Math.Sqrt((2 * fMax + ForceYield) / (2 * Math.PI * YieldPressure));
        double rP = 4 * EStar * contactRadius * contactRadius * contactRadius / (3 * fMax);
        memory.KUnload = 4.0 / 3.0 * EStar * Math.Sqrt(rP);
        memory.DeltaP = delta - Math.Pow(fMax / memory.KUnload, 2.0 / 3.0);
    }

    // the energy stored elastically (what would come back if the contact opened now), J
    public double ElasticEnergy(double delta, in ContactMemory memory) {
        if (Linear) return delta > 0 ? 0.5 * LinearStiffness * delta * delta : 0;
        if (!Plastic) return delta > 0 ? 0.4 * K * delta * delta * Math.Sqrt(delta) : 0;
        if (delta <= memory.DeltaP) return 0;
        if (delta >= memory.DeltaMax) {
            // on the loading curve: as if unloading began here
            ContactMemory m = memory;
            Remember(delta, ref m);
            double f = Loading(delta);
            return 0.4 * f * (delta - m.DeltaP);
        }
        double u = delta - memory.DeltaP;
        return 0.4 * memory.KUnload * u * u * Math.Sqrt(u);
    }

    // the local stiffness dF/dδ that the step size must resolve at overlap δ (the stiffest branch)
    public double Stiffness(double delta, in ContactMemory memory) {
        if (Linear) return LinearStiffness;
        double k = 1.5 * K * Math.Sqrt(Math.Max(delta, 0));
        if (Plastic && memory.DeltaMax > memory.DeltaP) {
            k = Math.Max(k, 1.5 * memory.KUnload * Math.Sqrt(memory.DeltaMax - memory.DeltaP));
        }
        return k;
    }

    // the overlap at which a contact with this energy (J) stops: Hertz's (or the spring's) potential
    public double TurningOverlap(double energy) {
        if (energy <= 0) return 0;
        if (Linear) return Math.Sqrt(2 * energy / LinearStiffness);
        return Math.Pow(energy / (0.4 * K), 0.4);
    }


    // ---- closed forms (Hertz, two free balls, elastic) ----

    public static double HertzMaxOverlap(ContactLaw law, double reducedMass, double speed) =>
        Math.Pow(15 * reducedMass * speed * speed / (16 * law.EStar * Math.Sqrt(law.RStar)), 0.4);

    // 2.9432 δ_max / v (the integral ∫₀¹ dx / √(1 − x^{5/2}) times two)
    public static double HertzContactTime(ContactLaw law, double reducedMass, double speed) =>
        2.94320 * HertzMaxOverlap(law, reducedMass, speed) / speed;


    // ---- calibration of the damping ----

    private static readonly Dictionary<long, double> alphas = new Dictionary<long, double>();
    private static readonly object alphaLock = new object();

    // α so that a Hunt–Crossley contact restitutes `e` at 1 m/s. e depends on α v alone (not on the masses or the
    // stiffness), so one dimensionless collision calibrates every pair with this target.
    public static double CalibratedAlpha(double e) {
        if (e >= 1) return 0;
        long key = (long)Math.Round(e * 1e9);
        lock (alphaLock) {
            if (alphas.TryGetValue(key, out double cached)) return cached;
        }
        double lo = 0, hi = 3;                                              // s/m; e(3 m/s × 1) is far below any target
        for (int i = 0; i < 60; i++) {
            double mid = 0.5 * (lo + hi);
            if (SimulatedRestitution(mid, 1.0) > e) lo = mid; else hi = mid;
        }
        double alpha = 0.5 * (lo + hi);
        lock (alphaLock) alphas[key] = alpha;
        return alpha;
    }

    // a Hunt–Crossley collision in Hertz's units: m* δ̈ = −K δ^{3/2} (1 + α δ̇), m* = K = 1, δ̇(0) = v; returns e
    public static double SimulatedRestitution(double alpha, double speed) {
        double x = 0, v = speed;
        double tc = 2.9432 * Math.Pow(1.25 * speed * speed, 0.4) / speed;   // E* √R* = 3K/4 = 0.75
        double dt = tc / 4000;
        double Acc(double d, double w) => d <= 0 ? 0 : -d * Math.Sqrt(d) * Math.Max(0, 1 + alpha * w);
        for (int i = 0; i < 400000; i++) {
            double k1x = v, k1v = Acc(x, v);
            double k2x = v + 0.5 * dt * k1v, k2v = Acc(x + 0.5 * dt * k1x, k2x);
            double k3x = v + 0.5 * dt * k2v, k3v = Acc(x + 0.5 * dt * k2x, k3x);
            double k4x = v + dt * k3v, k4v = Acc(x + dt * k3x, k4x);
            double nx = x + dt / 6 * (k1x + 2 * k2x + 2 * k3x + k4x);
            double nv = v + dt / 6 * (k1v + 2 * k2v + 2 * k3v + k4v);
            if (nx <= 0 && i > 0) {
                // the moment δ returns to 0, interpolated in the step
                double s = x / (x - nx);
                return -(v + s * (nv - v)) / speed;
            }
            x = nx;
            v = nv;
        }
        return 0;
    }
}
