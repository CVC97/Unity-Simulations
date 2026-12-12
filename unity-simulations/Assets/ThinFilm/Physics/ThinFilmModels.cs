using System;
using System.Collections.Generic;


// A seeded random generator (PCG32, O'Neill 2014; the Nebelkammer's CloudRandom): the same seed gives the same film,
// in Unity and under dotnet test alike.
public sealed class ThinFilmRandom {
    private ulong state;
    private readonly ulong increment;

    public ThinFilmRandom(ulong seed, ulong stream = 54) {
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

    public double NextDouble() {
        ulong a = NextUInt() >> 5, b = NextUInt() >> 6;
        return (a * 67108864.0 + b) / 9007199254740992.0;
    }

    public double Exponential() => -Math.Log(1.0 - NextDouble());
}


// The soap film's thickness (thin_films_plan.md §3, a model, stated on the page). A vertical film in a ring of radius
// Radius; y is the depth below the film's top (m), t the film's age (s).
//     h(y, t) = min(h₀, h₀ ((y + y₀) / (v t))²)
// a self-similar profile: a band of one thickness h lies at y = v t √(h/h₀) − y₀, so it sinks at a steady speed and the
// bands' spacing grows with time; thicker lower down, the bands crowd towards the bottom, as on photographs. Where h
// falls below BlackJump the film jumps to the common black film (BlackNm): a dark cap at the top with a sharp lower
// edge that grows downwards. At the wire the Plateau border (a few µm, RimWidth wide).
// The plan's √(K y / t) (Mysels, rigid surfaces) can't give a black cap with coloured bands below it: the black edge
// and the 1 µm band lie a factor (1000/60)² = 280 apart in depth. The squared profile puts them a factor 4 apart.
// The pace (v, y₀) is tuned: the first colours at the top after ≈ 20 s, the black film after ≈ 1½ min (washing-up
// liquid with glycerol). No swirls (marginal regeneration would need a model of the surfactant; stated).
public static class Drainage {
    public const double Radius = 0.04;                                          // m, the ring's inner radius (Ø 8 cm)
    public const double H0 = 5000;                                              // nm after dipping
    public const double Speed = 2.3e-3;                                         // v, m/s
    public const double Offset = 0.025;                                         // y₀, m
    public const double BlackJump = 60, BlackNm = 30;                           // nm
    public const double RimWidth = 0.003, RimNm = 4000;                         // the Plateau border

    // the thickness at depth y below the top at age t (without the rim)
    public static double Thickness(double y, double t) {
        if (t <= 0) return H0;
        double u = (Math.Max(0, y) + Offset) / (Speed * t);
        double h = Math.Min(H0, H0 * u * u);
        return h < BlackJump ? BlackNm : h;
    }

    // at a point of the film (x right, y up from the ring's centre, m): with the Plateau border at the wire
    public static double ThicknessAt(double x, double y, double t) {
        double h = Thickness(Radius - y, t);
        double r = Math.Sqrt(x * x + y * y);
        double edge = Math.Max(0, 1 - (Radius - r) / RimWidth);
        return h + RimNm * edge * edge;
    }

    // the depth of the black film's lower edge (m below the top; 0 while there is none)
    public static double BlackDepth(double t) {
        if (t <= 0) return 0;
        double y = Speed * t * Math.Sqrt(BlackJump / H0) - Offset;
        return Math.Max(0, y);
    }

    // the depth where a band of thickness h lies (may be negative: above the top, not yet there)
    public static double BandDepth(double h, double t) => Speed * t * Math.Sqrt(h / H0) - Offset;

    // the share of the film's disc that is black (the cap above BlackDepth)
    public static double BlackFraction(double t) {
        double depth = Math.Min(2 * Radius, BlackDepth(t));
        if (depth <= 0) return 0;
        // a circular segment of height `depth` in a circle of radius R
        double R = Radius, a = Math.Acos(Math.Max(-1, Math.Min(1, (R - depth) / R)));
        double area = R * R * (a - Math.Sin(a) * Math.Cos(a));
        return area / (Math.PI * R * R);
    }
}


// When and how the film bursts (thin_films_plan.md §3). The moment is a model: once there is black film, a hazard rate
// grows with its share, Rate · BlackFraction, so a film lives ≈ 1½–3 min (seeded). How it bursts is physics: the
// hole's edge runs at Taylor and Culick's speed v = √(2σ/(ρh)) through the local thickness, from the point of rupture
// (in the black cap, or at the needle). The front's arrival times on a Grid² grid over the ring by fast marching
// (first-order upwind, Sethian 1996).
public sealed class Burst {
    public const double Tension = 0.025;                                        // σ, N/m
    public const double Density = 1000;                                         // ρ of the film, kg/m³
    public const double Rate = 0.25;                                            // 1/s per share of black film
    public const int Grid = 256;

    // the Taylor–Culick speed (m/s) through a film of thickness h (nm)
    public static double Speed(double nm) => Math.Sqrt(2 * Tension / (Density * Math.Max(1, nm) * 1e-9));

    private readonly ThinFilmRandom rng;
    private double need, gathered;                                              // the hazard to gather before the burst

    public Burst(ulong seed) {
        rng = new ThinFilmRandom(seed, 7);
        Reset();
    }

    public void Reset() {
        need = rng.Exponential();
        gathered = 0;
    }

    // advance the film by dt at age t (before the step); true if it bursts in this step
    public bool Step(double t, double dt) {
        gathered += Rate * Drainage.BlackFraction(t + dt) * dt;
        return gathered >= need;
    }

    // a random point in the black cap (x, y from the ring's centre, m)
    public (double x, double y) PointInBlack(double t) {
        double depth = Math.Max(0.001, Drainage.BlackDepth(t));
        for (int tries = 0; tries < 100; tries++) {
            double x = (2 * rng.NextDouble() - 1) * Drainage.Radius;
            double y = Drainage.Radius - depth * rng.NextDouble();
            if (x * x + y * y < Sq(Drainage.Radius - Drainage.RimWidth)) return (x, y);
        }
        return (0, Drainage.Radius - depth / 2);
    }

    private static double Sq(double v) => v * v;

    // the arrival times (s) of the hole's edge on the grid (row 0 at the bottom, x and y from −R to R); +∞ outside the
    // film and on the wire. `thickness(x, y)` in nm.
    public static double[] ArrivalTimes(double x0, double y0, Func<double, double, double> thickness) {
        const int n = Grid;
        double R = Drainage.Radius, cell = 2 * R / (n - 1);
        var time = new double[n * n];
        var speed = new double[n * n];
        var state = new byte[n * n];                                            // 0 far, 1 trial, 2 known
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) {
            double x = -R + i * cell, y = -R + j * cell;
            int k = j * n + i;
            time[k] = double.PositiveInfinity;
            speed[k] = x * x + y * y < R * R ? Speed(thickness(x, y)) : 0;
        }
        var heap = new MinHeap(n * n);
        // seed: the cells round the point, with their exact times
        int ci = (int)Math.Round((x0 + R) / cell), cj = (int)Math.Round((y0 + R) / cell);
        for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++) {
            int i = ci + di, j = cj + dj;
            if (i < 0 || j < 0 || i >= n || j >= n) continue;
            int k = j * n + i;
            if (speed[k] <= 0) continue;
            double x = -R + i * cell, y = -R + j * cell;
            time[k] = Math.Sqrt(Sq(x - x0) + Sq(y - y0)) / speed[k];
            state[k] = 1;
            heap.Push(k, time[k]);
        }
        while (heap.Count > 0) {
            int k = heap.Pop();
            if (state[k] == 2) continue;
            state[k] = 2;
            int i = k % n, j = k / n;
            for (int q = 0; q < 4; q++) {
                int a = i + (q == 0 ? 1 : q == 1 ? -1 : 0), b = j + (q == 2 ? 1 : q == 3 ? -1 : 0);
                if (a < 0 || b < 0 || a >= n || b >= n) continue;
                int m = b * n + a;
                if (state[m] == 2 || speed[m] <= 0) continue;
                double t = Update(time, n, a, b, cell / speed[m]);
                if (t < time[m]) {
                    time[m] = t;
                    state[m] = 1;
                    heap.Push(m, t);
                }
            }
        }
        return time;
    }

    // the upwind update of a cell from its known neighbours: (T − Tx)² + (T − Ty)² = f² with f = cell / speed
    private static double Update(double[] time, int n, int i, int j, double f) {
        double tx = Math.Min(i > 0 ? time[j * n + i - 1] : double.PositiveInfinity, i < n - 1 ? time[j * n + i + 1] : double.PositiveInfinity);
        double ty = Math.Min(j > 0 ? time[(j - 1) * n + i] : double.PositiveInfinity, j < n - 1 ? time[(j + 1) * n + i] : double.PositiveInfinity);
        double a = Math.Min(tx, ty), b = Math.Max(tx, ty);
        if (double.IsInfinity(b) || b - a >= f) return a + f;
        double s = a + b, disc = s * s - 2 * (a * a + b * b - f * f);
        return 0.5 * (s + Math.Sqrt(Math.Max(0, disc)));
    }

    private sealed class MinHeap {
        private readonly int[] item;
        private readonly double[] key;
        public int Count { get; private set; }

        public MinHeap(int capacity) {
            item = new int[capacity * 4 + 16];
            key = new double[capacity * 4 + 16];
        }

        public void Push(int value, double k) {
            if (Count == item.Length) return;
            int c = Count++;
            item[c] = value; key[c] = k;
            while (c > 0) {
                int p = (c - 1) / 2;
                if (key[p] <= key[c]) break;
                (item[p], item[c]) = (item[c], item[p]);
                (key[p], key[c]) = (key[c], key[p]);
                c = p;
            }
        }

        public int Pop() {
            int top = item[0];
            Count--;
            item[0] = item[Count]; key[0] = key[Count];
            int c = 0;
            while (true) {
                int l = 2 * c + 1, r = l + 1, s = c;
                if (l < Count && key[l] < key[s]) s = l;
                if (r < Count && key[r] < key[s]) s = r;
                if (s == c) break;
                (item[s], item[c]) = (item[c], item[s]);
                (key[s], key[c]) = (key[c], key[s]);
                c = s;
            }
            return top;
        }
    }
}


// The Newton glass ("Newtonsches Farbenglas", thin_films_plan.md §3): a flat plate on a plate with a slightly convex
// face (radius R), pressed together by three screws at 120°, each through a spring. The gap, before contact,
// d(ρ) = d_min + ρ²/(2R) about the point of closest approach. With the screws loose a dust grain keeps the plates
// d_dust apart (a model, stated); it gives way as the force grows to SeatForce, then the glasses touch and Hertz's
// contact takes the rest: the contact radius a = (3FR / 4E*)^⅓, the approach a²/R, outside the contact Hertz's gap.
// The plate tilts until the contact lies under the resultant of the springs' forces (and its own weight, in the
// middle): unequal screws move the centre.
public sealed class NewtonGlass {
    public const double CurvatureRadius = 20.0;                                 // m (with 5 m the rings stayed in the middle 8 mm)
    public const double YoungModulus = 72e9, Poisson = 0.22;                    // glass
    public const double Pitch = 0.35e-3;                                        // m per turn (M2)
    public const double SpringRate = 11000;                                     // N/m per screw: 1 turn ≈ 3.9 N
    public const double ScrewRadius = 0.033;                                    // m from the centre (on the frame, outside the glass)
    public const double Weight = 0.4;                                           // N in the middle (the plate, the frame's preload)
    public const double DustNm = 500;                                           // the gap with the screws loose
    public const double SeatForce = 1.0;                                        // N to press the dust grain flat
    public const double GlassRadius = 0.03;                                     // m, the plates' radius

    public static double EffectiveModulus => YoungModulus / (2 * (1 - Poisson * Poisson));

    public readonly double[] Turns = new double[3];                             // 0 … 1 per screw (A, B, C)

    // the screws' angles: A at the top, B and C 120° on (x right, y up)
    public static (double x, double y) ScrewPosition(int i) {
        double a = Math.PI / 2 + i * 2 * Math.PI / 3;
        return (ScrewRadius * Math.Cos(a), ScrewRadius * Math.Sin(a));
    }

    public double ScrewForce(int i) => SpringRate * Pitch * Math.Max(0, Math.Min(1, Turns[i]));
    public double Force => ScrewForce(0) + ScrewForce(1) + ScrewForce(2);
    // the screws press the dust grain flat (the gap shrinks in proportion); beyond SeatForce the glasses touch and carry
    // the rest of the screws' force and the plate's weight
    public bool InContact => Force > SeatForce;
    public double ContactForce => InContact ? Force - SeatForce + Weight : 0;

    // the gap at the point of closest approach (nm; 0 in contact)
    public double CentreGap => InContact ? 0 : DustNm * (1 - Force / SeatForce);

    // where the plates touch (or come closest), m from the centre
    public (double x, double y) Contact {
        get {
            double fx = 0, fy = 0, total = Weight;
            for (int i = 0; i < 3; i++) {
                (double x, double y) = ScrewPosition(i);
                double f = ScrewForce(i);
                fx += f * x; fy += f * y; total += f;
            }
            return (fx / total, fy / total);
        }
    }

    // the tilt of the upper plate against the lower (rad): the contact moves by R α
    public double Tilt {
        get { (double x, double y) = Contact; return Math.Sqrt(x * x + y * y) / CurvatureRadius; }
    }

    // Hertz: the contact radius (m) and the approach (m)
    public double ContactRadius => ContactForce > 0 ? Math.Pow(3 * ContactForce * CurvatureRadius / (4 * EffectiveModulus), 1.0 / 3) : 0;
    public double Approach { get { double a = ContactRadius; return a * a / CurvatureRadius; } }

    // the gap (nm) at a distance ρ (m) from the contact
    public double GapAtRadius(double rho) {
        double R = CurvatureRadius;
        if (!InContact) return CentreGap + rho * rho / (2 * R) * 1e9;
        double a = ContactRadius;
        if (a <= 0) return rho * rho / (2 * R) * 1e9;
        if (rho <= a) return 0;
        return HertzGap(rho, a, R) * 1e9;
    }

    // Hertz's gap outside the contact of a sphere (radius R) on a flat (both elastic), m:
    //     h(r) = (a² / πR) [ √(r²/a² − 1) − (2 − r²/a²) arccos(a/r) ]
    public static double HertzGap(double r, double a, double R) {
        double q = r / a;
        return a * a / (Math.PI * R) * (Math.Sqrt(Math.Max(0, q * q - 1)) - (2 - q * q) * Math.Acos(Math.Min(1, 1 / q)));
    }

    // the gap at a point of the glass (x right, y up from the frame's centre, m)
    public double GapAt(double x, double y) {
        (double cx, double cy) = Contact;
        return GapAtRadius(Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)));
    }

    // the radius of the m-th dark ring in reflection at normal incidence, thin-gap limit (√(m λ R / n), m from 1),
    // for a gap of index n with the plates just touching
    public static double DarkRingRadius(int m, double nm, double n = 1) => Math.Sqrt(m * nm * 1e-9 * CurvatureRadius / n);
}


// Two microscope slides touching along one short edge, a spacer (a hair or a strip of paper) at the other
// (thin_films_plan.md §3): d(x) = D x / L, x from the touching edge.
public static class Wedge {
    public const double SlideLength = 0.076, SlideWidth = 0.026;                // m
    public const double SpacerAt = 0.070;                                       // L: the spacer's centre from the touching edge

    public static double GapAt(double x, double spacerUm) => Math.Max(0, x) * spacerUm * 1000 / SpacerAt;   // nm

    // the fringe spacing (m) in light of λ (nm) for a gap of index n
    public static double Spacing(double nm, double spacerUm, double n = 1) => nm * 1e-9 * SpacerAt / (2 * n * spacerUm * 1e-6);
}
