using System;


// The chamber's dimensions (cloud_chamber_plan.md §2; estimated, "Maße geschätzt"). The physics' frame is
// right-handed, in metres: x to the right, y up, z towards the viewer at the front; the plate's top at y = 0, its
// centre at the origin. Unity's frame is left-handed (z away from the viewer): Unity = (x, y, −z) (CloudController).
public static class CloudGeometry {
    public const double PlateHalf = 0.225;                                      // the viewing area 45 × 45 cm
    public const double HoodHeight = 0.20;                                      // the glass hood
    public const double LayerThickness = 0.010;                                 // the sensitive layer above the plate
    // the supersaturation: full up to 60 % of the layer, then falling to nothing at its top
    public const double LayerFullShare = 0.6;

    // the source holder: a rod through the right wall, the source on its tip facing −x, in the middle of the layer
    public static readonly Vec3d SourcePosition = new Vec3d(0.075, LayerThickness / 2, 0.0);
    public static readonly Vec3d SourceAxis = new Vec3d(-1, 0, 0);
    public const double SourceRadius = 0.003;                                   // the active spot
    // the absorber: a bent sheet round the tip (half a cylinder about the vertical, this far from the source)
    public const double AbsorberRadius = 0.008;

    // the magnet under the plate, centred below the source: a block 10 × 10 × 5 cm, its pole face this far under the
    // plate's top (the plate and the cooling between)
    public static readonly Vec3d MagnetCentre = new Vec3d(SourcePosition.X, 0, SourcePosition.Z);
    public const double MagnetHalf = 0.05, MagnetHeight = 0.05, MagnetDepth = 0.012;

    // the gas mantle in its dish at the plate's back left
    public static readonly Vec3d MantlePosition = new Vec3d(-0.13, 0.004, -0.15);

    // the light: an LED strip along the left wall, shining across the plate towards +x
    public static readonly Vec3d LightDirection = new Vec3d(1, 0, 0);

    // how much of the layer's supersaturation there is at the height y (0 … 1)
    public static double Sensitivity(double y) {
        if (y < 0 || y > LayerThickness) return 0;
        double full = LayerFullShare * LayerThickness;
        return y <= full ? 1 : (LayerThickness - y) / (LayerThickness - full);
    }

    public static bool InLayer(Vec3d p) => Sensitivity(p.Y) > 0 && Math.Abs(p.X) <= PlateHalf && Math.Abs(p.Z) <= PlateHalf;

    // inside the hood (the gas); below the plate's top or through the glass ends a track
    public static bool InChamber(Vec3d p) =>
        p.Y >= 0 && p.Y <= HoodHeight && Math.Abs(p.X) <= PlateHalf && Math.Abs(p.Z) <= PlateHalf;
}


// What a track is (the labels: α, β⁻, β⁺, μ, e⁻).
public enum ParticleKind { Alpha, Electron, Positron, Muon, AntiMuon }


public static class Particles {
    public const double ElectronMass = 0.51099895;                              // MeV/c²
    public const double MuonMass = 105.6583755;
    public const double AlphaMass = 3727.3794;
    public const double MeVPerTeslaMetre = 299.792458;                          // p [MeV/c] = 299.79 · q[e] · B[T] · r[m]

    public static double Mass(ParticleKind kind) {
        switch (kind) {
            case ParticleKind.Alpha: return AlphaMass;
            case ParticleKind.Muon:
            case ParticleKind.AntiMuon: return MuonMass;
            default: return ElectronMass;
        }
    }

    public static int Charge(ParticleKind kind) {
        switch (kind) {
            case ParticleKind.Alpha: return 2;
            case ParticleKind.Electron:
            case ParticleKind.Muon: return -1;
            default: return 1;
        }
    }

    public static bool IsElectron(ParticleKind kind) => kind == ParticleKind.Electron || kind == ParticleKind.Positron;
    public static bool IsMuon(ParticleKind kind) => kind == ParticleKind.Muon || kind == ParticleKind.AntiMuon;

    // momentum (MeV/c) from the kinetic energy and back
    public static double Momentum(double kinetic, double mass) => Math.Sqrt(kinetic * (kinetic + 2 * mass));
    public static double Kinetic(double momentum, double mass) => Math.Sqrt(momentum * momentum + mass * mass) - mass;
    public static double Beta(double kinetic, double mass) => Momentum(kinetic, mass) / (kinetic + mass);
}
