using System;
using System.Collections.Generic;


public enum GaltonModelKind { Bernoulli, Collisions }


// Everything a run depends on; a change of any of these (but the rate) starts a new run (the board is turned over).
public sealed class GaltonSettings {
    public int Rows = 16;
    public double P = 0.5;                                                      // Wahrscheinlichkeit rechts (Bernoulli)
    public int Balls = 2000;                                                    // in the hopper at the start (capped by the bins)
    public double Rate = 30;                                                    // balls per second through the open gate
    public bool SampleMode;                                                     // Stichprobe: samples of SampleSize, means as beads
    public int SampleSize = 20;
    public GaltonModelKind Model = GaltonModelKind.Bernoulli;
    public double TiltDeg;                                                      // collisions: the board turned in its plane (+: right side up)
    public double Restitution = 0.6;                                            // collisions: the ball–pin coefficient of restitution (steel)
    public double Friction = 0.3;                                               // collisions: Coulomb friction at the contact
    public ulong Seed = 1;

    public GaltonSettings Clone() => (GaltonSettings)MemberwiseClone();
}


public struct GaltonEvent {
    public enum Kind { Pin, Land, Bead }
    public Kind Type;
    public double Time;
    public double Speed;                                                        // m/s into the pin, or of the landing
    public bool Red;
}


public sealed class GaltonBead {
    public double Mean;
    public int Column, Level;
    public Vec2d From, Rest;
    public double T0, T1;                                                       // its drop from under the slide onto the stack

    public Vec2d PositionAt(double t) {
        if (t >= T1) return Rest;
        if (t <= T0) return From;
        double u = (t - T0) / (T1 - T0);
        return new Vec2d(Rest.X, From.Y + (Rest.Y - From.Y) * u * u);
    }
}


// A run of the Galton-Brett: the hopper, the gate, the balls in flight and in the bins, the tally; in the sample mode
// the samples, the slide that empties the bins after each one, and the beads on the rail. Two models of the motion
// (galton_plan.md §3, Carlo 2026-12-05: both): the lecture's Bernoulli trial at every pin with drawn hops
// (GaltonPaths), or real collisions of 2D discs with the pins (Step), from which the distribution has to come out by
// itself. Time advances in substeps; within one, events happen in their exact order.
public sealed class GaltonMachine {
    public const double BernoulliStep = 0.002;                                  // s, the event window (the motion is analytic)
    public const double CollisionStep = 0.0002;                                 // s, the collision model's integration step
    public const double DrainTime = 0.45;                                       // s, Stichprobe: the slide open
    public const double SampleHopper = 1200;                                    // balls shown in the hopper in the sample mode (refilled)
    public const double MaxFreeTime = 6;                                        // s: a ball still among the pins then gets a nudge

    public readonly GaltonSettings Settings;
    public readonly GaltonBoard Board;
    public readonly GaltonTally Tally;
    public readonly GaltonSamples Samples = new GaltonSamples();
    public readonly List<GaltonBall> Active = new List<GaltonBall>();          // released, not yet resting in the pile
    public readonly List<GaltonBall> Piled = new List<GaltonBall>();           // resting in the bins
    public readonly List<GaltonBall> Draining = new List<GaltonBall>();        // Stichprobe: leaving through the slide
    public readonly List<GaltonBead> Beads = new List<GaltonBead>();
    public readonly List<GaltonEvent> Events = new List<GaltonEvent>();        // the display takes and clears them

    public double Time { get; private set; }
    public bool GateOpen { get; private set; }
    public int Released { get; private set; }
    public int Landed { get; private set; }
    public bool RailFull { get; private set; }
    public bool FollowPath;                                                     // "Ein Weg": a red ball now and then
    public GaltonBall RedBall { get; private set; }
    public readonly List<(double t, Vec2d p)> RedTrace = new List<(double, Vec2d)>();
    public readonly List<(int row, int j, double t)> RedPins = new List<(int, int, double)>();

    private readonly GaltonRandom rng;
    private readonly double[][] pinFree;
    private readonly Dictionary<int, int>[] layerFill;                         // per bin: layer → bitmask of its filled places
    private readonly int[] binLayer;                                            // per bin: the lowest layer not yet full
    private readonly Dictionary<int, int> beadLevels = new Dictionary<int, int>();
    private readonly Vec2d gravity;
    private double nextRelease;
    private double accumulated;
    private int nextId;
    private int pendingSingles;
    private double redFreeAt;                                                   // a new red ball not before

    // the sample mode
    public enum SampleStage { Idle, Pouring, Settling, Draining }
    public SampleStage Stage { get; private set; } = SampleStage.Idle;
    private bool continuous;                                                    // samples one after the other (the gate open)
    private int sampleReleased, sampleLanded, sampleSum, sampleIndex;
    private double drainEnd;

    public GaltonMachine(GaltonSettings settings) {
        Settings = settings.Clone();
        Board = new GaltonBoard(Settings.Rows);
        Settings.Rows = Board.Rows;
        Settings.P = Math.Max(0, Math.Min(1, Settings.P));
        if (!Settings.SampleMode) Settings.Balls = Math.Max(1, Math.Min(Settings.Balls, Math.Min(MaxBalls, Board.HopperSlots.Count)));
        Tally = new GaltonTally(Board.Rows, Settings.Model == GaltonModelKind.Bernoulli ? Settings.P : 0.5);
        rng = new GaltonRandom(Settings.Seed);
        pinFree = new double[Board.Rows][];
        for (int r = 0; r < Board.Rows; r++) {
            pinFree[r] = new double[r + 1];
            for (int j = 0; j <= r; j++) pinFree[r][j] = double.NegativeInfinity;
        }
        layerFill = new Dictionary<int, int>[Board.Bins];
        for (int k = 0; k < Board.Bins; k++) layerFill[k] = new Dictionary<int, int>();
        binLayer = new int[Board.Bins];
        double tilt = Settings.Model == GaltonModelKind.Collisions ? Settings.TiltDeg * Math.PI / 180 : 0;
        gravity = new Vec2d(-GaltonGeometry.G * Math.Sin(tilt), -GaltonGeometry.G * Math.Cos(tilt));
    }

    public int MaxBalls => GaltonBoard.MaxBalls(Board.Rows, Settings.Model == GaltonModelKind.Bernoulli ? Settings.P : 0.5);
    public int Total => Settings.SampleMode ? (int)SampleHopper : Settings.Balls;
    // balls still in the hopper (the sample mode's hopper is refilled from the drawer after each sample)
    public int Remaining => Settings.SampleMode ? (int)SampleHopper - sampleReleased : Settings.Balls - Released;
    public int InFlight => Active.Count;
    public Vec2d Gravity => gravity;
    public bool Busy => Active.Count > 0 || Stage != SampleStage.Idle || pendingSingles > 0;

    public void SetRate(double rate) => Settings.Rate = Math.Max(0.5, Math.Min(200, rate));

    // Loslassen / Anhalten. In the sample mode: samples one after the other; closing lets the current sample finish.
    public void SetGate(bool open) {
        if (open && RailFull) return;
        if (open && !GateOpen) nextRelease = Math.Max(nextRelease, Time);
        GateOpen = open;
        if (Settings.SampleMode) {
            continuous = open;
            if (open && Stage == SampleStage.Idle) StartSample();
        }
    }

    // Eine Kugel (or, in the sample mode, eine Stichprobe)
    public void DropOne() {
        if (Settings.SampleMode) {
            if (Stage == SampleStage.Idle && !RailFull) StartSample();
            return;
        }
        if (Remaining - pendingSingles > 0) pendingSingles++;
    }


    // ---- time ----

    public void Advance(double dt) {
        if (dt <= 0) return;
        double h = Settings.Model == GaltonModelKind.Collisions ? CollisionStep : BernoulliStep;
        accumulated += dt;
        while (accumulated >= h) {
            accumulated -= h;
            Substep(h);
        }
    }

    private void Substep(double h) {
        double t0 = Time, t1 = Time + h;
        // releases in this window, at their exact times
        if (pendingSingles > 0) {
            pendingSingles--;
            Release(t0, true);
        }
        while (WantsRelease() && nextRelease < t1) {
            Release(Math.Max(nextRelease, t0), false);
            nextRelease = Math.Max(nextRelease + 1 / Settings.Rate, t0);
        }
        if (!WantsRelease()) nextRelease = Math.Max(nextRelease, t1);

        if (Settings.Model == GaltonModelKind.Collisions) StepFree(t0, h);

        // the balls reaching their bin's mouth in this window take their places in the pile, in order
        List<GaltonBall> mouths = null;
        foreach (GaltonBall b in Active) {
            if (b.State == GaltonBall.Phase.Path && b.MouthTime < t1) (mouths ??= new List<GaltonBall>()).Add(b);
        }
        if (mouths != null) {
            mouths.Sort((a, b) => a.MouthTime.CompareTo(b.MouthTime));
            foreach (GaltonBall b in mouths) EnterBin(b, b.MouthTime, b.PositionAt(b.MouthTime), b.VelocityAt(b.MouthTime).Y);
        }

        // pin contacts (for the sound and the red ball's pins), landings
        for (int i = Active.Count - 1; i >= 0; i--) {
            GaltonBall b = Active[i];
            if (b.PinTimes != null) {
                for (int r = 0; r < b.Rows; r++) {
                    double t = b.PinTimes[r];
                    if (t >= t0 && t < t1) {
                        AddEvent(new GaltonEvent { Type = GaltonEvent.Kind.Pin, Time = t, Speed = Math.Abs(b.VelocityAt(t - 1e-6).Y), Red = b.Red });
                        if (b.Red) RedPins.Add((r, b.PinColumns[r], t));
                    }
                }
            }
            if (b.State == GaltonBall.Phase.Bin && b.LandTime < t1) Land(b, i);
        }

        // the red ball's trace (Bernoulli: from its path; collisions: recorded while free)
        if (RedBall != null && RedBall.State != GaltonBall.Phase.Landed && RedBall.State != GaltonBall.Phase.Gone &&
            (RedTrace.Count == 0 || t1 - RedTrace[RedTrace.Count - 1].t >= 0.0015)) {
            RedTrace.Add((t1, RedBall.PositionAt(t1)));
        }

        if (Settings.SampleMode) UpdateSample(t1);
        Time = t1;
    }

    private bool WantsRelease() {
        if (!GateOpen) return false;
        if (Settings.SampleMode) return Stage == SampleStage.Pouring && sampleReleased < Settings.SampleSize;
        return Released < Settings.Balls;
    }

    private void Release(double t, bool single) {
        if (!Settings.SampleMode && Released >= Settings.Balls) return;
        bool red = FollowPath && (single || (RedBall == null || RedBall.State == GaltonBall.Phase.Landed || RedBall.State == GaltonBall.Phase.Gone) && t >= redFreeAt);
        GaltonBall ball;
        if (Settings.Model == GaltonModelKind.Bernoulli) {
            ball = GaltonPaths.Plan(Board, Settings.P, t, rng, pinFree, nextId++);
        } else {
            ball = new GaltonBall {
                Id = nextId++, Rows = Board.Rows, State = GaltonBall.Phase.Free, ReleaseTime = t,
                Position = new Vec2d(0.0003 * rng.Gaussian(), Board.StartY), Velocity = new Vec2d(0.004 * rng.Gaussian(), 0),
            };
        }
        if (red) {
            if (RedBall != null) RedBall.Red = false;
            ball.Red = true;
            RedBall = ball;
            RedTrace.Clear();
            RedPins.Clear();
            RedTrace.Add((ball.ReleaseTime, ball.PositionAt(ball.ReleaseTime)));
        }
        ball.Sample = sampleIndex;
        Active.Add(ball);
        Released++;
        if (Settings.SampleMode) sampleReleased++;
    }

    private void EnterBin(GaltonBall b, double t, Vec2d at, double vy) {
        if (b.Bin < 0) b.Bin = Board.BinOf(at.X);
        Vec2d slot = TakeSlot(b);
        b.State = GaltonBall.Phase.Bin;
        b.MouthTime = t;
        if (b.Segments.Count > 0 && b.Segments[b.Segments.Count - 1].T1 > t) {
            GaltonSegment last = b.Segments[b.Segments.Count - 1];
            last.T1 = t;
            b.Segments[b.Segments.Count - 1] = last;
        }
        GaltonPaths.DropToSlot(b, at, vy, t, slot, rng, gravity);
    }

    private void Land(GaltonBall b, int index) {
        b.State = GaltonBall.Phase.Landed;
        Active.RemoveAt(index);
        Piled.Add(b);
        Landed++;
        Tally.Add(b.Bin);
        AddEvent(new GaltonEvent { Type = GaltonEvent.Kind.Land, Time = b.LandTime, Speed = 1, Red = b.Red });
        if (b.Red) redFreeAt = b.LandTime + 1.5;
        if (Settings.SampleMode && b.Sample == sampleIndex) {
            sampleLanded++;
            sampleSum += b.Bin;
        }
    }

    private void AddEvent(GaltonEvent e) {
        if (Events.Count < 4000) Events.Add(e);
    }


    // ---- the pile ----

    // the lowest layer with a free place, a random free place in it (a layer is full before the next one starts, so
    // every ball rests on two below it)
    private Vec2d TakeSlot(GaltonBall b) {
        int k = b.Bin;
        int layer = binLayer[k];
        layerFill[k].TryGetValue(layer, out int mask);
        int size = GaltonGeometry.LayerSize(layer);
        int free = 0;
        for (int i = 0; i < size; i++) if ((mask >> i & 1) == 0) free++;
        int pick = (int)(rng.NextDouble() * free), slot = -1;
        for (int i = 0; i < size; i++) {
            if ((mask >> i & 1) != 0) continue;
            if (pick-- == 0) { slot = i; break; }
        }
        mask |= 1 << slot;
        layerFill[k][layer] = mask;
        if (mask == (1 << size) - 1) binLayer[k]++;
        b.Layer = layer;
        b.Slot = slot;
        return SlotPosition(k, layer, slot);
    }

    public Vec2d SlotPosition(int bin, int layer, int slot) =>
        new Vec2d(Board.BinCentre(bin) + GaltonGeometry.LayerX(layer, slot), GaltonGeometry.LayerY(layer));

    // the highest layer reached in a bin (−1: empty)
    public int TopLayer(int bin) {
        int top = binLayer[bin];
        if (!layerFill[bin].ContainsKey(top)) top--;
        return top;
    }


    // ---- the collision model ----

    private void StepFree(double t0, double h) {
        double e = Settings.Restitution, mu = Settings.Friction, R = GaltonGeometry.ContactRadius;
        double wallReach = GaltonGeometry.BallRadius + GaltonGeometry.WallThickness / 2;
        for (int i = 0; i < Active.Count; i++) {
            GaltonBall b = Active[i];
            if (b.State != GaltonBall.Phase.Free || b.ReleaseTime > t0 + h) continue;
            b.Velocity = b.Velocity + h * gravity;
            b.Position = b.Position + h * b.Velocity;
            b.FreeTime += h;

            // the pins near: two rows, three in each
            double rowF = (Board.FirstRowY - b.Position.Y) / GaltonGeometry.RowSpacing;
            int r0 = (int)Math.Floor(rowF);
            for (int r = r0; r <= r0 + 1; r++) {
                if (r < 0 || r >= Board.Rows) continue;
                int jc = (int)Math.Round(b.Position.X / GaltonGeometry.Spacing + r / 2.0);
                for (int j = jc - 1; j <= jc + 1; j++) {
                    if (j < 0 || j > r) continue;
                    Vec2d d = b.Position - Board.Pin(r, j);
                    double dist2 = d.LengthSquared;
                    if (dist2 >= R * R || dist2 < 1e-18) continue;
                    double dist = Math.Sqrt(dist2);
                    Vec2d n = d / dist;
                    double vn = b.Velocity.Dot(n);
                    b.Position = Board.Pin(r, j) + R * n;
                    if (vn < 0) {
                        Bounce(b, n, vn, e, mu);
                        if (-vn > 0.08) {
                            AddEvent(new GaltonEvent { Type = GaltonEvent.Kind.Pin, Time = t0 + h, Speed = -vn, Red = b.Red });
                            if (b.Red) RedPins.Add((r, j, t0 + h));
                        }
                    }
                }
            }
            // the guide walls
            for (int side = -1; side <= 1; side += 2) {
                Vec2d a = Board.WallTop(side), c = Board.WallBottom(side);
                Vec2d ac = c - a;
                double s = Math.Max(0, Math.Min(1, (b.Position - a).Dot(ac) / ac.LengthSquared));
                Vec2d d = b.Position - (a + s * ac);
                double dist = d.Length;
                if (dist >= wallReach || dist < 1e-12) continue;
                Vec2d n = d / dist;
                b.Position = a + s * ac + wallReach * n;
                double vn = b.Velocity.Dot(n);
                if (vn < 0) Bounce(b, n, vn, e, mu);
            }
            // a ball balanced on a pin's top for long (an unstable rest the integration can hold): a nudge
            if (b.FreeTime > MaxFreeTime) {
                b.Velocity = b.Velocity + new Vec2d(0.05 * (rng.NextDouble() < 0.5 ? -1 : 1), 0);
                b.FreeTime = MaxFreeTime - 0.5;
            }
            if (b.Position.Y < GaltonGeometry.BinTop - GaltonPaths.MouthDepth) {
                b.Bin = Board.BinOf(b.Position.X);
                b.Segments.Clear();
                b.State = GaltonBall.Phase.Path;                                // for EnterBin's bookkeeping, at once replaced
                EnterBin(b, t0 + h, b.Position, b.Velocity.Y);
            }
        }
    }

    // the impulse at a contact with normal n (vn < 0 into it): restitution e along n; across it, friction on the slip of
    // the contact point (the ball's spin counts: a solid sphere, I = 2/5 m r²), at most μ times the normal impulse. Without
    // the spin, friction held balls on the pins' tops, where a real ball rolls off.
    private static void Bounce(GaltonBall b, Vec2d n, double vn, double e, double mu) {
        double r = GaltonGeometry.BallRadius;
        var t = new Vec2d(-n.Y, n.X);                                           // ẑ × n
        double slip = b.Velocity.Dot(t) - r * b.Spin;
        double jn = (1 + e) * -vn;
        double jt = -slip / 3.5;                                                // stops the slip: 1/m + r²/I = 3.5/m
        double limit = mu * jn;
        if (jt > limit) jt = limit; else if (jt < -limit) jt = -limit;
        b.Velocity = b.Velocity + jn * n + jt * t;
        b.Spin -= 2.5 * jt / r;
    }


    // ---- the sample mode ----

    private void StartSample() {
        Stage = SampleStage.Pouring;
        sampleReleased = sampleLanded = sampleSum = 0;
        sampleIndex++;
        nextRelease = Math.Max(nextRelease, Time);
        if (!GateOpen) {                                                        // one sample by the button: the gate opens for it
            GateOpen = true;
            continuous = false;
        }
    }

    private void UpdateSample(double t) {
        int n = Settings.SampleSize;
        if (Stage == SampleStage.Pouring && sampleReleased >= n) Stage = SampleStage.Settling;
        if (Stage == SampleStage.Settling && sampleLanded >= n) {
            double mean = (double)sampleSum / n;
            if (!PlaceBead(mean, t)) {
                RailFull = true;
                continuous = false;
            } else {
                Samples.Add(mean);
            }
            // open the slide: the sample leaves downwards, the lowest layers first
            foreach (GaltonBall b in Piled) {
                Vec2d at = b.PositionAt(t);
                double start = t + 0.01 * Math.Max(0, 6 - b.Layer) * rng.Uniform(0.5, 1);
                b.Segments.Add(GaltonSegment.Rest(at, t, start));
                var gone = new Vec2d(at.X, GaltonGeometry.SlideBottom + GaltonGeometry.BallRadius + 0.002);
                double fall = Math.Sqrt(2 * (at.Y - gone.Y) / GaltonGeometry.G);
                b.Segments.Add(new GaltonSegment { Type = GaltonSegment.Kind.Drop, T0 = start, T1 = start + fall, P0 = at, P1 = gone, Gravity = new Vec2d(0, -GaltonGeometry.G) });
                b.Segments.Add(GaltonSegment.Rest(gone, start + fall, double.PositiveInfinity));
                Draining.Add(b);
            }
            Piled.Clear();
            for (int k = 0; k < Board.Bins; k++) {
                layerFill[k].Clear();
                binLayer[k] = 0;
            }
            Tally.Clear();
            Stage = SampleStage.Draining;
            drainEnd = t + DrainTime;
        }
        if (Stage == SampleStage.Draining && t >= drainEnd) {
            foreach (GaltonBall b in Draining) b.State = GaltonBall.Phase.Gone;
            Draining.Clear();
            sampleReleased = 0;                                                 // the drawer's balls are back in the hopper
            Stage = SampleStage.Idle;
            if (continuous && GateOpen && !RailFull) StartSample();
            else GateOpen = false;
        }
    }

    // where a mean lies on the rail (the magnifier, about n p)
    public double RailX(double mean) => (mean - Board.Rows * Settings.P) * GaltonGeometry.Spacing * GaltonGeometry.RailMagnification;

    // the mean as a bead on the rail, in the column one bead wide under it (the outermost columns take what lies
    // beyond); false when that column is full
    private bool PlaceBead(double mean, double t) {
        int edge = (int)Math.Floor(GaltonGeometry.RailHalfWidth / GaltonGeometry.BeadDiameter - 0.5);
        int column = Math.Max(-edge, Math.Min(edge, (int)Math.Round(RailX(mean) / GaltonGeometry.BeadDiameter)));
        beadLevels.TryGetValue(column, out int level);
        if (level >= GaltonGeometry.RailMaxBeads) return false;
        beadLevels[column] = level + 1;
        double cx = column * GaltonGeometry.BeadDiameter;
        var rest = new Vec2d(cx, GaltonGeometry.RailY + GaltonGeometry.BeadDiameter / 2 + level * GaltonGeometry.BeadDiameter);
        var from = new Vec2d(cx, GaltonGeometry.SlideBottom - GaltonGeometry.BeadDiameter);
        double fall = Math.Sqrt(2 * Math.Max(0, from.Y - rest.Y) / GaltonGeometry.G);
        Beads.Add(new GaltonBead { Mean = mean, Column = column, Level = level, From = from, Rest = rest, T0 = t, T1 = t + fall });
        AddEvent(new GaltonEvent { Type = GaltonEvent.Kind.Bead, Time = t + fall, Speed = 1 });
        return true;
    }

    public int BeadsInColumn(int column) => beadLevels.TryGetValue(column, out int n) ? n : 0;
    public int SampleLanded => sampleLanded;
    public int SampleReleased => sampleReleased;
    public double CurrentSampleMean => sampleLanded > 0 ? (double)sampleSum / sampleLanded : double.NaN;
}
