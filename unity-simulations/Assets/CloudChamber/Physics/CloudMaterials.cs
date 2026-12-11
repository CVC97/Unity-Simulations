using System;


// A stopping-power table per mass (MeV cm²/g over MeV) with its CSDA range (g/cm²) and the inverse. Between the
// table's points S is a power law in E (log–log), so the range is integrated exactly for that interpolant, and the
// inverse E(R) is exact too: R(E) and E(R) agree to rounding. Below the first point S ∝ E^b of the first interval.
public sealed class StoppingTable {
    private readonly double[] energy, stopping, range, slope;                   // slope: b of S ∝ E^b to the next point

    public StoppingTable(double[] energy, double[] stopping) {
        int n = energy.Length;
        this.energy = (double[])energy.Clone();
        this.stopping = (double[])stopping.Clone();
        slope = new double[n];
        range = new double[n];
        for (int i = 0; i < n - 1; i++) slope[i] = Math.Log(stopping[i + 1] / stopping[i]) / Math.Log(energy[i + 1] / energy[i]);
        slope[n - 1] = slope[n - 2];
        double b0 = Math.Min(slope[0], 0.9);
        range[0] = energy[0] / ((1 - b0) * stopping[0]);
        for (int i = 0; i < n - 1; i++) range[i + 1] = range[i] + Piece(i, energy[i + 1]);
    }

    public double MinEnergy => energy[0];
    public double MaxEnergy => energy[energy.Length - 1];

    // S(E), MeV cm²/g
    public double Stopping(double e) {
        int i = Index(energy, e);
        return stopping[i] * Math.Pow(e / energy[i], slope[i]);
    }

    // the CSDA range, g/cm²
    public double Range(double e) {
        if (e <= 0) return 0;
        if (e < energy[0]) {
            double b0 = Math.Min(slope[0], 0.9);
            return range[0] * Math.Pow(e / energy[0], 1 - b0);
        }
        int i = Index(energy, e);
        return range[i] + Piece(i, e);
    }

    // the energy whose CSDA range is r (g/cm²)
    public double Energy(double r) {
        if (r <= 0) return 0;
        if (r < range[0]) {
            double b0 = Math.Min(slope[0], 0.9);
            return energy[0] * Math.Pow(r / range[0], 1 / (1 - b0));
        }
        int i = Index(range, r);
        double b = slope[i], ei = energy[i], si = stopping[i], dr = r - range[i];
        if (Math.Abs(1 - b) < 1e-9) return ei * Math.Exp(dr * si / ei);
        return Math.Pow(Math.Pow(ei, 1 - b) + dr * (1 - b) * si / Math.Pow(ei, b), 1 / (1 - b));
    }

    // ∫ dE/S from energy[i] to e within interval i
    private double Piece(int i, double e) {
        double b = slope[i], ei = energy[i], si = stopping[i];
        if (Math.Abs(1 - b) < 1e-9) return ei / si * Math.Log(e / ei);
        return Math.Pow(ei, b) / si * (Math.Pow(e, 1 - b) - Math.Pow(ei, 1 - b)) / (1 - b);
    }

    // the interval i with x[i] ≤ v < x[i+1], clamped to the table
    private static int Index(double[] x, double v) {
        int lo = 0, hi = x.Length - 2;
        if (v <= x[0]) return 0;
        if (v >= x[hi]) return hi;
        while (hi - lo > 1) {
            int mid = (lo + hi) / 2;
            if (x[mid] <= v) lo = mid; else hi = mid;
        }
        return lo;
    }

    // a mixture by Bragg's additivity: S = Σ w S_k on the (shared) energy grid
    public static double[] Mix(double[][] components, double[] weights) {
        var s = new double[components[0].Length];
        for (int k = 0; k < components.Length; k++) {
            for (int i = 0; i < s.Length; i++) s[i] += weights[k] * components[k][i];
        }
        return s;
    }
}


// The NIST tables (CloudStoppingTable.cs, generated) by component, and the compositions the media are mixed from.
public static partial class CloudStopping {
    public enum Component { Air, Propane, Oxygen, Water, Carbon, Aluminium }

    public static double[] AlphaEnergy(Component c) => Pick(c, AlphaAirEnergy, AlphaPropaneEnergy, AlphaOxygenEnergy, AlphaWaterEnergy, AlphaCarbonEnergy, AlphaAluminiumEnergy);
    // electronic + nuclear: the alpha's CSDA range in ASTAR is of the total
    public static double[] AlphaTotal(Component c) {
        double[] e = Pick(c, AlphaAirElectronic, AlphaPropaneElectronic, AlphaOxygenElectronic, AlphaWaterElectronic, AlphaCarbonElectronic, AlphaAluminiumElectronic);
        double[] n = Pick(c, AlphaAirNuclear, AlphaPropaneNuclear, AlphaOxygenNuclear, AlphaWaterNuclear, AlphaCarbonNuclear, AlphaAluminiumNuclear);
        var t = new double[e.Length];
        for (int i = 0; i < t.Length; i++) t[i] = e[i] + n[i];
        return t;
    }
    public static double[] AlphaRange(Component c) => Pick(c, AlphaAirRange, AlphaPropaneRange, AlphaOxygenRange, AlphaWaterRange, AlphaCarbonRange, AlphaAluminiumRange);
    public static double[] ElectronEnergy(Component c) => Pick(c, ElectronAirEnergy, ElectronPropaneEnergy, ElectronOxygenEnergy, ElectronWaterEnergy, ElectronCarbonEnergy, ElectronAluminiumEnergy);
    public static double[] ElectronCollision(Component c) => Pick(c, ElectronAirCollision, ElectronPropaneCollision, ElectronOxygenCollision, ElectronWaterCollision, ElectronCarbonCollision, ElectronAluminiumCollision);
    public static double[] ElectronRadiative(Component c) => Pick(c, ElectronAirRadiative, ElectronPropaneRadiative, ElectronOxygenRadiative, ElectronWaterRadiative, ElectronCarbonRadiative, ElectronAluminiumRadiative);
    // ESTAR's CSDA range; −1 where ESTAR gave none (below 10 keV)
    public static double[] ElectronRange(Component c) => Pick(c, ElectronAirRange, ElectronPropaneRange, ElectronOxygenRange, ElectronWaterRange, ElectronCarbonRange, ElectronAluminiumRange);

    private static double[] Pick(Component c, double[] air, double[] propane, double[] oxygen, double[] water, double[] carbon, double[] aluminium) {
        switch (c) {
            case Component.Air: return air;
            case Component.Propane: return propane;
            case Component.Oxygen: return oxygen;
            case Component.Water: return water;
            case Component.Carbon: return carbon;
            default: return aluminium;
        }
    }

    // per component: radiation length (g/cm², PDG), the elements (Z, A, mass fraction), the mean excitation energy (eV)
    public static double RadiationLength(Component c) {
        switch (c) {
            case Component.Air: return 36.62;
            case Component.Propane: return 45.37;
            case Component.Oxygen: return 34.24;
            case Component.Water: return 36.08;
            case Component.Carbon: return 42.70;
            default: return 24.01;
        }
    }

    public static (int z, double a, double w)[] Elements(Component c) {
        switch (c) {
            case Component.Air: return new[] { (6, 12.011, 0.000124), (7, 14.007, 0.755267), (8, 15.999, 0.231781), (18, 39.948, 0.012827) };
            case Component.Propane: return new[] { (1, 1.008, 0.182855), (6, 12.011, 0.817145) };
            case Component.Oxygen: return new[] { (8, 15.999, 1.0) };
            case Component.Water: return new[] { (1, 1.008, 0.111894), (8, 15.999, 0.888106) };
            case Component.Carbon: return new[] { (6, 12.011, 1.0) };
            default: return new[] { (13, 26.982, 1.0) };
        }
    }
}


// A medium the particles cross: the chamber's gas, paper, aluminium. Stopping powers and ranges per mass from the
// tables, mixed by mass fractions, and the density; lengths in metres, energies in MeV.
public sealed class CloudMedium {
    public const double Avogadro = 6.02214076e23;
    public const double ElectronRadius = 2.8179403262e-15;                      // m

    public readonly string Name;
    public readonly double Density;                                             // g/cm³
    public readonly StoppingTable Alpha;                                        // total (electronic + nuclear)
    public readonly StoppingTable ElectronTotal;                                // collision + radiative
    public readonly StoppingTable ElectronCollisionTable;                       // collision only (for its share)
    public readonly double RadiationLength;                                     // m
    public readonly double ElectronDensity;                                     // 1/m³
    public readonly double ScatteringDensity;                                   // Σ n Z(Z+1), 1/m³ (single scattering)
    public readonly double MeanExcitation;                                      // MeV (Bethe for the muons)
    public readonly double ZOverA;

    private readonly double[] radiativeShare;                                   // S_rad / S_tot on the electron grid
    private readonly double[] electronGrid;

    public CloudMedium(string name, double density, CloudStopping.Component[] components, double[] weights, double meanExcitationEv) {
        Name = name;
        Density = density;
        MeanExcitation = meanExcitationEv * 1e-6;
        var alphaS = new double[components.Length][];
        var col = new double[components.Length][];
        var rad = new double[components.Length][];
        double inverseX0 = 0, zOverA = 0, zz1 = 0;
        for (int k = 0; k < components.Length; k++) {
            alphaS[k] = CloudStopping.AlphaTotal(components[k]);
            col[k] = CloudStopping.ElectronCollision(components[k]);
            rad[k] = CloudStopping.ElectronRadiative(components[k]);
            inverseX0 += weights[k] / CloudStopping.RadiationLength(components[k]);
            foreach ((int z, double a, double w) in CloudStopping.Elements(components[k])) {
                zOverA += weights[k] * w * z / a;
                zz1 += weights[k] * w * z * (z + 1.0) / a;
            }
        }
        double[] alphaGrid = CloudStopping.AlphaEnergy(components[0]);
        electronGrid = CloudStopping.ElectronEnergy(components[0]);
        Alpha = new StoppingTable(alphaGrid, StoppingTable.Mix(alphaS, weights));
        double[] collision = StoppingTable.Mix(col, weights), radiative = StoppingTable.Mix(rad, weights);
        var total = new double[collision.Length];
        radiativeShare = new double[collision.Length];
        for (int i = 0; i < total.Length; i++) {
            total[i] = collision[i] + radiative[i];
            radiativeShare[i] = radiative[i] / total[i];
        }
        ElectronTotal = new StoppingTable(electronGrid, total);
        ElectronCollisionTable = new StoppingTable(electronGrid, collision);
        RadiationLength = 1.0 / inverseX0 / density / 100.0;
        ZOverA = zOverA;
        double gramsPerM3 = density * 1e6;
        ElectronDensity = gramsPerM3 * Avogadro * zOverA;
        ScatteringDensity = gramsPerM3 * Avogadro * zz1;
    }

    // per metre and metres
    public double AlphaStopping(double e) => Alpha.Stopping(e) * Density * 100.0;     // MeV/m
    public double AlphaRange(double e) => Alpha.Range(e) / Density / 100.0;            // m
    public double AlphaEnergy(double r) => Alpha.Energy(r * Density * 100.0);
    public double ElectronStopping(double e) => ElectronTotal.Stopping(e) * Density * 100.0;
    public double ElectronCollision(double e) => ElectronCollisionTable.Stopping(e) * Density * 100.0;
    public double ElectronRange(double e) => ElectronTotal.Range(e) / Density / 100.0;
    public double ElectronEnergy(double r) => ElectronTotal.Energy(r * Density * 100.0);

    // the share of the energy loss that leaves as bremsstrahlung
    public double RadiativeShare(double e) {
        if (e <= electronGrid[0]) return radiativeShare[0];
        for (int i = 0; i < electronGrid.Length - 1; i++) {
            if (e < electronGrid[i + 1]) {
                double u = Math.Log(e / electronGrid[i]) / Math.Log(electronGrid[i + 1] / electronGrid[i]);
                return radiativeShare[i] + u * (radiativeShare[i + 1] - radiativeShare[i]);
            }
        }
        return radiativeShare[radiativeShare.Length - 1];
    }

    // the mean energy loss of a heavy charged particle (Bethe, no density effect: a gas), MeV/m
    public double Bethe(double kinetic, double mass, int charge) {
        double beta = Particles.Beta(kinetic, mass), gamma = (kinetic + mass) / mass;
        double b2 = beta * beta, bg2 = b2 * gamma * gamma, me = Particles.ElectronMass;
        double tmax = 2 * me * bg2 / (1 + 2 * gamma * me / mass + (me / mass) * (me / mass));
        const double k = 0.307075;                                              // MeV cm²/mol
        double perMass = k * charge * charge * ZOverA / b2 * (0.5 * Math.Log(2 * me * bg2 * tmax / (MeanExcitation * MeanExcitation)) - b2);
        return perMass * Density * 100.0;
    }


    // ---- the chamber's media ----

    // the gas in the sensitive layer: dry air with isopropanol vapour at its supersaturated partial pressure, at the
    // layer's mean temperature
    public const double LayerTemperature = 253.15;                              // K (−20 °C)
    public const double Pressure = 101325.0;                                    // Pa
    public const double VapourPressure = 690.0;                                 // Pa: ≈ 3 × saturation at −20 °C
    public const double AirMolarMass = 28.965, VapourMolarMass = 60.096;        // g/mol

    public static CloudMedium Gas(double temperature = LayerTemperature, double vapourPressure = VapourPressure) {
        const double r = 8.314462618;
        double air = (Pressure - vapourPressure) * AirMolarMass, vapour = vapourPressure * VapourMolarMass;
        double density = (air + vapour) / (r * temperature) / 1e6;               // g/cm³
        double wVapour = vapour / (air + vapour);
        const double propane = 44.097, oxygen = 15.999;
        double wPropane = wVapour * propane / (propane + oxygen), wOxygen = wVapour * oxygen / (propane + oxygen);
        // I: air 85.7 eV; the vapour's 1.4 % hardly changes it
        return new CloudMedium("Gas", density,
            new[] { CloudStopping.Component.Air, CloudStopping.Component.Propane, CloudStopping.Component.Oxygen },
            new[] { 1 - wVapour, wPropane, wOxygen }, 85.7);
    }

    // dry air at 15 °C (the tests' reference)
    public static CloudMedium DryAir(double temperature = 288.15) {
        double density = Pressure * AirMolarMass / (8.314462618 * temperature) / 1e6;
        return new CloudMedium("Air", density, new[] { CloudStopping.Component.Air }, new[] { 1.0 }, 85.7);
    }

    // writing paper: cellulose C6H10O5 = 5 H2O + 6 C by mass, 0.8 g/cm³
    public static CloudMedium Paper() {
        double water = 5 * 18.015, carbon = 6 * 12.011;
        return new CloudMedium("Paper", 0.80,
            new[] { CloudStopping.Component.Water, CloudStopping.Component.Carbon },
            new[] { water / (water + carbon), carbon / (water + carbon) }, 77.0);
    }

    public static CloudMedium Aluminium() =>
        new CloudMedium("Aluminium", 2.699, new[] { CloudStopping.Component.Aluminium }, new[] { 1.0 }, 166.0);
}
