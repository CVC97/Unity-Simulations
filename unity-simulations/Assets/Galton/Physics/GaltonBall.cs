using System;
using System.Collections.Generic;


// One piece of a ball's drawn motion, in board coordinates, over the times [T0, T1] (s of simulated time).
public struct GaltonSegment {
    public enum Kind { Flight, Roll, Rest, Drop }

    public Kind Type;
    public double T0, T1;
    public Vec2d P0, P1;                                                        // Drop: from P0 to P1
    public Vec2d V0;                                                            // Flight: the start velocity; Drop: V0.Y the start's vertical speed
    public Vec2d Gravity;                                                       // Flight and Drop
    public Vec2d Centre;                                                        // Roll: about the pin's centre …
    public double Radius, A0, A1;                                               // … on the contact radius, angle from the vertical (+: right)

    public Vec2d At(double t) {
        double u = t - T0;
        switch (Type) {
            case Kind.Flight:
                return P0 + u * V0 + 0.5 * u * u * Gravity;
            case Kind.Roll: {
                double s = T1 > T0 ? Math.Max(0, Math.Min(1, u / (T1 - T0))) : 1;
                double a = A0 + s * (A1 - A0);
                return Centre + new Vec2d(Radius * Math.Sin(a), Radius * Math.Cos(a));
            }
            case Kind.Drop: {
                // falling straight down under gravity, drifting across to the slot meanwhile (smoothly)
                double s = T1 > T0 ? Math.Max(0, Math.Min(1, u / (T1 - T0))) : 1;
                double y = P0.Y + V0.Y * u + 0.5 * Gravity.Y * u * u;
                if (s >= 1) y = P1.Y;
                double smooth = s * s * (3 - 2 * s);
                return new Vec2d(P0.X + smooth * (P1.X - P0.X), y);
            }
            default:
                return P0;
        }
    }

    public Vec2d VelocityAt(double t) {
        double u = t - T0;
        switch (Type) {
            case Kind.Flight: return V0 + u * Gravity;
            case Kind.Drop: return new Vec2d(0, V0.Y + Gravity.Y * u);
            default: return new Vec2d(0, 0);
        }
    }

    public Vec2d End => At(T1);

    public static GaltonSegment Rest(Vec2d p, double t0, double t1) =>
        new GaltonSegment { Type = Kind.Rest, P0 = p, P1 = p, T0 = t0, T1 = t1 };
}


// A ball: where it is at any time, what it decided at each pin, where it ends. Bernoulli balls carry their whole path
// from the release (GaltonPaths.Plan); a ball of the collision model is free (Position, Velocity integrated by the
// machine) until it enters a bin. In the bin both get the same drop onto their place in the pile.
public sealed class GaltonBall {
    public enum Phase { Path, Free, Bin, Landed, Gone }

    public int Id;
    public Phase State;
    public bool Red;                                                            // the ball whose path is followed
    public int Bin = -1;                                                        // known at the release (Bernoulli) or at the bin's mouth
    public uint Decisions;                                                      // bit r: right at row r (Bernoulli)
    public int Rows;
    public double ReleaseTime, MouthTime = double.PositiveInfinity, LandTime = double.PositiveInfinity;
    public double[] PinTimes;                                                   // Bernoulli: arrival at the pin of each row
    public int[] PinColumns;                                                    // … and that pin's index in its row
    public readonly List<GaltonSegment> Segments = new List<GaltonSegment>();
    public int Layer = -1, Slot = -1;                                           // its place in the pile
    public Vec2d Position, Velocity;                                            // the collision model's state while free
    public double Spin;                                                         // … its rotation, rad/s counter-clockwise as seen
    public double FreeTime;                                                     // s spent free (a guard against a ball balanced on a pin)
    public int Sample;                                                          // Stichprobe: the sample it belongs to

    public int RightCount {
        get {
            int c = 0;
            for (int r = 0; r < Rows; r++) if ((Decisions >> r & 1) != 0) c++;
            return c;
        }
    }

    public string PathText {
        get {
            var chars = new char[Rows];
            for (int r = 0; r < Rows; r++) chars[r] = (Decisions >> r & 1) != 0 ? 'R' : 'L';
            return new string(chars);
        }
    }

    public Vec2d PositionAt(double t) {
        if (State == Phase.Free) return Position;
        int n = Segments.Count;
        if (n == 0) return Position;
        if (t <= Segments[0].T0) return Segments[0].P0;
        // segments are few (≈ 2 per row) and the display asks in time order: a linear search from the end is fine
        for (int i = n - 1; i >= 0; i--) {
            if (t >= Segments[i].T0) return t >= Segments[i].T1 && i == n - 1 ? Segments[i].End : Segments[i].At(Math.Min(t, Segments[i].T1));
        }
        return Segments[0].P0;
    }

    public Vec2d VelocityAt(double t) {
        if (State == Phase.Free) return Velocity;
        for (int i = Segments.Count - 1; i >= 0; i--) {
            if (t >= Segments[i].T0) return t <= Segments[i].T1 ? Segments[i].VelocityAt(t) : new Vec2d(0, 0);
        }
        return new Vec2d(0, 0);
    }

    public double EndTime => Segments.Count > 0 ? Segments[Segments.Count - 1].T1 : ReleaseTime;
}


// The drawn motion of the lecture's model (galton_plan.md §3): at every pin the ball goes right with probability p,
// left otherwise, independent of everything before; between the pins it flies a parabola under g. It meets each pin on
// the side it comes from (the first pin near its top), bounces off that side or rolls over the top to the other one,
// and leaves from there to the next pin. Slight random jitter in the angles and the bounce keeps the balls from moving
// in lockstep. The statistics are exactly the model's; the motion is a picture of them.
public static class GaltonPaths {
    public const double ArrivalAngle = 35 * Math.PI / 180;                     // from the vertical, on the side it comes from
    public const double DepartureAngle = 40 * Math.PI / 180;                   // after rolling over the top
    public const double AngleJitter = 6 * Math.PI / 180;
    public const double RollSpeed = 0.25;                                       // m/s over the pin's top
    public const double BounceSpeed = 0.05;                                     // m/s up at the departure (± 30 %)
    public const double PinGap = 0.004;                                         // s between one ball leaving a pin and the next arriving
    public const double MouthDepth = 0.002;                                     // the bin's mouth: below the dividers' tops

    // Plans a ball released at `t` (it may wait in the neck or at a pin for the ball ahead). pinFree[row][j]: the time
    // each pin is free again, updated. Returns the ball with its decisions, its bin, its path to the bin's mouth.
    public static GaltonBall Plan(GaltonBoard board, double p, double t, GaltonRandom rng, double[][] pinFree, int id) {
        int n = board.Rows;
        double g = GaltonGeometry.G, R = GaltonGeometry.ContactRadius;
        var gravity = new Vec2d(0, -g);
        var ball = new GaltonBall { Id = id, Rows = n, State = GaltonBall.Phase.Path, PinTimes = new double[n], PinColumns = new int[n] };

        // the decisions first: they are the model, the rest is drawing
        int j = 0;
        var columns = new int[n];
        for (int r = 0; r < n; r++) {
            columns[r] = j;
            if (rng.Bernoulli(p)) { ball.Decisions |= 1u << r; j++; }
        }
        ball.Bin = j;
        Array.Copy(columns, ball.PinColumns, n);

        // from the neck straight down onto the first pin, near its top
        double a = rng.Uniform(-0.12, 0.12);
        Vec2d pin = board.Pin(0, 0);
        Vec2d contact = pin + new Vec2d(R * Math.Sin(a), R * Math.Cos(a));
        var start = new Vec2d(contact.X, board.StartY);
        double fall = Math.Sqrt(2 * (start.Y - contact.Y) / g);
        double release = Math.Max(t, pinFree[0][0] - fall);
        ball.ReleaseTime = release;
        ball.Segments.Add(new GaltonSegment { Type = GaltonSegment.Kind.Flight, T0 = release, T1 = release + fall, P0 = start, V0 = new Vec2d(0, 0), Gravity = gravity });
        double now = release + fall;
        double arrivalAngle = a;

        for (int r = 0; r < n; r++) {
            int col = columns[r];
            pin = board.Pin(r, col);
            ball.PinTimes[r] = now;
            int dir = (ball.Decisions >> r & 1) != 0 ? 1 : -1;
            // on the side it goes to already (a bounce), or roll over the top to that side
            double leave;
            if (Math.Sign(arrivalAngle) == dir && Math.Abs(arrivalAngle) > 0.2) {
                leave = arrivalAngle;
            } else {
                leave = dir * (DepartureAngle + rng.Uniform(-AngleJitter, AngleJitter));
                double roll = R * Math.Abs(leave - arrivalAngle) / (RollSpeed * rng.Uniform(0.85, 1.15));
                ball.Segments.Add(new GaltonSegment { Type = GaltonSegment.Kind.Roll, T0 = now, T1 = now + roll, Centre = pin, Radius = R, A0 = arrivalAngle, A1 = leave });
                now += roll;
            }
            Vec2d departure = pin + new Vec2d(R * Math.Sin(leave), R * Math.Cos(leave));

            // the next contact: the next row's pin on the side facing the ball, or the bin's mouth after the last row
            Vec2d target;
            double nextAngle = 0;
            if (r + 1 < n) {
                nextAngle = -dir * (ArrivalAngle + rng.Uniform(-AngleJitter, AngleJitter));
                target = board.Pin(r + 1, col + (dir > 0 ? 1 : 0)) + new Vec2d(R * Math.Sin(nextAngle), R * Math.Cos(nextAngle));
            } else {
                target = new Vec2d(board.BinCentre(ball.Bin) + rng.Uniform(-0.001, 0.001), GaltonGeometry.BinTop - MouthDepth);
            }
            double vy = BounceSpeed * rng.Uniform(0.7, 1.3);
            double dy = target.Y - departure.Y;                                  // negative
            double hop = (vy + Math.Sqrt(vy * vy - 2 * g * dy)) / g;
            // wait at this pin while the next one is taken
            if (r + 1 < n) {
                int nextCol = col + (dir > 0 ? 1 : 0);
                double free = pinFree[r + 1][nextCol];
                if (now + hop < free) {
                    ball.Segments.Add(GaltonSegment.Rest(departure, now, free - hop));
                    now = free - hop;
                }
            }
            pinFree[r][col] = Math.Max(pinFree[r][col], now + PinGap);
            var v0 = new Vec2d((target.X - departure.X) / hop, vy);
            ball.Segments.Add(new GaltonSegment { Type = GaltonSegment.Kind.Flight, T0 = now, T1 = now + hop, P0 = departure, V0 = v0, Gravity = gravity });
            now += hop;
            arrivalAngle = nextAngle;
        }
        ball.MouthTime = now;
        return ball;
    }

    // From the bin's mouth (the last segment's end) down onto its place in the pile, then one small bounce; the ball
    // keeps the vertical speed it has. Also for the collision model's balls (from where they cross the mouth).
    public static void DropToSlot(GaltonBall ball, Vec2d from, double vy, double t, Vec2d slot, GaltonRandom rng, Vec2d gravity) {
        double g = -gravity.Y;
        double dy = from.Y - slot.Y;                                            // ≥ 0
        double vDown = Math.Max(0, -vy);
        double fall = dy > 0 ? (-vDown + Math.Sqrt(vDown * vDown + 2 * g * dy)) / g : 0;
        ball.Segments.Add(new GaltonSegment { Type = GaltonSegment.Kind.Drop, T0 = t, T1 = t + fall, P0 = from, P1 = slot, V0 = new Vec2d(0, -vDown), Gravity = new Vec2d(0, -g) });
        double h = GaltonGeometry.BallDiameter * rng.Uniform(0.2, 0.5);        // one small bounce
        double up = Math.Sqrt(2 * g * h);
        ball.Segments.Add(new GaltonSegment { Type = GaltonSegment.Kind.Flight, T0 = t + fall, T1 = t + fall + 2 * up / g, P0 = slot, V0 = new Vec2d(0, up), Gravity = new Vec2d(0, -g) });
        ball.LandTime = t + fall + 2 * up / g;
        ball.Segments.Add(GaltonSegment.Rest(slot, ball.LandTime, double.PositiveInfinity));
    }
}
