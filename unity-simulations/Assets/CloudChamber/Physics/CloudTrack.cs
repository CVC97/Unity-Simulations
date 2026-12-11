using System;
using System.Collections.Generic;


// Where a track comes from (the rates and the labels).
public enum TrackOrigin { Source, Cosmic, Compton, Radon, Thoron, Delta, Recoil }


// One charged particle's path through the chamber: a polyline (physics frame, m) with the energy it leaves in the gas
// along each segment (MeV), and its secondaries (delta rays, an alpha's recoil nucleus) as child tracks. The droplets
// and the measurement are made from this. Times in s of the simulation; the particle crosses the chamber in
// nanoseconds, so a whole track (with its children) has one time.
public sealed class CloudTrack {
    public int Id;
    public ParticleKind Kind;
    public TrackOrigin Origin;
    public string Source = "";                                                  // "am241", "rn222", "po216", … ("" for none)
    public double Time;
    public double Energy;                                                       // kinetic at the start, MeV
    public readonly List<Vec3d> Points = new List<Vec3d>();
    public readonly List<double> Deposit = new List<double>();                  // per segment Points[i] → Points[i+1]
    public readonly List<CloudTrack> Children = new List<CloudTrack>();
    public CloudTrack Parent;
    public double Radiated;                                                     // MeV, bremsstrahlung (leaves)
    public double Escaped;                                                      // MeV, kinetic energy left on leaving the gas
    public bool Stopped;                                                        // came to rest in the gas (else hit plate, glass or left)
    public double FieldAtStart;                                                 // T, the vertical field where it starts (for the measurement)

    public int Charge => Particles.Charge(Kind);
    public double Mass => Particles.Mass(Kind);
    public bool IsAlpha => Kind == ParticleKind.Alpha;
    public bool IsElectron => Particles.IsElectron(Kind);
    public bool IsMuon => Particles.IsMuon(Kind);

    public void Start(Vec3d p) {
        Points.Clear();
        Deposit.Clear();
        Points.Add(p);
    }

    public void Add(Vec3d p, double deposit) {
        Points.Add(p);
        Deposit.Add(deposit);
    }

    public Vec3d End => Points[Points.Count - 1];

    // energy left in the gas by this track alone, and with its children
    public double Deposited() {
        double sum = 0;
        foreach (double d in Deposit) sum += d;
        return sum;
    }

    public double DepositedWithChildren() {
        double sum = Deposited();
        foreach (CloudTrack c in Children) sum += c.DepositedWithChildren();
        return sum;
    }

    // everything the track's initial energy went into: the gas, radiation, what it took out of the gas, its children's
    // initial energy (their own balance is theirs)
    public double Accounted() {
        double sum = Deposited() + Radiated + Escaped;
        foreach (CloudTrack c in Children) sum += c.Energy;
        return sum;
    }

    public double PathLength() {
        double sum = 0;
        for (int i = 1; i < Points.Count; i++) sum += (Points[i] - Points[i - 1]).Length;
        return sum;
    }

    // the length inside the sensitive layer (over the plate), from sub-steps of at most `step`
    public double VisibleLength(double step = 0.0005) {
        double sum = 0;
        for (int i = 1; i < Points.Count; i++) {
            Vec3d a = Points[i - 1], b = Points[i];
            double length = (b - a).Length;
            int n = Math.Max(1, (int)Math.Ceiling(length / step));
            for (int k = 0; k < n; k++) {
                Vec3d mid = a + (b - a) * ((k + 0.5) / n);
                if (CloudGeometry.InLayer(mid)) sum += length / n;
            }
        }
        return sum;
    }

    // all tracks of this one's family, itself first
    public IEnumerable<CloudTrack> Family() {
        yield return this;
        foreach (CloudTrack c in Children) foreach (CloudTrack t in c.Family()) yield return t;
    }
}
