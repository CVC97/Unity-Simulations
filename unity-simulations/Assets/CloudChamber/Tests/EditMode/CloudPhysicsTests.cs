using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;


// The Nebelkammer's physics (cloud_chamber_plan.md §3, tests): the transport against NIST and the textbook formulas,
// the cosmic rays against their distributions, the decay chain, the rates, the field, the measurement, determinism.
public class CloudPhysicsTests {
    private static readonly CloudMedium Gas = CloudMedium.Gas();
    private static readonly CloudMedium Air = CloudMedium.DryAir();

    // an unbounded transport in the gas (no walls), all physics on
    private static CloudTransport Free(Action<TransportOptions> change = null, CloudMedium medium = null) {
        var o = new TransportOptions { Bounded = false };
        change?.Invoke(o);
        return new CloudTransport(medium ?? Gas, o);
    }

    // a NIST column at e, log–log between its points (where the column has values)
    private static double Interpolate(double[] energy, double[] values, double e) {
        int i = 0;
        while (i < energy.Length - 2 && energy[i + 1] <= e) i++;
        double u = Math.Log(e / energy[i]) / Math.Log(energy[i + 1] / energy[i]);
        return Math.Exp(Math.Log(values[i]) + u * (Math.Log(values[i + 1]) - Math.Log(values[i])));
    }


    // ---- alphas ----

    [Test]
    public void AlphaRangeInDryAirMatchesAstar() {
        // the range integrated from ASTAR's stopping powers against ASTAR's own CSDA range, 5.49 MeV in dry air at 15 °C
        double expected = Interpolate(CloudStopping.AlphaEnergy(CloudStopping.Component.Air), CloudStopping.AlphaRange(CloudStopping.Component.Air), 5.49)
                          / Air.Density / 100;                                  // m
        double ours = Air.AlphaRange(5.49);
        Assert.AreEqual(expected, ours, 0.01 * expected, $"ours {ours * 100:F3} cm, ASTAR {expected * 100:F3} cm");
        Assert.AreEqual(0.0411, ours, 0.0005);
        // in the chamber's cold gas ≈ 15 % shorter
        Assert.AreEqual(1 / 1.147, Gas.AlphaRange(5.49) / ours, 0.01);
        // the table's inverse
        Assert.AreEqual(5.49, Gas.AlphaEnergy(Gas.AlphaRange(5.49)), 1e-9);
    }

    [Test]
    public void AlphaDepositsItsEnergyWithTheBraggPeakNearTheEnd() {
        var tr = Free(o => o.Straggling = false);
        var rng = new CloudRandom(1);
        CloudTrack t = tr.Alpha(rng, new Vec3d(0, 0.005, 0), Vec3d.UnitX, 5.49, 0, TrackOrigin.Source, "am241");
        Assert.IsTrue(t.Stopped);
        Assert.AreEqual(5.49, t.Deposited(), 1e-9);
        Assert.AreEqual(Gas.AlphaRange(5.49), t.PathLength(), 1e-9);
        // the energy loss per length is largest in the last fifth of the path
        double best = 0, bestAt = 0, path = 0;
        for (int i = 0; i < t.Deposit.Count; i++) {
            double ds = (t.Points[i + 1] - t.Points[i]).Length;
            if (ds > 0 && t.Deposit[i] / ds > best) { best = t.Deposit[i] / ds; bestAt = path + ds / 2; }
            path += ds;
        }
        Assert.Greater(bestAt / path, 0.8, $"the peak at {bestAt / path:P0} of the path");
        Assert.Greater(best, 1.5 * Gas.AlphaStopping(5.49));
    }

    [Test]
    public void PaperStopsAlphas() {
        CloudMedium paper = CloudMedium.Paper();
        Assert.Less(paper.AlphaRange(5.5), 80e-6, "80 µm of paper stop 5.5 MeV");
        var tr = Free();
        var rng = new CloudRandom(2);
        for (int i = 0; i < 50; i++) {
            Vec3d d = rng.Hemisphere(CloudGeometry.SourceAxis);
            CloudTrack t = tr.Alpha(rng, CloudGeometry.SourcePosition, d, 5.486, 0, TrackOrigin.Source, "am241",
                                    paper, 0.008, CloudChamberModel.PaperThickness);
            Assert.Less(t.PathLength(), 0.008 / Math.Max(0.05, Math.Sqrt(d.X * d.X + d.Z * d.Z)) + 1e-3);
            Assert.AreEqual(5.486, t.Accounted(), 1e-9);
        }
    }


    // ---- electrons ----

    [Test]
    public void ElectronMeanPathMatchesEstarCsdaRange() {
        // dry air at the layer's temperature: the mean path to rest of the stepping (restricted loss + delta rays +
        // scattering) against ESTAR's CSDA range
        CloudMedium cold = CloudMedium.DryAir(CloudMedium.LayerTemperature);
        var tr = Free(null, cold);
        var rng = new CloudRandom(3);
        foreach (double e in new[] { 0.05, 0.3 }) {
            double sum = 0;
            const int n = 300;
            for (int i = 0; i < n; i++) sum += tr.Electron(rng, ParticleKind.Electron, default, Vec3d.UnitX, e, 0, TrackOrigin.Source, "").PathLength();
            double csda = Interpolate(CloudStopping.ElectronEnergy(CloudStopping.Component.Air), CloudStopping.ElectronRange(CloudStopping.Component.Air), e)
                          / cold.Density / 100;
            Assert.AreEqual(csda, sum / n, 0.05 * csda, $"{e} MeV: mean path {sum / n * 100:F2} cm, ESTAR {csda * 100:F2} cm");
        }
    }

    [Test]
    public void DeflectionAfterOneCentimetreMatchesHighland() {
        var tr = Free(o => { o.DeltaRays = false; o.EnergyLoss = false; });
        var rng = new CloudRandom(4);
        const double e = 1.0, length = 0.01;
        var angles = new List<double>();
        for (int i = 0; i < 4000; i++) {
            // step along x until 1 cm is done: the scattering of the stepper
            Vec3d d = Vec3d.UnitX;
            double done = 0;
            while (done < length - 1e-12) {
                double ds = Math.Min(tr.Options.MaxStep, length - done);
                d = CloudTransport.Scatter(rng, Gas, d, ds, e, Particles.ElectronMass, tr.Options.HighlandReference);
                done += ds;
            }
            angles.Add(Math.Atan2(d.Y, d.X));                                   // projected on the x-y plane
        }
        // the core's width (the median absolute deviation, robust against the single-scattering tail)
        angles.Sort();
        double median = angles[angles.Count / 2];
        var dev = angles.Select(a => Math.Abs(a - median)).OrderBy(a => a).ToList();
        double width = 1.4826 * dev[dev.Count / 2];
        double highland = CloudTransport.Highland(Gas, length, e, Particles.ElectronMass, length);
        Assert.AreEqual(highland, width, 0.05 * highland, $"width {width * 1e3:F2} mrad, Highland {highland * 1e3:F2} mrad");
    }

    [Test]
    public void ElectronEnergyIsConserved() {
        var tr = Free();
        var rng = new CloudRandom(5);
        foreach (double e in new[] { 0.02, 0.2, 2.0 }) {
            for (int i = 0; i < 20; i++) {
                CloudTrack t = tr.Electron(rng, ParticleKind.Electron, default, rng.Direction(), e, 0, TrackOrigin.Source, "");
                foreach (CloudTrack f in t.Family()) Assert.AreEqual(f.Energy, f.Accounted(), 1e-9 * Math.Max(1, f.Energy));
                double total = t.Family().Sum(f => f.Deposited() + f.Radiated + f.Escaped);
                Assert.AreEqual(e, total, 1e-9 * e);
            }
        }
    }

    [Test]
    public void CurlInUniformFieldHasRadiusPOverQB() {
        var tr = Free(o => { o.Scattering = false; o.EnergyLoss = false; o.DeltaRays = false; o.MaxSteps = 3000; });
        tr.Field = CloudField.Uniform(0.1);
        var rng = new CloudRandom(6);
        foreach ((ParticleKind kind, double sense) in new[] { (ParticleKind.Electron, 1.0), (ParticleKind.Positron, -1.0) }) {
            CloudTrack t = tr.Electron(rng, kind, default, Vec3d.UnitX, 1.0, 0, TrackOrigin.Source, "");
            double expected = Particles.Momentum(1.0, Particles.ElectronMass) / (Particles.MeVPerTeslaMetre * 0.1);
            // every point on the circle about the centre at (0, ·, ∓r) … the electron (q < 0) moving +x in B up turns
            // towards −z: its centre is at z = −r
            var centre = new Vec3d(0, 0, -sense * expected);
            foreach (Vec3d p in t.Points.Take(400)) {
                double r = Math.Sqrt(Math.Pow(p.X - centre.X, 2) + Math.Pow(p.Z - centre.Z, 2));
                Assert.AreEqual(expected, r, 0.01 * expected);
                Assert.AreEqual(0, p.Y, 1e-12);
            }
        }
    }


    // ---- muons ----

    [Test]
    public void MuonZenithFollowsCosSquared() {
        var rng = new CloudRandom(7);
        const int n = 200000, bins = 10;
        var counts = new int[bins];
        for (int i = 0; i < n; i++) {
            double cos = -CloudChamberModel.CosmicDirection(rng).Y;
            counts[Math.Min(bins - 1, (int)(cos * bins))]++;
        }
        // through a horizontal surface: dN ∝ cos² θ · cos θ dΩ, so in cos θ ∝ u³: a bin holds (b⁴ − a⁴)
        double chi2 = 0;
        for (int b = 0; b < bins; b++) {
            double lo = (double)b / bins, hi = (b + 1.0) / bins;
            double expected = n * (Math.Pow(hi, 4) - Math.Pow(lo, 4));
            chi2 += Math.Pow(counts[b] - expected, 2) / expected;
        }
        Assert.Less(chi2, 27.9, "χ² with 9 degrees of freedom, p = 0.001");
    }

    [Test]
    public void MuonRateAndVisibleLengths() {
        var model = new CloudChamberModel(8);
        var lengths = new List<double>();
        int throughPlate = 0;
        const double seconds = 1500;
        for (int i = 0; i < seconds; i++) {
            model.Advance(1);
            foreach (CloudTrack t in model.NewTracks) {
                if (!t.IsMuon) continue;
                Vec3d d = (t.End - t.Points[0]).Normalized();
                double s = (CloudGeometry.LayerThickness / 2 - t.Points[0].Y) / d.Y;
                Vec3d mid = t.Points[0] + d * s;
                double h = CloudGeometry.PlateHalf;
                if (Math.Abs(mid.X) > h || Math.Abs(mid.Z) > h) continue;
                throughPlate++;
                // the whole crossing of the layer inside the plate's area: its visible length is h / cos θ
                double half = 0.5 * CloudGeometry.LayerThickness / -d.Y;
                Vec3d a = mid - d * half, b = mid + d * half;
                if (Math.Abs(a.X) < h && Math.Abs(a.Z) < h && Math.Abs(b.X) < h && Math.Abs(b.Z) < h) lengths.Add(t.VisibleLength(0.0001));
            }
        }
        double expectedRate = CloudRates.MuonFluxPerCm2Minute / 60 * Math.Pow(2 * CloudGeometry.PlateHalf * 100, 2);
        Assert.AreEqual(expectedRate * seconds, throughPlate, 4 * Math.Sqrt(expectedRate * seconds), "≈ 34 per second through the plate");
        // ⟨h / cos θ⟩ with cos θ ∝ u³: 4h/3; longer than 5 cm: (h / 5 cm)⁴
        double mean = lengths.Average();
        Assert.AreEqual(4.0 / 3 * CloudGeometry.LayerThickness, mean, 0.03 * mean);
        double longShare = lengths.Count(l => l > 0.05) / (double)lengths.Count;
        Assert.AreEqual(Math.Pow(CloudGeometry.LayerThickness / 0.05, 4), longShare, 0.0008);
    }


    // ---- thoron ----

    [Test]
    public void ThoronPairsShareThePointAndPo216LivesAFractionOfASecond() {
        var model = new CloudChamberModel(9, new CloudSettings { Source = "thoron", Background = false });
        var parents = new Dictionary<(double, double, double), double>();
        var delays = new List<double>();
        for (int i = 0; i < 2000; i++) {
            model.Advance(1);
            foreach (CloudTrack t in model.NewTracks) {
                Vec3d p = t.Points[0];
                var key = (Math.Round(p.X, 12), Math.Round(p.Y, 12), Math.Round(p.Z, 12));
                if (t.Source == "rn220") parents[key] = t.Time;
                else if (t.Source == "po216") {
                    Assert.IsTrue(parents.TryGetValue(key, out double parentTime), "the daughter starts where the thoron decayed");
                    delays.Add(t.Time - parentTime);
                }
            }
        }
        Assert.Greater(delays.Count, 3000);
        double tau = CloudRates.Po216HalfLife / Math.Log(2);
        Assert.AreEqual(tau, delays.Average(), 4 * tau / Math.Sqrt(delays.Count));
        delays.Sort();
        Assert.AreEqual(CloudRates.Po216HalfLife, delays[delays.Count / 2], 0.04 * CloudRates.Po216HalfLife);
    }


    // ---- rates ----

    [Test]
    public void RatesMatchTheirSettings() {
        const double seconds = 10000;
        var expected = new Dictionary<string, double> {
            ["Compton"] = CloudRates.ComptonPerSecond,
            ["po214"] = CloudRates.RadonBqPerM3 * CloudChamberModel.HoodVolume * CloudRates.RadonDaughtersOnPlate,
            ["am241"] = CloudRates.Am241,
        };
        var model = new CloudChamberModel(10, new CloudSettings { Source = "am241", SourceIn = true },
                                          new TransportOptions { DeltaRays = false });
        int cosmic = 0;
        for (int i = 0; i < seconds; i++) {
            model.Advance(1);
        }
        cosmic = model.Counts["Cosmic"];
        foreach (var kv in expected) {
            double n = kv.Value * seconds;
            Assert.AreEqual(n, model.Counts[kv.Key], 4 * Math.Sqrt(n), kv.Key);
        }
        // muons and cosmic electrons that hit the chamber's box: at most the generated ones, at least those through the plate
        double plate = CloudRates.MuonFluxPerCm2Minute / 60 * Math.Pow(45, 2) * (1 + CloudRates.CosmicElectronShare) * seconds;
        Assert.Greater(cosmic, plate);
        Assert.Less(cosmic, CloudChamberModel.MuonRate * (1 + CloudRates.CosmicElectronShare) * seconds * 1.01);
    }


    // ---- the field ----

    [Test]
    public void MagnetFieldClosedFormMatchesIntegration() {
        CloudField f = CloudField.Magnet(0.12);
        Assert.AreEqual(0.12, f.At(CloudGeometry.SourcePosition).Y, 1e-12);
        foreach (Vec3d p in new[] { CloudGeometry.SourcePosition + new Vec3d(0.03, 0, 0.02), new Vec3d(-0.05, 0.008, 0.07), new Vec3d(0.2, 0.002, -0.1) }) {
            Vec3d closed = f.At(p), numeric = f.Integrated(p, 400);
            Assert.AreEqual(numeric.X, closed.X, 2e-3 * 0.12, $"Bx at {p}");
            Assert.AreEqual(numeric.Y, closed.Y, 2e-3 * 0.12, $"By at {p}");
            Assert.AreEqual(numeric.Z, closed.Z, 2e-3 * 0.12, $"Bz at {p}");
        }
        // vertical over the magnet, weaker towards the edges
        Vec3d edge = f.At(CloudGeometry.SourcePosition + new Vec3d(-0.08, 0, 0));
        Assert.Less(Math.Abs(edge.Y), 0.5 * 0.12);
        Assert.Less(Math.Abs(f.At(CloudGeometry.SourcePosition).X), 1e-6);
    }


    // ---- the measurement ----

    [Test]
    public void MeasurementGivesMomentumAndChargeFromTheCurl() {
        var model = new CloudChamberModel(11, new CloudSettings { Background = false },
                                          new TransportOptions { Scattering = false, EnergyLoss = false, DeltaRays = false, MaxSteps = 2000 });
        model.Transport.Field = CloudField.Uniform(0.1);
        var rng = new CloudRandom(12);
        foreach (ParticleKind kind in new[] { ParticleKind.Electron, ParticleKind.Positron }) {
            CloudTrack t = model.Transport.Electron(rng, kind, CloudGeometry.SourcePosition, new Vec3d(-1, 0, 0), 0.3, 0, TrackOrigin.Source, "sr90");
            TrackMeasurement m = TrackMeasurement.Of(t, model);
            double p = Particles.Momentum(0.3, Particles.ElectronMass);
            Assert.AreEqual(p, m.MomentumMeV, 0.02 * p, kind.ToString());
            Assert.AreEqual(Particles.Charge(kind), m.Charge, kind.ToString());
        }
        // an alpha that stops in the layer: its energy from its range
        var flat = new CloudChamberModel(13, new CloudSettings { Background = false }, new TransportOptions { Straggling = false });
        CloudTrack a = flat.Transport.Alpha(rng, CloudGeometry.SourcePosition, new Vec3d(-1, 0, 0), 5.486, 0, TrackOrigin.Source, "am241");
        TrackMeasurement ma = TrackMeasurement.Of(a, flat);
        Assert.AreEqual(5.486, ma.EnergyMeV, 1e-6);
        Assert.AreEqual(100 * flat.Gas.AlphaRange(5.486), ma.LengthCm, 0.01);
    }


    // ---- determinism ----

    [Test]
    public void SameSeedGivesTheSameTracks() {
        string Run(double step) {
            var m = new CloudChamberModel(42, new CloudSettings { Source = "sr90", SourceIn = true, Field = 0.1 });
            var sb = new System.Text.StringBuilder();
            for (double t = 0; t < 20; t += step) {
                m.Advance(step);
                foreach (CloudTrack tr in m.NewTracks) sb.Append($"{tr.Id}:{tr.Kind}:{tr.Time:R}:{tr.End.X:R}:{tr.Points.Count};");
            }
            return sb.ToString();
        }
        string a = Run(0.0625), b = Run(0.0625), c = Run(0.25);
        Assert.AreEqual(a, b);
        Assert.AreEqual(a, c, "independent of how the time is cut into frames");
    }
}
