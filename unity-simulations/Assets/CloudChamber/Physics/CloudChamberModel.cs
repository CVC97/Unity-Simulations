using System;
using System.Collections.Generic;


// What the chamber is set to (the page's Versuch panel).
public sealed class CloudSettings {
    public string Source = "none";                                              // "none" | "am241" | "ra226" | "sr90" | "thoron"
    public bool SourceIn = false;                                               // the holder's rod pushed in (am241, ra226, sr90)
    public string Absorber = "none";                                            // "none" | "paper" | "aluminium"
    public double Field = 0;                                                    // T at the source, signed (+ = up); 0 = no magnet
    public bool Background = true;                                              // cosmic rays, gamma rays, radon

    public CloudSettings Clone() => (CloudSettings)MemberwiseClone();
}


// The Nebelkammer's physics in time (cloud_chamber_plan.md §3): every source of tracks is a Poisson process with its
// own random stream, so the tracks depend only on the seed and the settings over time, not on how the time is cut into
// frames. Advance(dt) runs the events in time order and leaves the new tracks (primaries, their children attached) in
// NewTracks. Rates are counted over the last minute of simulated time.
public sealed class CloudChamberModel {
    public readonly CloudMedium Gas = CloudMedium.Gas();
    public readonly CloudMedium Paper = CloudMedium.Paper();
    public readonly CloudMedium Aluminium = CloudMedium.Aluminium();
    public readonly CloudTransport Transport;
    public readonly MuonSpectrum Muons = new MuonSpectrum();
    public readonly List<CloudTrack> NewTracks = new List<CloudTrack>();

    public const double PaperThickness = 0.0001, AluminiumThickness = 0.001;    // m
    public const double MuonMargin = 0.1;                                       // m around the plate: steep tracks entering the hood's sides
    public const double VisibleMinimum = 0.001;                                 // m: a track counts if this much of it is in the layer

    public double Time { get; private set; }
    public CloudSettings Settings { get; private set; } = new CloudSettings();
    public CloudField Field => Transport.Field;

    // tracks per category over the last minute, and in total since the start
    public enum Category { Alpha, Electron, Muon }
    private readonly Queue<(double time, Category category)> recent = new Queue<(double, Category)>();
    private readonly int[] recentCounts = new int[3];
    public readonly Dictionary<string, int> Counts = new Dictionary<string, int>();     // by origin/source, all generated (tests)
    public readonly int[] VisibleTotals = new int[3];

    private readonly List<Process> processes = new List<Process>();
    private readonly List<CloudTrack> pending = new List<CloudTrack>();         // tracks of a later time (Po-216 after Rn-220)
    private readonly BetaSpectrum sr90 = new BetaSpectrum(0.546, 39, true), y90 = new BetaSpectrum(2.280, 40, true);
    private readonly BetaSpectrum pb214 = new BetaSpectrum(0.70, 83, false), bi214High = new BetaSpectrum(3.27, 84, false), bi214Low = new BetaSpectrum(1.51, 84, false);
    private int nextId = 1;

    private sealed class Process {
        public string Name;
        public CloudRandom Rng;
        public Func<double> Rate;
        public Action<double, CloudRandom> Fire;
        public double Next = double.PositiveInfinity, LastRate = -1;
    }


    public CloudChamberModel(ulong seed, CloudSettings settings = null, TransportOptions options = null) {
        Transport = new CloudTransport(Gas, options);
        Add("muon", seed, 1, () => Settings.Background ? MuonRate : 0, FireMuon);
        Add("cosmicElectron", seed, 2, () => Settings.Background ? MuonRate * CloudRates.CosmicElectronShare : 0, FireCosmicElectron);
        Add("compton", seed, 3, () => Settings.Background ? CloudRates.ComptonPerSecond : 0, FireCompton);
        Add("radonGas", seed, 4, () => Settings.Background ? CloudRates.RadonBqPerM3 * HoodVolume : 0, FireRadonGas);
        Add("radonPlate", seed, 5, () => Settings.Background ? 2 * CloudRates.RadonBqPerM3 * HoodVolume * CloudRates.RadonDaughtersOnPlate : 0, FireRadonPlate);
        Add("source", seed, 6, SourceRate, FireSource);
        Add("thoron", seed, 7, () => Settings.Source == "thoron" ? CloudRates.Thoron : 0, FireThoron);
        Configure(settings ?? new CloudSettings());
    }

    private void Add(string name, ulong seed, ulong stream, Func<double> rate, Action<double, CloudRandom> fire) =>
        processes.Add(new Process { Name = name, Rng = new CloudRandom(seed, stream), Rate = rate, Fire = fire });

    public static double HoodVolume => 4 * CloudGeometry.PlateHalf * CloudGeometry.PlateHalf * CloudGeometry.HoodHeight;   // m³
    public static double MuonArea => Math.Pow(2 * (CloudGeometry.PlateHalf + MuonMargin) * 100, 2);                         // cm²
    public static double MuonRate => CloudRates.MuonFluxPerCm2Minute / 60.0 * MuonArea;

    // the settings now (a changed rate starts its process anew from now)
    public void Configure(CloudSettings settings) {
        Settings = settings.Clone();
        Transport.Field = Settings.Field == 0 ? CloudField.None : CloudField.Magnet(Settings.Field);
        Reschedule();
    }

    private void Reschedule() {
        foreach (Process p in processes) {
            double rate = p.Rate();
            if (rate == p.LastRate) continue;
            p.LastRate = rate;
            p.Next = rate > 0 ? Time + p.Rng.Exponential(rate) : double.PositiveInfinity;
        }
    }

    // a fresh chamber: no pending tracks, the counts from zero (the time runs on)
    public void ClearCounts() {
        recent.Clear();
        Array.Clear(recentCounts, 0, 3);
        Array.Clear(VisibleTotals, 0, 3);
        Counts.Clear();
        pending.Clear();
    }

    // runs `dt` of simulated time, at most `maxTracks` primaries (then it stops early); returns the time done
    public double Advance(double dt, int maxTracks = int.MaxValue) {
        NewTracks.Clear();
        double start = Time, end = Time + dt;
        while (true) {
            Process first = null;
            double when = end;
            foreach (Process p in processes) {
                if (p.Next < when) { when = p.Next; first = p; }
            }
            int pendingIndex = -1;
            for (int i = 0; i < pending.Count; i++) {
                if (pending[i].Time < when) { when = pending[i].Time; pendingIndex = i; first = null; }
            }
            if (first == null && pendingIndex < 0) break;
            if (NewTracks.Count >= maxTracks) { end = when; break; }
            Time = when;
            if (pendingIndex >= 0) {
                CloudTrack t = pending[pendingIndex];
                pending.RemoveAt(pendingIndex);
                Emit(t);
            } else {
                first.Fire(when, first.Rng);
                first.Next = when + first.Rng.Exponential(first.LastRate);
            }
        }
        Time = end;
        Expire();
        return end - start;
    }

    private void Expire() {
        while (recent.Count > 0 && recent.Peek().time < Time - 60) {
            recentCounts[(int)recent.Dequeue().category]--;
        }
    }

    // tracks per minute of the category over the last minute (less while the chamber has run shorter)
    public int PerMinute(Category c) => recentCounts[(int)c];

    // a new primary track: ids, the counts, into NewTracks
    private void Emit(CloudTrack track) {
        if (track == null) return;
        foreach (CloudTrack t in track.Family()) t.Id = nextId++;
        string key = track.Source != "" ? track.Source : track.Origin.ToString();
        Counts[key] = Counts.TryGetValue(key, out int n) ? n + 1 : 1;
        double visible = track.VisibleLength();
        if (visible >= VisibleMinimum) {
            Category c = track.IsAlpha ? Category.Alpha : track.IsMuon ? Category.Muon : Category.Electron;
            recent.Enqueue((track.Time, c));
            recentCounts[(int)c]++;
            VisibleTotals[(int)c]++;
        }
        NewTracks.Add(track);
    }


    // ---- the processes ----

    private void FireMuon(double time, CloudRandom rng) {
        Vec3d through = CrossingPoint(rng), dir = CosmicDirection(rng);
        ParticleKind kind = rng.NextDouble() < CloudRates.MuonPlusShare ? ParticleKind.AntiMuon : ParticleKind.Muon;
        double p = Muons.Sample(rng);
        CloudTrack t = Transport.Muon(rng, kind, through, dir, p, time);
        if (t != null) Emit(t);
    }

    private void FireCosmicElectron(double time, CloudRandom rng) {
        Vec3d through = CrossingPoint(rng), dir = CosmicDirection(rng);
        // E⁻⁰·⁷ from 10 to 100 MeV, steeper above (PDG: 30, 6, 0.2 m⁻² s⁻¹ sr⁻¹ above 10, 100, 1000 MeV)
        double u = rng.NextDouble(), energy;
        if (u < 0.8) energy = 10 * Math.Pow(1 - u / 0.8 * (1 - Math.Pow(10, -0.699)), -1 / 0.699);
        else energy = 100 * Math.Pow(1 - (u - 0.8) / 0.2 * (1 - Math.Pow(10, -1.477)), -1 / 1.477);
        if (!CloudTransport.Chord(through, dir, out double t0, out _)) return;
        ParticleKind kind = rng.NextDouble() < CloudRates.PositronShare ? ParticleKind.Positron : ParticleKind.Electron;
        Emit(Transport.Electron(rng, kind, through + dir * (t0 + 1e-9), dir, energy, time, TrackOrigin.Cosmic, ""));
    }

    private void FireCompton(double time, CloudRandom rng) {
        double h = CloudGeometry.PlateHalf;
        var at = new Vec3d(rng.Uniform(-h, h), rng.Uniform(0, CloudGeometry.LayerThickness), rng.Uniform(-h, h));
        (double energy, Vec3d dir) = Compton.Electron(rng);
        if (energy < 0.002) return;
        Emit(Transport.Electron(rng, ParticleKind.Electron, at, dir, energy, time, TrackOrigin.Compton, ""));
    }

    private void FireRadonGas(double time, CloudRandom rng) {
        double h = CloudGeometry.PlateHalf;
        var at = new Vec3d(rng.Uniform(-h, h), rng.Uniform(0, CloudGeometry.HoodHeight), rng.Uniform(-h, h));
        if (at.Y > CloudGeometry.LayerThickness + 1.05 * Gas.AlphaRange(5.49)) return;    // can't reach the layer
        Emit(Transport.Alpha(rng, at, rng.Direction(), 5.490, time, TrackOrigin.Radon, "rn222"));
    }

    private void FireRadonPlate(double time, CloudRandom rng) {
        double h = CloudGeometry.PlateHalf;
        var at = new Vec3d(rng.Uniform(-h, h), 1e-6, rng.Uniform(-h, h));
        bool po214 = rng.NextDouble() < 0.5;
        Emit(Transport.Alpha(rng, at, rng.Hemisphere(Vec3d.UnitY), po214 ? 7.687 : 6.002, time, TrackOrigin.Radon, po214 ? "po214" : "po218"));
    }

    private double SourceRate() {
        if (!Settings.SourceIn) return 0;
        switch (Settings.Source) {
            case "am241": return CloudRates.Am241;
            case "ra226": return 6 * CloudRates.Ra226;                          // four alphas and two betas per chain
            case "sr90": return 2 * CloudRates.Sr90;                            // Sr-90 and Y-90
            default: return 0;
        }
    }

    private void FireSource(double time, CloudRandom rng) {
        Vec3d dir = rng.Hemisphere(CloudGeometry.SourceAxis);
        // a point of the active spot (a disc facing along the axis)
        double r = CloudGeometry.SourceRadius * Math.Sqrt(rng.NextDouble()), phi = 2 * Math.PI * rng.NextDouble();
        Vec3d at = CloudGeometry.SourcePosition + new Vec3d(0, r * Math.Cos(phi) * 0.6, r * Math.Sin(phi));
        CloudMedium absorber = Settings.Absorber == "paper" ? Paper : Settings.Absorber == "aluminium" ? Aluminium : null;
        double thickness = Settings.Absorber == "paper" ? PaperThickness : Settings.Absorber == "aluminium" ? AluminiumThickness : 0;
        double horizontal = Math.Max(0.05, Math.Sqrt(dir.X * dir.X + dir.Z * dir.Z));
        double absorberAt = absorber != null ? CloudGeometry.AbsorberRadius / horizontal : 0;

        CloudTrack Alpha(double e, string name) => Transport.Alpha(rng, at, dir, e, time, TrackOrigin.Source, name, absorber, absorberAt, thickness);
        CloudTrack Beta(BetaSpectrum s, string name) =>
            Transport.Electron(rng, ParticleKind.Electron, at, dir, s.Sample(rng), time, TrackOrigin.Source, name, 0, absorber, absorberAt, thickness);

        switch (Settings.Source) {
            case "am241":
                Emit(Alpha(rng.NextDouble() < 0.866 ? 5.486 : 5.443, "am241"));
                break;
            case "ra226":
                switch ((int)(rng.NextDouble() * 6)) {
                    case 0: Emit(Alpha(rng.NextDouble() < 0.944 ? 4.784 : 4.601, "ra226")); break;
                    case 1: Emit(Alpha(5.490, "rn222")); break;
                    case 2: Emit(Alpha(6.002, "po218")); break;
                    case 3: Emit(Alpha(7.687, "po214")); break;
                    case 4: Emit(Beta(pb214, "pb214")); break;
                    default: Emit(Beta(rng.NextDouble() < 0.3 ? bi214High : bi214Low, "bi214")); break;
                }
                break;
            case "sr90":
                Emit(rng.NextDouble() < 0.5 ? Beta(sr90, "sr90") : Beta(y90, "y90"));
                break;
        }
    }

    // a thoron atom from the mantle decays where the gas has carried it (its age at the decay exponential, a random walk
    // along the plate and a short one upwards, folded back at the plate and the glass); its daughter Po-216 decays a
    // fraction of a second later at the same point: the V
    private void FireThoron(double time, CloudRandom rng) {
        double age = rng.Exponential(Math.Log(2) / CloudRates.Rn220HalfLife);
        double along = Math.Sqrt(2 * CloudRates.ThoronSpreadAlong * age) * 0.01, up = Math.Sqrt(2 * CloudRates.ThoronSpreadUp * age) * 0.01;
        Vec3d m = CloudGeometry.MantlePosition;
        double h = CloudGeometry.PlateHalf;
        var at = new Vec3d(Fold(m.X + along * rng.Gaussian(), -h, h), Fold(m.Y + up * rng.Gaussian(), 0, CloudGeometry.HoodHeight),
                           Fold(m.Z + along * rng.Gaussian(), -h, h));
        Emit(Transport.Alpha(rng, at, rng.Direction(), 6.288, time, TrackOrigin.Thoron, "rn220"));
        double delay = rng.Exponential(Math.Log(2) / CloudRates.Po216HalfLife);
        CloudTrack daughter = Transport.Alpha(rng, at, rng.Direction(), 6.778, time + delay, TrackOrigin.Thoron, "po216");
        pending.Add(daughter);
    }

    private static double Fold(double v, double lo, double hi) {
        double span = hi - lo;
        double u = (v - lo) % (2 * span);
        if (u < 0) u += 2 * span;
        return lo + (u <= span ? u : 2 * span - u);
    }

    // where a cosmic ray crosses the middle of the layer: uniform over the plate and a margin round it
    private static Vec3d CrossingPoint(CloudRandom rng) {
        double h = CloudGeometry.PlateHalf + MuonMargin;
        return new Vec3d(rng.Uniform(-h, h), CloudGeometry.LayerThickness / 2, rng.Uniform(-h, h));
    }

    // downwards, the intensity ∝ cos² θ, so through a horizontal surface ∝ cos³ θ: cos θ = U^¼
    public static Vec3d CosmicDirection(CloudRandom rng) {
        double cos = Math.Pow(rng.NextDouble(), 0.25), sin = Math.Sqrt(1 - cos * cos), phi = 2 * Math.PI * rng.NextDouble();
        return new Vec3d(sin * Math.Cos(phi), -cos, sin * Math.Sin(phi));
    }
}
