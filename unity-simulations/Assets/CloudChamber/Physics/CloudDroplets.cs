using System;
using System.Collections.Generic;


// One droplet as the renderer needs it (physics frame, m and s): where it forms, when (after the track), how long it
// lives, its look, and how it moves: sinking, drifting with the gas, spreading by diffusion. The renderer evolves it on
// the GPU from these numbers and the time.
public struct DropletSeed {
    public Vec3d Position;
    public float Delay;                                                         // s after the track until it forms
    public float Life;                                                          // s from forming to gone
    public float Size;                                                          // m, the drawn radius when grown
    public float Brightness;
    public float Sink;                                                          // m/s downwards
    public float DriftX, DriftZ;                                                // m/s, the gas carrying it
    public float Spread;                                                        // m/√s, diffusion
    public float Seed;                                                          // 0 … 1, its own random direction
}


// The droplets (cloud_chamber_plan.md §3, Droplets): a visual model, not physics. Along each track droplets form in
// proportion to the energy lost per centimetre, compressed (an alpha's 400 × a muon's would be a white bar beside an
// invisible hair): the number per length ∝ (dE/dx)^0.55, each droplet's brightness ∝ (dE/dx)^−0.3, so an alpha's track
// is ≈ 4 × as bright and ≈ 3 × as wide as a minimum-ionising one. Only in the supersaturated layer, weighted by its
// supersaturation. They appear over ≈ 0.05–0.25 s, grow, sink at a few mm/s (Stokes for ≈ 10 µm drops), spread, drift
// with the gas and are gone after ≈ 1.5–2.5 s. Plus the drizzle: the fine rain falling through every running chamber.
public sealed class DropletModel {
    public double PerMetreMip = 600;                                            // droplets per metre of a minimum-ionising track
    public double Exponent = 0.55;
    public double MaxPerMetre = 26000;
    public double BrightnessExponent = -0.3;
    public double SubStep = 0.0005;                                             // m
    public readonly double MipStopping;                                         // MeV/m, a muon at βγ = 3.5 in the gas

    public DropletModel(CloudMedium gas) {
        double m = Particles.MuonMass, betaGamma = 3.5;
        double kinetic = m * (Math.Sqrt(1 + betaGamma * betaGamma) - 1);
        MipStopping = gas.Bethe(kinetic, m, 1);
    }

    // the droplets of a track and its children into `output`; returns how many
    public int Seed(CloudTrack track, CloudRandom rng, List<DropletSeed> output) {
        int before = output.Count;
        float life = (float)rng.Uniform(1.5, 2.5);
        float driftX = (float)(0.002 * rng.Gaussian()), driftZ = (float)(0.002 * rng.Gaussian());
        foreach (CloudTrack t in track.Family()) {
            for (int i = 0; i + 1 < t.Points.Count; i++) {
                Vec3d a = t.Points[i], b = t.Points[i + 1];
                double length = (b - a).Length;
                if (length <= 0 || t.Deposit[i] <= 0) continue;
                double ratio = t.Deposit[i] / length / MipStopping;
                double density = Math.Min(MaxPerMetre, PerMetreMip * Math.Pow(ratio, Exponent));
                float brightness = (float)Math.Pow(Math.Max(0.5, ratio), BrightnessExponent);
                double lateral = 0.0001 * Math.Pow(Math.Max(1, ratio), 0.18);
                int n = Math.Max(1, (int)Math.Ceiling(length / SubStep));
                for (int k = 0; k < n; k++) {
                    Vec3d mid = a + (b - a) * ((k + 0.5) / n);
                    if (!CloudGeometry.InLayer(mid)) continue;
                    int count = rng.Poisson(density * length / n * CloudGeometry.Sensitivity(mid.Y));
                    for (int c = 0; c < count; c++) {
                        Vec3d p = a + (b - a) * ((k + rng.NextDouble()) / n);
                        p = p + new Vec3d(rng.Gaussian(), rng.Gaussian() * 0.6, rng.Gaussian()) * lateral;
                        output.Add(new DropletSeed {
                            Position = p,
                            Delay = (float)(0.04 + 0.2 * Math.Pow(rng.NextDouble(), 2)),
                            Life = life * (float)rng.Uniform(0.85, 1.15),
                            Size = (float)(0.00034 * rng.Uniform(0.75, 1.25)),
                            Brightness = brightness * (float)rng.Uniform(0.7, 1.3),
                            Sink = (float)rng.Uniform(0.002, 0.004),
                            DriftX = driftX, DriftZ = driftZ,
                            Spread = 0.00025f,
                            Seed = (float)rng.NextDouble(),
                        });
                    }
                }
            }
        }
        return output.Count - before;
    }

    // the drizzle: `count` droplets anywhere over the plate in the lowest centimetres, falling faster
    public static void Drizzle(CloudRandom rng, int count, List<DropletSeed> output) {
        double h = CloudGeometry.PlateHalf;
        for (int i = 0; i < count; i++) {
            output.Add(new DropletSeed {
                Position = new Vec3d(rng.Uniform(-h, h), rng.Uniform(0.004, 0.07), rng.Uniform(-h, h)),
                Delay = 0,
                Life = (float)rng.Uniform(2, 4),
                Size = (float)(0.00022 * rng.Uniform(0.7, 1.3)),
                Brightness = (float)rng.Uniform(0.15, 0.4),
                Sink = (float)rng.Uniform(0.008, 0.02),
                DriftX = (float)(0.002 * rng.Gaussian()), DriftZ = (float)(0.002 * rng.Gaussian()),
                Spread = 0.0001f,
                Seed = (float)rng.NextDouble(),
            });
        }
    }
}


// The measurement of a picked track (cloud_chamber_plan.md §3, Measure): what it is, its length in the layer, for an
// alpha that stops in the layer the energy from its range (the range table inverted), for an electron in the field the
// radius of a circle fitted to its first part (seen from above) and the momentum p = q B r.
public sealed class TrackMeasurement {
    public ParticleKind Kind;
    public double LengthCm;
    public double EnergyMeV = -1;                                               // −1: not measurable (leaves the layer, no field)
    public double RadiusCm = -1;                                                // −1: no field; ≥ 100: as good as straight
    public double MomentumMeV = -1;
    public int Charge;                                                          // from the curl in the field (0: no field)
    public double FieldT;
    public bool Whole;                                                          // the whole track in the layer
    public double CentreX, CentreZ;                                             // the fitted circle (physics frame, m)
    public int FitPoints;

    public static TrackMeasurement Of(CloudTrack t, CloudChamberModel model) {
        var m = new TrackMeasurement { Kind = t.Kind, LengthCm = 100 * t.VisibleLength() };
        bool whole = true;
        foreach (Vec3d p in t.Points) if (!CloudGeometry.InLayer(p)) { whole = false; break; }
        m.Whole = whole;
        if (t.IsAlpha && whole && t.Stopped) m.EnergyMeV = model.Gas.AlphaEnergy(t.PathLength());
        Vec3d first = default;
        foreach (Vec3d p in t.Points) if (CloudGeometry.InLayer(p)) { first = p; break; }
        m.FieldT = model.Field.At(first).Y;
        if (Math.Abs(m.FieldT) > 1e-4) m.FitCircle(t, model);
        return m;
    }

    // Kåsa's algebraic fit to the first part in the layer (up to 4 cm, at most half of what is visible), in the x-z plane
    private void FitCircle(CloudTrack t, CloudChamberModel model) {
        var xs = new List<double>();
        var zs = new List<double>();
        double fieldSum = 0;
        double limit = Math.Min(0.04, 0.5 * LengthCm / 100), path = 0;
        bool started = false;
        for (int i = 0; i < t.Points.Count; i++) {
            Vec3d p = t.Points[i];
            if (!CloudGeometry.InLayer(p)) { if (started) break; continue; }
            if (started) path += (p - t.Points[i - 1]).Length;
            started = true;
            xs.Add(p.X);
            zs.Add(p.Z);
            fieldSum += Math.Abs(model.Field.At(p).Y);
            if (path >= limit) break;
        }
        FitPoints = xs.Count;
        if (xs.Count < 5) return;
        // minimise Σ (x² + z² + D x + E z + F)²
        double sxx = 0, sxz = 0, szz = 0, sx = 0, sz = 0, n = xs.Count, sxr = 0, szr = 0, sr = 0;
        double mx = 0, mz = 0;
        for (int i = 0; i < xs.Count; i++) { mx += xs[i]; mz += zs[i]; }
        mx /= n;
        mz /= n;
        for (int i = 0; i < xs.Count; i++) {
            double x = xs[i] - mx, z = zs[i] - mz, r = x * x + z * z;
            sxx += x * x; sxz += x * z; szz += z * z; sx += x; sz += z;
            sxr += x * r; szr += z * r; sr += r;
        }
        // centred: the normal equations for D, E (F = −mean r)
        double det = sxx * szz - sxz * sxz;
        double radius;
        if (Math.Abs(det) < 1e-30) radius = double.PositiveInfinity;
        else {
            double d = -(sxr * szz - szr * sxz) / det, e = -(szr * sxx - sxr * sxz) / det;
            double f = -(sr + d * sx + e * sz) / n;
            double r2 = d * d / 4 + e * e / 4 - f;
            radius = r2 > 0 ? Math.Sqrt(r2) : double.PositiveInfinity;
            CentreX = mx - d / 2;
            CentreZ = mz - e / 2;
        }
        // the curl's sense: the turning of the direction about the vertical, against the field's sign
        double turn = 0;
        for (int i = 2; i < xs.Count; i++) {
            double ax = xs[i - 1] - xs[i - 2], az = zs[i - 1] - zs[i - 2], bx = xs[i] - xs[i - 1], bz = zs[i] - zs[i - 1];
            turn += az * bx - ax * bz;                                          // (a × b)·ŷ
        }
        Charge = turn * FieldT > 0 ? -1 : turn * FieldT < 0 ? 1 : 0;
        RadiusCm = Math.Min(1e4, 100 * radius);
        double b = fieldSum / xs.Count;                                        // the mean field along the fitted part
        MomentumMeV = Particles.MeVPerTeslaMetre * b * Math.Min(radius, 100);
        if (Particles.IsElectron(Kind)) EnergyMeV = Particles.Kinetic(MomentumMeV, Particles.ElectronMass);
    }
}
