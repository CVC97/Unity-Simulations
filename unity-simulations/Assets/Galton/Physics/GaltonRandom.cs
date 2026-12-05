using System;


// A seeded random generator for the Galton-Brett (PCG32, O'Neill 2014): the same seed gives the same run, in Unity and
// under dotnet test alike (UnityEngine.Random and System.Random give no such promise across platforms).
public sealed class GaltonRandom {
    private ulong state;
    private readonly ulong increment;

    public GaltonRandom(ulong seed, ulong stream = 54) {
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

    // true with probability p
    public bool Bernoulli(double p) => NextDouble() < p;

    // standard normal (Box–Muller; the second value is dropped, simplicity before speed)
    public double Gaussian() {
        double u = 1.0 - NextDouble(), v = NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u)) * Math.Cos(2 * Math.PI * v);
    }
}


// A plain 2D vector in the board's plane (metres; x to the right, y up, the origin on the board's axle).
public struct Vec2d {
    public double X, Y;

    public Vec2d(double x, double y) { X = x; Y = y; }

    public static Vec2d operator +(Vec2d a, Vec2d b) => new Vec2d(a.X + b.X, a.Y + b.Y);
    public static Vec2d operator -(Vec2d a, Vec2d b) => new Vec2d(a.X - b.X, a.Y - b.Y);
    public static Vec2d operator -(Vec2d a) => new Vec2d(-a.X, -a.Y);
    public static Vec2d operator *(double s, Vec2d a) => new Vec2d(s * a.X, s * a.Y);
    public static Vec2d operator *(Vec2d a, double s) => new Vec2d(s * a.X, s * a.Y);
    public static Vec2d operator /(Vec2d a, double s) => new Vec2d(a.X / s, a.Y / s);

    public double Dot(Vec2d b) => X * b.X + Y * b.Y;
    public double Length => Math.Sqrt(X * X + Y * Y);
    public double LengthSquared => X * X + Y * Y;
    public static Vec2d Lerp(Vec2d a, Vec2d b, double t) => a + t * (b - a);

    public override string ToString() => $"({X * 1000:0.###}, {Y * 1000:0.###}) mm";
}
