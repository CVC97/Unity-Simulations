using System;


// The experiment's settings (plan §2, §5): the source, the energy, the lattice, the object, the detector. Lengths in
// metres from the source (the focus), energies in keV.
public sealed class GinixSetup {
    public const double RealDetectorZ = 5.23167;                                // the carpet notebook's distance
    // the instrument's figures (Carlo, 2026-12-12): 6.0–13.8 keV; the KB focus ≈ 200–300 nm, a waveguide down to below
    // 10–50 nm. One value is taken from each range.
    public const double MinKeV = 6.0, MaxKeV = 13.8;
    public const double KbFocusFwhm = 300e-9, WaveguideFwhm = 20e-9;

    public double EnergyKeV = 8;
    public bool Waveguide;                                                      // false: the KB focus is the source
    public double SourceFwhm = KbFocusFwhm;
    public double DetectorZ = RealDetectorZ;
    public double PixelSize = 3.76e-6;                                          // the physical detector pixel
    public int Binning = 8;
    public int WindowPixels = 2048;                                             // the window of binned pixels shown

    public bool LatticeOn = true;
    public double LatticeZ = 0.009071;
    public string LatticeMaterial = "Si";
    public double Period = 10e-6, Duty = 1.0 / 3, LatticeThickness = 8.5e-6;
    public bool Inverse;

    public bool ObjectOn = true;
    public double ObjectZ = 0.150;
    public string ObjectMaterial = "Ta";                                        // a key of the table, or "custom"
    public double ObjectDelta = 1e-6, ObjectBeta = 1e-8;                        // the custom material's n = 1 − δ + iβ (any energy)
    public double ObjectThickness = 0.6e-6, ObjectWidth = 0.3e-3;
    public bool Invert;
    public GinixImage Image;

    public double BinnedPixel => PixelSize * Binning;                           // 30.08 µm
    public double Window => WindowPixels * BinnedPixel;                         // 61.6 mm on the detector
    public double Wavelength => XRay.Wavelength(EnergyKeV);

    // only one order (plan §3): the lattice upstream of the object, both before the detector
    public bool LatticeActive => LatticeOn && LatticeZ > 0 && LatticeZ < DetectorZ && (!ObjectOn || LatticeZ < ObjectZ);
    public bool ObjectActive => ObjectOn && Image != null && ObjectZ > 0 && ObjectZ < DetectorZ;

    public GinixSetup Clone() => (GinixSetup)MemberwiseClone();

    public GinixLattice MakeLattice() {
        (double delta, double beta) = GinixMaterials.Index(LatticeMaterial, EnergyKeV);
        return new GinixLattice {
            Period = Period, Duty = Duty, Thickness = LatticeThickness, Delta = delta, Beta = beta,
            Wavelength = Wavelength, Inverse = Inverse,
        };
    }

    public const string CustomMaterial = "custom";
    public bool ObjectCustom => ObjectMaterial == CustomMaterial;

    // the object's δ and β: from the table at the energy, or the viewer's own (kept as they are when the energy changes)
    public (double delta, double beta) ObjectIndex =>
        ObjectCustom ? (ObjectDelta, ObjectBeta) : GinixMaterials.Index(ObjectMaterial, EnergyKeV);
}


// What the parameter screen shows (plan §4.5): the Fresnel-scaled geometry of every pair of planes and what the
// lattice and the object do to the wave. Pixels are the binned detector pixel projected back onto a plane.
public sealed class GinixGeometry {
    public struct Pair {
        public bool Valid;                                                      // 0 < z1 < z2
        public double Z1, Z2;
        public double Magnification;                                            // M = z2/z1
        public double EffectiveDistance;                                        // z_eff = z1 (z2 − z1)/z2, in plane-1 coordinates
        public double PixelAtFirst;                                             // the binned pixel back-projected onto plane 1
        public double FresnelPixel;                                             // p1²/(λ z_eff)
        public double FresnelFeature;                                           // a²/(λ z_eff): a = the period or the object's width
        public double OverTalbot;                                               // z_eff/z_T (lattice pairs)
    }

    public readonly double Wavelength, Talbot;
    public readonly Pair LatticeToObject, LatticeToDetector, ObjectToDetector;
    public readonly double LatticePhase, LatticeAbsorption, ObjectPhase, ObjectAbsorption;
    public readonly double PixelAtObject, FieldOfViewObject, PixelAtLattice, FieldOfViewLattice;
    public readonly double PeriodAtObject, PeriodAtDetector;                    // the lattice's period as it appears there
    public readonly double SourceBlurLatticeAtObject;                           // the lattice's pattern at the object plane, FWHM there
    public readonly double SourceBlurObjectAtObject;                            // the object's hologram, FWHM at the object's scale
    public readonly double FinestFringe;                                        // √(λ z_eff) object → detector, at the object
    public readonly double ObjectFeature;                                       // the object's width / 30, a stripe of the tiger

    public GinixGeometry(GinixSetup s) {
        Wavelength = s.Wavelength;
        GinixLattice lattice = s.MakeLattice();
        Talbot = lattice.TalbotDistance;
        LatticePhase = lattice.PhaseShift;
        LatticeAbsorption = lattice.Absorption;
        (double delta, double beta) = s.ObjectIndex;
        ObjectPhase = XRay.Phase(delta, s.EnergyKeV, s.ObjectThickness);
        ObjectAbsorption = XRay.Absorption(beta, s.EnergyKeV, s.ObjectThickness);

        double p = s.BinnedPixel;
        ObjectFeature = s.ObjectWidth / 30;
        LatticeToObject = MakePair(s.LatticeZ, s.ObjectZ, s.DetectorZ, p, s.Period, Wavelength, Talbot);
        LatticeToDetector = MakePair(s.LatticeZ, s.DetectorZ, s.DetectorZ, p, s.Period, Wavelength, Talbot);
        ObjectToDetector = MakePair(s.ObjectZ, s.DetectorZ, s.DetectorZ, p, ObjectFeature, Wavelength, 0);

        PixelAtObject = p * s.ObjectZ / s.DetectorZ;
        FieldOfViewObject = s.Window * s.ObjectZ / s.DetectorZ;
        PixelAtLattice = p * s.LatticeZ / s.DetectorZ;
        FieldOfViewLattice = s.Window * s.LatticeZ / s.DetectorZ;
        PeriodAtObject = s.Period * s.ObjectZ / s.LatticeZ;
        PeriodAtDetector = s.Period * s.DetectorZ / s.LatticeZ;
        SourceBlurLatticeAtObject = s.SourceFwhm * Math.Max(0, s.ObjectZ - s.LatticeZ) / s.LatticeZ;
        SourceBlurObjectAtObject = s.SourceFwhm * Math.Max(0, s.DetectorZ - s.ObjectZ) / s.ObjectZ;
        FinestFringe = Math.Sqrt(Wavelength * Math.Max(0, ObjectToDetector.EffectiveDistance));
    }

    private static Pair MakePair(double z1, double z2, double zDet, double pixel, double feature, double lambda, double talbot) {
        var pair = new Pair { Z1 = z1, Z2 = z2, Valid = z1 > 0 && z1 < z2 };
        if (!pair.Valid) return pair;
        pair.Magnification = z2 / z1;
        pair.EffectiveDistance = GinixLattice.EffectiveDistance(z1, z2);
        pair.PixelAtFirst = pixel * z1 / zDet;
        pair.FresnelPixel = pair.PixelAtFirst * pair.PixelAtFirst / (lambda * pair.EffectiveDistance);
        pair.FresnelFeature = feature * feature / (lambda * pair.EffectiveDistance);
        pair.OverTalbot = talbot > 0 ? pair.EffectiveDistance / talbot : 0;
        return pair;
    }
}
