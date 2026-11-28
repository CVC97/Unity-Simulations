using System;


// The glass hot-air engine's mechanism (estimated, roadmap_plans/stirling_plan.md §2): a beta engine, displacer and
// working piston in one vertical cylinder, both driven from one crankshaft by slider cranks, the displacer leading the
// piston by PhaseLead (90°). Lengths in m, heights above the floor; the cylinder's hot head is at the top.
//
// Crank angle θ: the displacer's crank pin is at the top at θ = 0 and moves towards +x as θ grows (engine direction).
// The piston's crank pin is at θ − PhaseLead. Pin offset from top dead centre for a slider crank (crank r, rod l):
//     u(φ) = r cos φ + √(l² − r² sin² φ) − l           (u(0) = r, u(π) = −r; l → ∞ gives r cos φ)
// Spaces (bore area A):
//     V_e = V_e0 + A (r_d − u_d(θ))                    expansion space above the displacer (hot)
//     V_c = V_c0 + A (u_d(θ) − u_p(θ − α) + G)         compression space between displacer and piston (cold)
//     V_r = const                                      the gap around the displacer (regenerator)
// G makes the smallest gap between displacer and piston exactly the clearance (beta overlap: both can be in the same
// part of the cylinder at different times, so G < r_d + r_p, and the loop is fatter than a gamma engine's).
// All the derived heights are for the editor setup and the controller, which place the parts from them.
public class StirlingGeometry {
    public double Bore = 0.060;
    public double DisplacerCrank = 0.020;                                        // stroke 40 mm
    public double PistonCrank = 0.015;                                           // stroke 30 mm: swept ≈ 85 cm³
    public double PhaseLead = Math.PI / 2;                                       // displacer ahead of the piston
    // connecting rods; 0 = infinitely long (sinusoidal motion, Schmidt's textbook case, used by the tests)
    public double DisplacerRod = 0.060;
    public double PistonRod = 0.110;

    public double CrankAxisHeight = 0.150;                                       // crankshaft above the floor
    public double PistonPinToTop = 0.022;                                        // piston pin below the piston's top
    public double PistonHeight = 0.030;
    public double DisplacerLength = 0.080;
    public double DisplacerGap = 0.001;                                          // radial: the regenerator annulus
    public double Clearance = 0.0015;                                            // displacer–piston at the closest
    public double HeadSpace = 0.012;                                             // coil space above the displacer's top position

    public double ExpansionDeadExtra = 0.0;                                      // m³ besides the head space
    public double CompressionDeadExtra = 6e-6;                                   // m³: ports, the pressure line

    private double overlap = double.NaN;                                         // G, computed once


    public double Area => Math.PI * Bore * Bore / 4;
    public double DisplacerSwept => 2 * DisplacerCrank * Area;                   // m³
    public double PistonSwept => 2 * PistonCrank * Area;                         // m³
    public double ExpansionDead => HeadSpace * Area + ExpansionDeadExtra;        // V_e0
    public double CompressionDead => Clearance * Area + CompressionDeadExtra;    // V_c0
    public double RegeneratorVolume {
        get {
            double rOuter = Bore / 2, rInner = rOuter - DisplacerGap;
            return Math.PI * (rOuter * rOuter - rInner * rInner) * DisplacerLength;
        }
    }


    // ---- kinematics ----

    public static double Offset(double r, double l, double phi) {
        if (l <= 0) return r * Math.Cos(phi);
        double s = r * Math.Sin(phi);
        return r * Math.Cos(phi) + Math.Sqrt(l * l - s * s) - l;
    }

    public static double OffsetDerivative(double r, double l, double phi) {
        double sin = Math.Sin(phi), cos = Math.Cos(phi);
        if (l <= 0) return -r * sin;
        double s = r * sin;
        return -r * sin - r * r * sin * cos / Math.Sqrt(l * l - s * s);
    }

    public double DisplacerOffset(double theta) => Offset(DisplacerCrank, DisplacerRod, theta);
    public double PistonOffset(double theta) => Offset(PistonCrank, PistonRod, theta - PhaseLead);
    public double DisplacerOffsetDerivative(double theta) => OffsetDerivative(DisplacerCrank, DisplacerRod, theta);
    public double PistonOffsetDerivative(double theta) => OffsetDerivative(PistonCrank, PistonRod, theta - PhaseLead);

    // G = −min over θ of (u_d − u_p): found on a fine grid, then refined by golden section
    public double Overlap {
        get {
            if (!double.IsNaN(overlap)) return overlap;
            Func<double, double> gap = t => DisplacerOffset(t) - PistonOffset(t);
            const int n = 3600;
            int best = 0;
            double bestValue = double.MaxValue;
            for (int i = 0; i < n; i++) {
                double v = gap(2 * Math.PI * i / n);
                if (v < bestValue) { bestValue = v; best = i; }
            }
            double a = 2 * Math.PI * (best - 1) / n, b = 2 * Math.PI * (best + 1) / n;
            double g = (Math.Sqrt(5) - 1) / 2;
            for (int k = 0; k < 60; k++) {
                double c = b - g * (b - a), d = a + g * (b - a);
                if (gap(c) < gap(d)) b = d; else a = c;
            }
            overlap = -gap((a + b) / 2);
            return overlap;
        }
    }


    // ---- volumes (m³) and their derivatives with respect to θ ----

    public double ExpansionVolume(double theta) => ExpansionDead + Area * (DisplacerCrank - DisplacerOffset(theta));
    public double CompressionVolume(double theta) =>
        CompressionDead + Area * (DisplacerOffset(theta) - PistonOffset(theta) + Overlap);
    public double TotalVolume(double theta) => ExpansionVolume(theta) + RegeneratorVolume + CompressionVolume(theta);

    public double ExpansionVolumeDerivative(double theta) => -Area * DisplacerOffsetDerivative(theta);
    public double CompressionVolumeDerivative(double theta) =>
        Area * (DisplacerOffsetDerivative(theta) - PistonOffsetDerivative(theta));
    public double TotalVolumeDerivative(double theta) => -Area * PistonOffsetDerivative(theta);

    // the piston's dead points give the smallest and largest total volume
    public double MinVolume => TotalVolume(PhaseLead);
    public double MaxVolume => TotalVolume(PhaseLead + Math.PI);
    public double MeanVolume {
        get {
            const int n = 720;
            double sum = 0;
            for (int i = 0; i < n; i++) sum += TotalVolume(2 * Math.PI * i / n);
            return sum / n;
        }
    }


    // ---- heights above the floor (m), for placing the parts ----

    public double PistonPinHeight(double theta) => CrankAxisHeight + PistonRod + PistonOffset(theta);
    public double PistonTopHeight(double theta) => PistonPinHeight(theta) + PistonPinToTop;
    // the crosshead at the lower end of the displacer rod, below the piston (the rod runs through it)
    public double DisplacerPinHeight(double theta) => CrankAxisHeight + DisplacerRod + DisplacerOffset(theta);
    public double DisplacerBottomHeight(double theta) =>
        CrankAxisHeight + PistonRod + PistonPinToTop + Overlap + Clearance + DisplacerOffset(theta);
    public double DisplacerTopHeight(double theta) => DisplacerBottomHeight(theta) + DisplacerLength;
    // the displacer rod: from its crosshead to the displacer's bottom, a fixed length
    public double DisplacerRodLength => DisplacerBottomHeight(0) - DisplacerPinHeight(0);
    // the inside of the cylinder's top (the heater head): the head space above the displacer's highest position
    public double HeadHeight => DisplacerTopHeight(0) + HeadSpace;
    public double PistonLowestBottom => PistonTopHeight(PhaseLead + Math.PI) - PistonHeight;
    public double DisplacerPinHighest => DisplacerPinHeight(0);
}
