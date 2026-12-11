using System;


// The rates (cloud_chamber_plan.md §3: estimates, stated on the page). Activities of the sources are chosen for a lively
// but readable chamber, weaker than a school source (whose tracks would merge into one bright fan); background rates
// from the literature's typical values. Per second unless said otherwise.
public static class CloudRates {
    // cosmic rays at sea level: ≈ 1 muon per cm² and minute through a horizontal surface (cos² θ); the soft component
    // (electrons, positrons above 10 MeV) indoors under a roof a fraction of the muons'
    public const double MuonFluxPerCm2Minute = 1.0;
    public const double CosmicElectronShare = 0.15;
    public const double PositronShare = 0.45;                                   // of the cosmic electrons
    public const double MuonPlusShare = 1.27 / 2.27;                            // μ⁺/μ⁻ = 1.27
    // Compton electrons from the room's gamma rays (K-40, the radon daughters, thorium), started in the layer
    public const double ComptonPerSecond = 4.0;
    // radon-222 in the air (Bq/m³; 30 indoors is typical), its daughters Po-218 and Po-214: this share of them decays on
    // the plate (the clearing field and the cold plate collect some; most end up on the glass and in the felt)
    public const double RadonBqPerM3 = 30.0;
    public const double RadonDaughtersOnPlate = 0.04;
    // the sources (decays per second into the half-space in front of the holder; a chain counts once per member)
    public const double Am241 = 60.0;
    public const double Ra226 = 8.0;
    public const double Sr90 = 12.0;
    // thoron from the gas mantle: Rn-220 atoms decaying in the chamber per second (steady state), how far they spread
    // (cm²/s: the slow stirring of the gas along the plate; vertically the cold, dense layer holds them)
    public const double Thoron = 3.0;
    public const double ThoronSpreadAlong = 1.0, ThoronSpreadUp = 0.05;

    public const double Rn220HalfLife = 55.6, Po216HalfLife = 0.145;           // s
}


// A beta spectrum by Fermi's theory: N(T) ∝ F(Z, T) p E (Q − T)² C(T), with the non-relativistic Fermi function and the
// shape factor C = p² + q² of a unique first-forbidden transition (Sr-90, Y-90) or 1 (allowed); sampled from its
// tabulated distribution. Momenta in units of m_e c.
public sealed class BetaSpectrum {
    private readonly double[] energy, cumulative;
    public readonly double EndPoint;

    public BetaSpectrum(double endPointMeV, int daughterZ, bool uniqueForbidden, int points = 600) {
        EndPoint = endPointMeV;
        energy = new double[points + 1];
        cumulative = new double[points + 1];
        double m = Particles.ElectronMass, sum = 0, previous = 0;
        for (int i = 0; i <= points; i++) {
            double t = endPointMeV * i / points;
            double density = 0;
            if (i > 0 && i < points) {
                double w = t / m + 1, p = Math.Sqrt(w * w - 1), q = (endPointMeV - t) / m;
                double eta = daughterZ / 137.036 * w / p;
                double fermi = 2 * Math.PI * eta / (1 - Math.Exp(-2 * Math.PI * eta));
                double shape = uniqueForbidden ? p * p + q * q : 1;
                density = fermi * p * w * q * q * shape;
            }
            if (i > 0) sum += 0.5 * (density + previous) * endPointMeV / points;
            previous = density;
            energy[i] = t;
            cumulative[i] = sum;
        }
        for (int i = 0; i <= points; i++) cumulative[i] /= sum;
    }

    public double Sample(CloudRandom rng) {
        double u = rng.NextDouble();
        int lo = 0, hi = cumulative.Length - 1;
        while (hi - lo > 1) {
            int mid = (lo + hi) / 2;
            if (cumulative[mid] <= u) lo = mid; else hi = mid;
        }
        double span = cumulative[hi] - cumulative[lo];
        double f = span > 0 ? (u - cumulative[lo]) / span : 0;
        return Math.Max(1e-4, energy[lo] + f * (energy[hi] - energy[lo]));
    }

    public double Mean() {
        double mean = 0;
        for (int i = 1; i < energy.Length; i++) mean += 0.5 * (energy[i] + energy[i - 1]) * (cumulative[i] - cumulative[i - 1]);
        return mean;
    }
}


// The sea-level muon momentum spectrum (vertical; Bugaev et al. as fitted by Reyna 2006,
// I(p) = c1 p^−(c2 + c3 log p + c4 log² p + c5 log³ p), p in GeV/c), tabulated 0.2 … 300 GeV/c and sampled; the zenith
// dependence of its shape is left out (stated). Most muons are above 1 GeV/c.
public sealed class MuonSpectrum {
    private readonly double[] momentum, cumulative;

    public MuonSpectrum(int points = 500) {
        momentum = new double[points + 1];
        cumulative = new double[points + 1];
        double lo = Math.Log(0.2), hi = Math.Log(300), sum = 0, previous = 0, previousP = 0;
        for (int i = 0; i <= points; i++) {
            double p = Math.Exp(lo + (hi - lo) * i / points);
            double l = Math.Log10(p);
            double density = 0.00253 * Math.Pow(p, -(0.2455 + 1.288 * l - 0.2555 * l * l + 0.0209 * l * l * l));
            if (i > 0) sum += 0.5 * (density + previous) * (p - previousP);
            previous = density;
            previousP = p;
            momentum[i] = p;
            cumulative[i] = sum;
        }
        for (int i = 0; i <= points; i++) cumulative[i] /= sum;
    }

    // MeV/c
    public double Sample(CloudRandom rng) {
        double u = rng.NextDouble();
        int lo = 0, hi = cumulative.Length - 1;
        while (hi - lo > 1) {
            int mid = (lo + hi) / 2;
            if (cumulative[mid] <= u) lo = mid; else hi = mid;
        }
        double span = cumulative[hi] - cumulative[lo];
        double f = span > 0 ? (u - cumulative[lo]) / span : 0;
        return 1000 * (momentum[lo] + f * (momentum[hi] - momentum[lo]));
    }

    public double Median() {
        for (int i = 1; i < cumulative.Length; i++) if (cumulative[i] >= 0.5) return 1000 * momentum[i];
        return 1000 * momentum[momentum.Length - 1];
    }
}


// Compton scattering of a gamma ray (Klein–Nishina, sampled as in Geant4): the recoil electron's energy and direction.
public static class Compton {
    // the room's gamma lines (MeV) and their shares (estimated): K-40, Bi-214, Pb-214, Tl-208, scattered ones
    public static readonly (double energy, double weight)[] Lines = {
        (1.461, 0.30), (0.609, 0.25), (0.352, 0.20), (2.614, 0.10), (0.20, 0.15),
    };

    public static (double kinetic, Vec3d direction) Electron(CloudRandom rng) {
        double u = rng.NextDouble(), egamma = Lines[Lines.Length - 1].energy;
        foreach ((double e, double w) in Lines) {
            if (u < w) { egamma = e; break; }
            u -= w;
        }
        double k = egamma / Particles.ElectronMass;
        double eps0 = 1 / (1 + 2 * k), a1 = -Math.Log(eps0), a2 = 0.5 * (1 - eps0 * eps0);
        double eps, cost;
        while (true) {
            if (rng.NextDouble() * (a1 + a2) < a1) eps = Math.Exp(-a1 * rng.NextDouble());
            else eps = Math.Sqrt(eps0 * eps0 + (1 - eps0 * eps0) * rng.NextDouble());
            double oneMinusCos = (1 - eps) / (eps * k);
            double sin2 = oneMinusCos * (2 - oneMinusCos);
            if (rng.NextDouble() < 1 - eps * sin2 / (1 + eps * eps)) { cost = 1 - oneMinusCos; break; }
        }
        Vec3d g = rng.Direction();
        Vec3d scattered = CloudVec.Deflect(g, Math.Acos(Math.Max(-1, Math.Min(1, cost))), 2 * Math.PI * rng.NextDouble());
        Vec3d pe = g * egamma - scattered * (eps * egamma);
        return (egamma * (1 - eps), pe.Normalized());
    }
}
