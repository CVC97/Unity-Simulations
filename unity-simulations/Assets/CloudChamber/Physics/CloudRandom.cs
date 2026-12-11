using System;


// A seeded random generator for the Nebelkammer (PCG32, O'Neill 2014; the Galton-Brett's GaltonRandom): the same seed
// gives the same tracks, in Unity and under dotnet test alike.
public sealed class CloudRandom {
    private ulong state;
    private readonly ulong increment;

    public CloudRandom(ulong seed, ulong stream = 54) {
        increment = (stream << 1) | 1UL;
        state = 0;
        NextUInt();
        state += seed;
        NextUInt();
    }

    public uint NextUInt() {
        ulong old = state;
        state = unchecked(old * 6364136223846793005UL + increment);
        uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
        int rotation = (int)(old >> 59);
        return (xorShifted >> rotation) | (xorShifted << ((-rotation) & 31));
    }

    // uniform in [0, 1) with 53 bits
    public double NextDouble() {
        ulong a = NextUInt() >> 5, b = NextUInt() >> 6;                         // 27 + 26 bits
        return (a * 67108864.0 + b) / 9007199254740992.0;
    }

    public double Uniform(double min, double max) => min + (max - min) * NextDouble();

    // standard normal (Box–Muller; the second value is dropped)
    public double Gaussian() {
        double u = 1.0 - NextDouble(), v = NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u)) * Math.Cos(2 * Math.PI * v);
    }

    // waiting time of a Poisson process with this rate (1/s)
    public double Exponential(double rate) => -Math.Log(1.0 - NextDouble()) / rate;

    // a Poisson count (small means by multiplication, large by the normal approximation)
    public int Poisson(double mean) {
        if (mean <= 0) return 0;
        if (mean > 40) return Math.Max(0, (int)Math.Round(mean + Math.Sqrt(mean) * Gaussian()));
        double limit = Math.Exp(-mean), p = NextDouble();
        int k = 0;
        while (p > limit) {
            p *= NextDouble();
            k++;
        }
        return k;
    }

    // a unit vector, isotropic
    public Vec3d Direction() {
        double cos = Uniform(-1, 1), sin = Math.Sqrt(1 - cos * cos), phi = 2 * Math.PI * NextDouble();
        return new Vec3d(sin * Math.Cos(phi), cos, sin * Math.Sin(phi));
    }

    // a unit vector, isotropic in the half-space of `axis`
    public Vec3d Hemisphere(Vec3d axis) {
        Vec3d d = Direction();
        return Vec3d.Dot(d, axis) < 0 ? -d : d;
    }
}


// Small vector helpers the shared Vec3d doesn't have.
public static class CloudVec {
    public static Vec3d Normalized(this Vec3d v) {
        double l = v.Length;
        return l > 0 ? v / l : Vec3d.UnitX;
    }

    // `v` turned about the unit axis `a` by `angle` (Rodrigues; right-handed)
    public static Vec3d Rotate(Vec3d v, Vec3d a, double angle) {
        double c = Math.Cos(angle), s = Math.Sin(angle);
        return v * c + Vec3d.Cross(a, v) * s + a * (Vec3d.Dot(a, v) * (1 - c));
    }

    // any unit vector perpendicular to the unit vector `d`
    public static Vec3d Perpendicular(Vec3d d) {
        Vec3d helper = Math.Abs(d.Y) < 0.9 ? Vec3d.UnitY : Vec3d.UnitX;
        return Vec3d.Cross(d, helper).Normalized();
    }

    // the unit vector `d` deflected by the polar angle `theta` at the azimuth `phi` about itself
    public static Vec3d Deflect(Vec3d d, double theta, double phi) {
        Vec3d u = Perpendicular(d), w = Vec3d.Cross(d, u);
        double s = Math.Sin(theta);
        return (d * Math.Cos(theta) + u * (s * Math.Cos(phi)) + w * (s * Math.Sin(phi))).Normalized();
    }
}
