using System;


// The working gas as a mixture of two ideal gases (combustion_plan.md §3): air (the fresh charge; the petrol vapour in
// it is counted as air) and the products of stoichiometric combustion, mixed by the products' mass fraction f.
// c_p is linear in T for each (fits 300 … 2500 K, no dissociation), so κ falls with temperature:
//     air       c_p = 962 + 0.144 T  J/(kg K),  R = 287     (κ 1.40 at 300 K, 1.30 at 2000 K)
//     products  c_p = 1040 + 0.18 T  J/(kg K),  R = 290     (κ 1.36 at 300 K, 1.26 at 2000 K)
// Internal energy u(T) = (a − R) T + b T²/2 (+ an offset for the products so that both are equal at 298 K: then burning
// at 298 K releases exactly the heating value). Being quadratic in T, u → T is closed form.
public static class CombustionGas {
    public const double AirR = 287;                                             // also the plenum's and the throttle's
    public const double ReferenceT = 298.15;
    public static double AirA { get; private set; } = 962;
    public static double AirB { get; private set; } = 0.144;
    public static double ProductsA { get; private set; } = 1040;
    public static double ProductsB { get; private set; } = 0.18;
    public static double ProductsR { get; private set; } = 290;
    public static double ProductsOffset { get; private set; }

    static CombustionGas() => UseRealProperties();

    public static void UseRealProperties() => Set(962, 0.144, 1040, 0.18, 290);

    // for the tests: one gas with constant c_p, air and products alike (the textbook's air-standard gas)
    public static void UseConstantProperties(double cp) => Set(cp, 0, cp, 0, AirR);

    private static void Set(double airA, double airB, double productsA, double productsB, double productsR) {
        AirA = airA; AirB = airB; ProductsA = productsA; ProductsB = productsB; ProductsR = productsR;
        ProductsOffset = (AirA - AirR) * ReferenceT + AirB / 2 * ReferenceT * ReferenceT
                         - ((ProductsA - ProductsR) * ReferenceT + ProductsB / 2 * ReferenceT * ReferenceT);
    }

    public static double GasConstant(double f) => AirR + f * (ProductsR - AirR);

    // u(T) = A T + B T² + C
    private static void Coefficients(double f, out double a, out double b, out double c) {
        a = (1 - f) * (AirA - AirR) + f * (ProductsA - ProductsR);
        b = ((1 - f) * AirB + f * ProductsB) / 2;
        c = f * ProductsOffset;
    }

    public static double InternalEnergy(double t, double f) {
        Coefficients(f, out double a, out double b, out double c);
        return a * t + b * t * t + c;
    }

    public static double Enthalpy(double t, double f) => InternalEnergy(t, f) + GasConstant(f) * t;

    public static double Temperature(double u, double f) {
        Coefficients(f, out double a, out double b, out double c);
        return 2 * (u - c) / (a + Math.Sqrt(a * a + 4 * b * (u - c)));      // the root of b T² + a T + c − u, stable form
    }

    public static double TemperatureFromEnthalpy(double h, double f) {
        Coefficients(f, out double a, out double b, out double c);
        a += GasConstant(f);
        return 2 * (h - c) / (a + Math.Sqrt(a * a + 4 * b * (h - c)));
    }

    public static double Cp(double t, double f) =>
        (1 - f) * (AirA + AirB * t) + f * (ProductsA + ProductsB * t);

    public static double Cv(double t, double f) => Cp(t, f) - GasConstant(f);

    public static double Kappa(double t, double f) {
        double cp = Cp(t, f);
        return cp / (cp - GasConstant(f));
    }


    // Mass flow through an orifice (a valve, the throttle) from (pUp, tUp) to pDown, kg/s: the compressible nozzle
    // equation, choked below the critical pressure ratio. Close to equal pressures Ψ has an infinite slope, which makes
    // an explicit integrator chatter; above pr = 0.985 it is continued linearly to zero (the flow there is tiny anyway).
    public static double Orifice(double area, double pUp, double tUp, double r, double kappa, double pDown) {
        if (area <= 0 || pUp <= 0) return 0;
        double pr = pDown / pUp;
        if (pr >= 1) return 0;
        double psi;
        double critical = Math.Exp(kappa / (kappa - 1) * Math.Log(2 / (kappa + 1)));
        if (pr <= critical) {
            psi = Math.Sqrt(kappa) * Math.Exp((kappa + 1) / (2 * (kappa - 1)) * Math.Log(2 / (kappa + 1)));
        } else {
            const double linear = 0.985;
            if (pr < linear) {
                psi = Psi(pr, kappa);
            } else {
                psi = Psi(linear, kappa) * (1 - pr) / (1 - linear);
            }
        }
        return area * pUp / Math.Sqrt(r * tUp) * psi;
    }

    private static double Psi(double pr, double kappa) {
        double ln = Math.Log(pr);
        double v = 2 * kappa / (kappa - 1) * (Math.Exp(2 / kappa * ln) - Math.Exp((kappa + 1) / kappa * ln));
        return Math.Sqrt(Math.Max(v, 0));
    }
}
