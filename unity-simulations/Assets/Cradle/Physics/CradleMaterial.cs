using System;


public enum CradleMaterialKind { Steel, Aluminium, Carbide, Lead }


// The balls' materials (cradle_plan.md §2): all Ø 40 mm, so only the mass and the contact differ. Elastic constants and
// densities are handbook values; the restitution against steel at 1 m/s is the calibration of the viscoelastic damping
// (Hunt–Crossley, Contact.cs), an estimate for polished balls. Lead is elastic-plastic (Thornton): its yield pressure is
// the one number tuned, to a restitution of ≈ 0.2 at 1 m/s (cradle design notes).
public sealed class CradleMaterial {
    public readonly CradleMaterialKind Kind;
    public readonly string Name;
    public readonly double Young;                   // Pa
    public readonly double Poisson;
    public readonly double Density;                 // kg/m³
    public readonly double RestitutionOnSteel;      // at 1 m/s; elastic materials only
    public readonly double YieldPressure;           // Pa, Thornton's limiting contact pressure; 0 = elastic

    private CradleMaterial(CradleMaterialKind kind, string name, double young, double poisson, double density,
                           double restitution, double yieldPressure) {
        Kind = kind;
        Name = name;
        Young = young;
        Poisson = poisson;
        Density = density;
        RestitutionOnSteel = restitution;
        YieldPressure = yieldPressure;
    }

    public bool Plastic => YieldPressure > 0;

    // chrome steel (100Cr6): 263 g
    public static readonly CradleMaterial Steel = new CradleMaterial(CradleMaterialKind.Steel, "steel", 210e9, 0.29, 7850, 0.98, 0);
    // an aluminium alloy: 90 g; softer and lossier on steel
    public static readonly CradleMaterial Aluminium = new CradleMaterial(CradleMaterialKind.Aluminium, "aluminium", 70e9, 0.33, 2700, 0.85, 0);
    // tungsten carbide (WC-Co): 523 g, the stiffest
    public static readonly CradleMaterial Carbide = new CradleMaterial(CradleMaterialKind.Carbide, "carbide", 600e9, 0.22, 15600, 0.97, 0);
    // hard lead, the dynamic yield pressure (Thornton's p_y) 60 MPa: 380 g
    public static readonly CradleMaterial Lead = new CradleMaterial(CradleMaterialKind.Lead, "lead", 16e9, 0.44, 11340, 0, 60e6);

    public static CradleMaterial Of(CradleMaterialKind kind) {
        switch (kind) {
            case CradleMaterialKind.Aluminium: return Aluminium;
            case CradleMaterialKind.Carbide: return Carbide;
            case CradleMaterialKind.Lead: return Lead;
            default: return Steel;
        }
    }

    public double MassOfBall(double radius) => Density * 4.0 / 3.0 * Math.PI * radius * radius * radius;
}
