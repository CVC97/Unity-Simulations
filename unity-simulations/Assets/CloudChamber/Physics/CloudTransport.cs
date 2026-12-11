using System;


// What the transport does (the tests switch parts off).
public sealed class TransportOptions {
    public bool EnergyLoss = true;
    public bool Scattering = true;                                              // electrons: Highland core + single-scattering tail
    public bool DeltaRays = true;
    public bool Straggling = true;                                              // alphas: range straggling, the rare kink
    public bool Bounded = true;                                                 // the chamber's walls and plate end a track
    public double DeltaCut = 0.010;                                             // MeV: lighter delta rays stay in the local loss
    public int MaxGenerations = 3;                                              // delta rays of delta rays …
    public double MaxStep = 0.002;                                              // m (electrons in the gas)
    public double RangeShare = 0.05;                                            // a step at most this share of the residual range
    public double FieldShare = 0.08;                                            // … and of the radius of curvature
    public double EndEnergy = 0.001;                                            // MeV: below, an electron stops on the spot
    public double HighlandReference = 0.01;                                     // m: the thickness in Highland's log term (gas)
    public double KinkProbability = 0.03;                                       // per alpha: a nuclear scattering near the end
    public double RangeStraggling = 0.012;                                      // relative σ of an alpha's range (Bohr, ≈ 1 %)
    public int MaxSteps = 40000;
}


// The particles' way through the chamber (cloud_chamber_plan.md §3): alphas straight from the range table (the Bragg
// curve), electrons by condensed history (a step a fraction of the residual range; the energy loss restricted to delta
// rays below 10 keV, harder ones made explicitly by Møller's 1/T² law; the deflection by Highland's Gaussian core plus a
// single-scattering tail; the Lorentz force on every step), muons straight with Bethe's loss. Physics frame, metres, MeV.
public sealed class CloudTransport {
    public readonly CloudMedium Gas;
    public CloudField Field = CloudField.None;
    public readonly TransportOptions Options;

    // 2π r_e² m_e c²: the Møller and Bethe prefactor per electron (MeV m²)
    private const double MollerK = 2 * Math.PI * CloudMedium.ElectronRadius * CloudMedium.ElectronRadius * Particles.ElectronMass;

    public CloudTransport(CloudMedium gas, TransportOptions options = null) {
        Gas = gas;
        Options = options ?? new TransportOptions();
    }


    // ---- alphas ----

    // an alpha from `start` along `dir` with `energy`; an absorber of `absorberThickness` in `absorber` crossed after
    // `absorberAt` metres of path (0: none). Returns the track (also when the absorber stopped it: then a short stub).
    public CloudTrack Alpha(CloudRandom rng, Vec3d start, Vec3d dir, double energy, double time, TrackOrigin origin, string source,
                            CloudMedium absorber = null, double absorberAt = 0, double absorberThickness = 0) {
        var track = new CloudTrack { Kind = ParticleKind.Alpha, Origin = origin, Source = source, Time = time, Energy = energy };
        track.Start(start);
        track.FieldAtStart = Field.At(start).Y;
        double straggle = Options.Straggling ? Math.Max(0.9, 1 + Options.RangeStraggling * rng.Gaussian()) : 1;
        double e = energy;
        double residual = Gas.AlphaRange(e);                                    // unstraggled residual range, m
        double kinkAt = -1;
        if (Options.Straggling && rng.NextDouble() < Options.KinkProbability) kinkAt = rng.Uniform(0.001, 0.006);
        bool absorberDone = absorber == null || absorberThickness <= 0;
        double path = 0;
        Vec3d p = start, d = dir.Normalized();
        for (int step = 0; step < Options.MaxSteps && residual > 0; step++) {
            double real = residual * straggle;                                  // what is left of this alpha's range
            double ds = real > 0.004 ? 0.0005 : 0.0002;
            ds = Math.Min(ds, real);
            if (!absorberDone && path + ds >= absorberAt) ds = Math.Max(0, absorberAt - path);
            double eAfter = Options.EnergyLoss ? Gas.AlphaEnergy(Math.Max(0, residual - ds / straggle)) : e;
            if (Options.EnergyLoss && residual - ds / straggle <= 1e-12) eAfter = 0;
            Vec3d next = Move(p, ref d, ds, e, Particles.AlphaMass, 2);
            if (Options.Bounded && !CloudGeometry.InChamber(next)) {
                double f = Clip(p, next);
                next = p + (next - p) * f;
                double eExit = e - f * (e - eAfter);
                if (f > 0) track.Add(next, e - eExit);
                track.Escaped += eExit;
                return track;
            }
            if (ds > 0) track.Add(next, e - eAfter);
            path += ds;
            p = next;
            e = eAfter;
            residual = e > 0 ? Gas.AlphaRange(e) : 0;
            if (!absorberDone && path >= absorberAt - 1e-12) {
                absorberDone = true;
                double cosElevation = Math.Max(0.05, Math.Sqrt(d.X * d.X + d.Z * d.Z));
                double length = absorberThickness / cosElevation;
                double left = absorber.AlphaRange(e) - length;
                double eOut = left > 0 ? absorber.AlphaEnergy(left) : 0;
                track.Escaped += e - eOut;                                      // left in the sheet
                e = eOut;
                residual = e > 0 ? Gas.AlphaRange(e) : 0;
                p = p + d * length;
                if (e <= 0) return track;                                       // stopped in the absorber
                track.Add(p, 0);
            }
            if (kinkAt > 0 && residual * straggle <= kinkAt) {
                kinkAt = -1;
                // elastic scattering on a nitrogen nucleus: the alpha turns, the nucleus takes a little energy (its own
                // sub-millimetre stub is left in the local deposit)
                double theta = rng.Uniform(10, 45) * Math.PI / 180;
                double recoil = e * 4 * 4.0 * 14.0 / (18.0 * 18.0) * Math.Pow(Math.Sin(theta / 2), 2);
                d = CloudVec.Deflect(d, theta, 2 * Math.PI * rng.NextDouble());
                track.Deposit[track.Deposit.Count - 1] += recoil;
                e -= recoil;
                residual = Gas.AlphaRange(e);
            }
        }
        track.Stopped = true;
        return track;
    }


    // ---- electrons ----

    // an electron or positron from `start`; with an absorber sheet (a vertical half cylinder about the source) crossed
    // after `absorberAt` metres of path along the first direction
    public CloudTrack Electron(CloudRandom rng, ParticleKind kind, Vec3d start, Vec3d dir, double energy, double time, TrackOrigin origin,
                               string source, int generation = 0, CloudMedium absorber = null, double absorberAt = 0, double absorberThickness = 0) {
        var track = new CloudTrack { Kind = kind, Origin = origin, Source = source, Time = time, Energy = energy };
        track.Start(start);
        track.FieldAtStart = Field.At(start).Y;
        int charge = Particles.Charge(kind);
        double m = Particles.ElectronMass;
        double t = energy;
        bool absorberDone = absorber == null || absorberThickness <= 0;
        double path = 0;
        Vec3d p = start, d = dir.Normalized();
        for (int step = 0; step < Options.MaxSteps; step++) {
            if (t <= Options.EndEnergy || (!Options.EnergyLoss && path > 50)) {
                if (track.Deposit.Count == 0) track.Add(p, 0);
                track.Deposit[track.Deposit.Count - 1] += t;
                track.Stopped = true;
                return track;
            }
            double range = Gas.ElectronRange(t);
            double ds = Math.Min(Options.MaxStep, Options.RangeShare * range);
            Vec3d b = Field.At(p);
            double bMag = b.Length, pMom = Particles.Momentum(t, m);
            if (bMag > 0) ds = Math.Min(ds, Options.FieldShare * pMom / (Particles.MeVPerTeslaMetre * bMag));
            ds = Math.Max(ds, 1e-6);
            if (!absorberDone && path + ds >= absorberAt) ds = Math.Max(1e-9, absorberAt - path);

            // energy loss over the step (CSDA), its radiative share, the explicit delta rays
            double tAfter = t;
            if (Options.EnergyLoss) {
                if (range - ds <= 0) { ds = range; tAfter = 0; }
                else tAfter = Gas.ElectronEnergy(range - ds);
            }
            double loss = t - tAfter;
            double radiated = loss * Gas.RadiativeShare(0.5 * (t + tAfter));
            double collision = loss - radiated;
            double local = collision;
            int deltas = 0;
            double[] deltaEnergy = null, deltaAt = null;
            double tMax = charge < 0 ? t / 2 : t;
            if (Options.DeltaRays && Options.EnergyLoss && generation < Options.MaxGenerations && tMax > Options.DeltaCut) {
                double beta2 = Sq(Particles.Beta(t, m));
                double perMetre = MollerK * Gas.ElectronDensity / beta2;           // MeV/m: dN/dT = perMetre / T²
                double mean = ds * perMetre * Math.Log(tMax / Options.DeltaCut);
                local = Math.Max(0, collision - mean);
                deltas = rng.Poisson(ds * perMetre * (1 / Options.DeltaCut - 1 / tMax));
                if (deltas > 0) {
                    deltaEnergy = new double[deltas];
                    deltaAt = new double[deltas];
                    for (int k = 0; k < deltas; k++) {
                        deltaEnergy[k] = InverseSquare(rng, Options.DeltaCut, tMax);
                        deltaAt[k] = rng.NextDouble();
                    }
                }
            }

            Vec3d before = d;
            Vec3d next = Move(p, ref d, ds, t, m, charge);
            double f = 1;
            bool leaves = Options.Bounded && !CloudGeometry.InChamber(next);
            if (leaves) {
                f = Clip(p, next);
                next = p + (next - p) * f;
            }
            double spent = f * (radiated + local);
            track.Add(next, f * local);
            track.Radiated += f * radiated;
            for (int k = 0; k < deltas; k++) {
                if (deltaAt[k] > f || spent + deltaEnergy[k] > t) continue;
                spent += deltaEnergy[k];
                Vec3d at = p + (next - p) * deltaAt[k];
                Vec3d deltaDir = DeltaDirection(rng, before, deltaEnergy[k], t, m);
                CloudTrack child = Electron(rng, ParticleKind.Electron, at, deltaDir, deltaEnergy[k], time, TrackOrigin.Delta, source, generation + 1);
                child.Parent = track;
                track.Children.Add(child);
            }
            t = Math.Max(0, t - spent);
            path += f * ds;
            p = next;
            if (leaves) {
                track.Escaped += t;
                return track;
            }

            if (!absorberDone && path >= absorberAt - 1e-12) {
                absorberDone = true;
                t = Sheet(rng, absorber, absorberThickness, ref d, t, charge, track);
                if (t <= 0) return track;
                double cosElevation = Math.Max(0.05, Math.Sqrt(d.X * d.X + d.Z * d.Z));
                p = p + d * (absorberThickness / cosElevation);
                track.Add(p, 0);
                continue;
            }

            if (Options.Scattering && t > 0) d = Scatter(rng, Gas, d, ds, t, m, Options.HighlandReference);
        }
        track.Escaped += t;
        return track;
    }

    // through an absorber sheet (horizontal normal along the current direction's horizontal part): a slab of
    // `thickness`, the same stepping without field and without explicit delta rays; returns the kinetic energy out (0:
    // stopped or back-scattered into the holder) and turns `d`. What stays in the sheet counts as escaped.
    private double Sheet(CloudRandom rng, CloudMedium medium, double thickness, ref Vec3d d, double t, int charge, CloudTrack track) {
        double m = Particles.ElectronMass;
        var normal = new Vec3d(d.X, 0, d.Z).Normalized();
        double depth = 0, start = t;
        for (int step = 0; step < Options.MaxSteps; step++) {
            if (t <= Options.EndEnergy) break;
            double range = medium.ElectronRange(t);
            double ds = Math.Max(1e-8, Math.Min(thickness / 10, Options.RangeShare * range));
            double tAfter = range - ds <= 0 ? 0 : medium.ElectronEnergy(range - ds);
            if (range - ds <= 0) ds = range;
            depth += ds * Vec3d.Dot(d, normal);
            t = tAfter;
            if (depth >= thickness) {
                track.Escaped += start - t;
                return t;
            }
            if (depth < 0) break;
            if (t > 0) d = Scatter(rng, medium, d, ds, t, m, thickness);
        }
        track.Escaped += start;
        return 0;
    }


    // ---- muons ----

    // a muon along a straight line through the chamber: from where it enters to where it leaves (the plate, the glass);
    // Bethe's loss in the gas, restricted to delta rays below the cut, the harder ones made explicitly. Returns null if
    // the line misses the chamber.
    public CloudTrack Muon(CloudRandom rng, ParticleKind kind, Vec3d through, Vec3d dir, double momentum, double time) {
        double mass = Particles.MuonMass;
        if (!Chord(through, dir, out double t0, out double t1)) return null;
        Vec3d a = through + dir * t0, b = through + dir * t1;
        double length = t1 - t0;
        double kinetic = Particles.Kinetic(momentum, mass);
        var track = new CloudTrack { Kind = kind, Origin = TrackOrigin.Cosmic, Time = time, Energy = kinetic };
        track.Start(a);
        track.FieldAtStart = Field.At(a).Y;
        double bethe = Gas.Bethe(kinetic, mass, 1);
        double local = bethe * length;
        if (Options.DeltaRays) {
            double gamma = (kinetic + mass) / mass, beta2 = Sq(Particles.Beta(kinetic, mass)), me = Particles.ElectronMass;
            double tMax = 2 * me * beta2 * gamma * gamma / (1 + 2 * gamma * me / mass + Sq(me / mass));
            tMax = Math.Min(tMax, 50);                                          // harder ones (rarer than 1 in 5000) stay local
            if (tMax > Options.DeltaCut) {
                double perMetre = MollerK * Gas.ElectronDensity / beta2;
                local = Math.Max(0, local - length * perMetre * Math.Log(tMax / Options.DeltaCut));
                int n = rng.Poisson(length * perMetre * (1 / Options.DeltaCut - 1 / tMax));
                for (int k = 0; k < n; k++) {
                    double te = InverseSquare(rng, Options.DeltaCut, tMax);
                    Vec3d at = a + dir * (length * rng.NextDouble());
                    CloudTrack child = Electron(rng, ParticleKind.Electron, at, DeltaDirection(rng, dir, te, kinetic, mass), te, time, TrackOrigin.Delta, "");
                    child.Parent = track;
                    track.Children.Add(child);
                }
            }
        }
        track.Add(b, local);
        double left = kinetic - local;
        foreach (CloudTrack c in track.Children) left -= c.Energy;
        track.Escaped = left;
        return track;
    }


    // ---- helpers ----

    // one step of `ds` with the Lorentz force: the direction turned about B by half the angle, the move, the other
    // half (so the points lie on the circle exactly in a uniform field)
    private Vec3d Move(Vec3d p, ref Vec3d d, double ds, double kinetic, double mass, int charge) {
        if (Field.IsZero || ds <= 0) return p + d * ds;
        Vec3d b = Field.At(p + d * (0.5 * ds));
        double bMag = b.Length;
        if (bMag <= 0) return p + d * ds;
        double momentum = Particles.Momentum(kinetic, mass);
        if (momentum <= 0) return p + d * ds;
        Vec3d axis = b / bMag;
        double angle = -charge * Particles.MeVPerTeslaMetre * bMag * ds / momentum;    // dd/ds = (q/p) d × B
        d = CloudVec.Rotate(d, axis, angle / 2);
        Vec3d next = p + d * ds;
        d = CloudVec.Rotate(d, axis, angle / 2).Normalized();
        return next;
    }

    // multiple scattering over a step: Highland's width (its log term at a fixed reference thickness, so the steps add
    // up), plus single scatterings beyond three widths of the reference thickness (screened Rutherford, Z(Z+1) for the
    // atomic electrons)
    public static Vec3d Scatter(CloudRandom rng, CloudMedium medium, Vec3d d, double ds, double kinetic, double mass, double reference) {
        double theta0 = Highland(medium, ds, kinetic, mass, reference);
        double tx = theta0 * rng.Gaussian(), ty = theta0 * rng.Gaussian();
        double theta = Math.Sqrt(tx * tx + ty * ty);
        if (theta > 0) d = CloudVec.Deflect(d, Math.Min(theta, Math.PI), Math.Atan2(ty, tx));
        // the tail begins at three widths over the reference thickness (Highland's width already holds the scatterings
        // below it: started at three per-step widths, the core came out 11 % too wide)
        double thetaMin = 3 * Highland(medium, reference, kinetic, mass, reference);
        if (thetaMin < 2.5) {
            double betaP = Particles.Beta(kinetic, mass) * Particles.Momentum(kinetic, mass);
            double rate = 4 * Math.PI * Sq(CloudMedium.ElectronRadius) * Sq(Particles.ElectronMass / betaP) * medium.ScatteringDensity / (thetaMin * thetaMin);
            int n = rng.Poisson(rate * ds);
            for (int k = 0; k < n; k++) {
                double u = rng.NextDouble();
                double angle = thetaMin / Math.Sqrt(1 - u * (1 - Sq(thetaMin / Math.PI)));
                d = CloudVec.Deflect(d, angle, 2 * Math.PI * rng.NextDouble());
            }
        }
        return d;
    }

    // Highland's θ0 (projected) for a step `ds` (m), with the log term at the thickness `reference`
    public static double Highland(CloudMedium medium, double ds, double kinetic, double mass, double reference) {
        double beta = Particles.Beta(kinetic, mass), p = Particles.Momentum(kinetic, mass);
        double x0 = medium.RadiationLength;
        double factor = Math.Max(0.2, 1 + 0.038 * Math.Log(reference / x0 / (beta * beta)));
        return 13.6 / (beta * p) * Math.Sqrt(ds / x0) * factor;
    }

    // a delta ray's direction: the polar angle from the two-body kinematics, the azimuth at random
    private static Vec3d DeltaDirection(CloudRandom rng, Vec3d d, double te, double kinetic, double mass) {
        double me = Particles.ElectronMass;
        double pe = Particles.Momentum(te, me), p = Particles.Momentum(kinetic, mass);
        double cos = Math.Min(1, te * (kinetic + mass + me) / (pe * p));
        return CloudVec.Deflect(d, Math.Acos(cos), 2 * Math.PI * rng.NextDouble());
    }

    // T from dN/dT ∝ 1/T² on [lo, hi]
    private static double InverseSquare(CloudRandom rng, double lo, double hi) {
        double u = rng.NextDouble();
        return 1 / (1 / lo - u * (1 / lo - 1 / hi));
    }

    // the share of the segment a → b inside the chamber (a inside)
    private static double Clip(Vec3d a, Vec3d b) {
        double f = 1;
        void Plane(double from, double to, double limit) {
            if (to > limit && from <= limit) f = Math.Min(f, (limit - from) / (to - from));
        }
        Plane(a.Y, b.Y, CloudGeometry.HoodHeight);
        Plane(-a.Y, -b.Y, 0);
        Plane(a.X, b.X, CloudGeometry.PlateHalf);
        Plane(-a.X, -b.X, CloudGeometry.PlateHalf);
        Plane(a.Z, b.Z, CloudGeometry.PlateHalf);
        Plane(-a.Z, -b.Z, CloudGeometry.PlateHalf);
        return Math.Max(0, Math.Min(1, f));
    }

    // where the line p + s d is inside the chamber's box: s from t0 to t1
    public static bool Chord(Vec3d p, Vec3d d, out double t0, out double t1) {
        t0 = double.NegativeInfinity;
        t1 = double.PositiveInfinity;
        double h = CloudGeometry.PlateHalf;
        double[] origin = { p.X, p.Y, p.Z }, dir = { d.X, d.Y, d.Z };
        double[] lo = { -h, 0, -h }, hi = { h, CloudGeometry.HoodHeight, h };
        for (int i = 0; i < 3; i++) {
            if (Math.Abs(dir[i]) < 1e-15) {
                if (origin[i] < lo[i] || origin[i] > hi[i]) return false;
                continue;
            }
            double a = (lo[i] - origin[i]) / dir[i], b = (hi[i] - origin[i]) / dir[i];
            if (a > b) (a, b) = (b, a);
            t0 = Math.Max(t0, a);
            t1 = Math.Min(t1, b);
        }
        return t1 > t0;
    }

    private static double Sq(double x) => x * x;
}
