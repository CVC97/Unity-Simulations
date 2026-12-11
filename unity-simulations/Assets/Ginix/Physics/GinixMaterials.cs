using System;


// One material of the table (GinixMaterialTable.cs, generated with xraylib): the refractive index n = 1 − δ + iβ on
// the table's energies.
public sealed class MaterialData {
    public readonly string Key, Name, Formula;
    public readonly double Density;                                             // g/cm³
    public readonly double[] Delta, Beta;

    public MaterialData(string key, string name, string formula, double density, double[] delta, double[] beta) {
        Key = key; Name = name; Formula = formula; Density = density; Delta = delta; Beta = beta;
    }
}


// δ and β of the simulation's materials, 5–20 keV (plan §3). Between the table's 0.1 keV steps the values are
// interpolated as power laws (log–log), which is how they fall between absorption edges; an edge (the Au L-edges at
// 11.9–14.4 keV, Ta's and W's at 9.9–12.1 keV) lies between two table points and stays a step of 0.1 keV at most.
// The page's energy slider moves in 0.1 keV, so it always lands on the table.
public static partial class GinixMaterials {
    public static int Count => Table.Length;
    public static MaterialData At(int index) => Table[index];

    public static MaterialData Find(string key) {
        foreach (MaterialData m in Table) {
            if (string.Equals(m.Key, key, StringComparison.OrdinalIgnoreCase)) return m;
        }
        return null;
    }

    public static double MinKeV => TableMinKeV;
    public static double MaxKeV => TableMinKeV + TableStepKeV * (TableCount - 1);

    // (δ, β) of the material at the energy; unknown keys fall back to silicon
    public static (double delta, double beta) Index(string key, double keV) {
        MaterialData m = Find(key) ?? Table[0];
        double x = (Math.Max(MinKeV, Math.Min(MaxKeV, keV)) - TableMinKeV) / TableStepKeV;
        int i = Math.Min((int)Math.Floor(x + 1e-9), TableCount - 2);
        double t = Math.Max(0, Math.Min(1, x - i));
        if (t < 1e-9) return (m.Delta[i], m.Beta[i]);
        if (t > 1 - 1e-9) return (m.Delta[i + 1], m.Beta[i + 1]);
        double e0 = TableMinKeV + i * TableStepKeV, e1 = e0 + TableStepKeV, e = e0 + t * TableStepKeV;
        double s = Math.Log(e / e0) / Math.Log(e1 / e0);
        return (PowerLaw(m.Delta[i], m.Delta[i + 1], s), PowerLaw(m.Beta[i], m.Beta[i + 1], s));
    }

    private static double PowerLaw(double a, double b, double s) =>
        a > 0 && b > 0 ? Math.Exp((1 - s) * Math.Log(a) + s * Math.Log(b)) : a + s * (b - a);
}


// The wave: λ from the photon energy, k = 2π/λ.
public static class XRay {
    public const double HcKeVMetre = 1.239841984332e-9;                         // h c in keV·m

    public static double Wavelength(double keV) => HcKeVMetre / keV;
    public static double WaveNumber(double keV) => 2 * Math.PI / Wavelength(keV);

    // phase shift (rad, the retardation's magnitude δ k d) and intensity absorption 1 − exp(−2 β k d) of a layer
    public static double Phase(double delta, double keV, double thickness) => delta * WaveNumber(keV) * thickness;
    public static double Absorption(double beta, double keV, double thickness) =>
        1 - Math.Exp(-2 * beta * WaveNumber(keV) * thickness);
}
