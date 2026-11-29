using System;
using System.Collections.Generic;


// The air-standard cycles for comparison (combustion_plan.md §3, the helper "Idealer Prozess"): air with constant
// c_v = 718 J/(kg K), κ = 1.4, the same mass, compression ratio and heat per cycle as the engine, closed, without gas
// exchange, without losses. From the state at the start of compression (bottom dead centre):
//     Otto:   isentropic compression, heat at constant volume, isentropic expansion, heat out at constant volume
//             η = 1 − ε^(1−κ)
//     Diesel: the heat at constant pressure instead (cut-off ratio r_c = V₃/V₂ = T₃/T₂)
//             η = 1 − ε^(1−κ) (r_c^κ − 1) / (κ (r_c − 1))
public class CombustionIdealCycle {
    public const double Kappa = 1.4;
    public const double Cv = 718;
    public const double Cp = Cv * Kappa;

    public CombustionFuel Kind;
    public double CompressionRatio;
    public double V1, V2, V3;                                                  // m³: BDC, TDC, end of heat addition
    public double P1, P2, P3, P4;                                              // Pa
    public double T1, T2, T3, T4;                                              // K
    public double Heat;                                                        // J per cycle

    public double Efficiency => Kind == CombustionFuel.Petrol ? OttoEfficiency(CompressionRatio)
                                                               : DieselEfficiency(CompressionRatio, CutOffRatio);
    public double CutOffRatio => V3 / V2;
    public double Work => Efficiency * Heat;

    public static double OttoEfficiency(double epsilon) => 1 - Math.Pow(epsilon, 1 - Kappa);

    public static double DieselEfficiency(double epsilon, double cutOff) {
        if (cutOff <= 1 + 1e-9) return OttoEfficiency(epsilon);
        return 1 - Math.Pow(epsilon, 1 - Kappa) * (Math.Pow(cutOff, Kappa) - 1) / (Kappa * (cutOff - 1));
    }

    // mass m at (p1, T1) in V1 = V_max; heat Q per cycle
    public static CombustionIdealCycle Make(CombustionFuel kind, double epsilon, double vMax, double p1, double t1, double heat) {
        var c = new CombustionIdealCycle { Kind = kind, CompressionRatio = epsilon, Heat = Math.Max(0, heat) };
        double mass = p1 * vMax / (CombustionGas.AirR * t1);
        c.V1 = vMax;
        c.V2 = vMax / epsilon;
        c.P1 = p1;
        c.T1 = t1;
        c.T2 = t1 * Math.Pow(epsilon, Kappa - 1);
        c.P2 = p1 * Math.Pow(epsilon, Kappa);
        if (kind == CombustionFuel.Petrol) {
            c.V3 = c.V2;
            c.T3 = c.T2 + c.Heat / (mass * Cv);
            c.P3 = c.P2 * c.T3 / c.T2;
        } else {
            c.T3 = c.T2 + c.Heat / (mass * Cp);
            c.P3 = c.P2;
            c.V3 = Math.Min(c.V2 * c.T3 / c.T2, vMax);                          // a huge heat would burn past BDC
        }
        c.P4 = c.P3 * Math.Pow(c.V3 / c.V1, Kappa);
        c.T4 = c.T3 * Math.Pow(c.V3 / c.V1, Kappa - 1);
        return c;
    }

    // pressure on the expansion line (V₃ … V₁) and on the compression line (V₂ … V₁)
    public double ExpansionPressure(double v) => P3 * Math.Pow(V3 / v, Kappa);
    public double CompressionPressure(double v) => P1 * Math.Pow(V1 / v, Kappa);

    // the closed loop as points (V, p), for the oscilloscope: compression, heat addition, expansion, heat removal
    public List<(double v, double p)> Loop(int n) {
        var points = new List<(double, double)>(2 * n + 4);
        for (int i = 0; i <= n; i++) {                                          // geometric spacing: dense near TDC
            double v = V1 * Math.Pow(V2 / V1, (double)i / n);
            points.Add((v, CompressionPressure(v)));
        }
        if (Kind == CombustionFuel.Diesel) points.Add((V2, P3));
        for (int i = 0; i <= n; i++) {
            double v = V3 * Math.Pow(V1 / V3, (double)i / n);
            points.Add((v, ExpansionPressure(v)));
        }
        points.Add((V1, P1));
        return points;
    }
}
