using System;
using System.Collections.Generic;
using NUnit.Framework;


// Checks of the Galton-Brett's physics (galton_plan.md §3): the Bernoulli model's statistics, the drawn paths, the
// pile, the samples, the collision model. Run in Unity: Window → General → Test Runner → EditMode → Run All. Plain
// NUnit, no UnityEngine, so the same file also runs outside Unity (dotnet test, design_notes.md §11).
public class GaltonModelTests {

    // the χ² test's 99.9 % quantile for `dof` degrees of freedom (Wilson–Hilferty)
    private static double ChiSquareLimit(int dof) {
        double z = 3.09, a = 2.0 / (9 * dof);
        return dof * Math.Pow(1 - a + z * Math.Sqrt(a), 3);
    }

    // counts of the bins after `balls` Bernoulli paths (the decisions only, as the machine draws them)
    private static int[] Counts(int rows, double p, int balls, ulong seed) {
        var board = new GaltonBoard(rows);
        var rng = new GaltonRandom(seed);
        var counts = new int[rows + 1];
        var free = PinFree(rows);
        for (int i = 0; i < balls; i++) counts[GaltonPaths.Plan(board, p, i * 0.05, rng, free, i).Bin]++;
        return counts;
    }

    private static double[][] PinFree(int rows) {
        var free = new double[rows][];
        for (int r = 0; r < rows; r++) {
            free[r] = new double[r + 1];
            for (int j = 0; j <= r; j++) free[r][j] = double.NegativeInfinity;
        }
        return free;
    }

    private static GaltonMachine RunMachine(GaltonSettings s, double maxSeconds = 600) {
        var m = new GaltonMachine(s);
        m.SetGate(true);
        for (double t = 0; t < maxSeconds && m.Landed < m.Settings.Balls; t += 0.05) {
            m.Advance(0.05);
            m.Events.Clear();
        }
        return m;
    }


    // ---- the model's statistics ----

    [Test]
    public void CountsFollowTheBinomialDistribution() {
        const int balls = 200000;
        foreach (int rows in new[] { 4, 16, 32 }) {
            foreach (double p in new[] { 0.5, 0.3 }) {
                int[] counts = Counts(rows, p, balls, 7);
                // χ² over the bins expecting at least 5, the rest merged
                double chi = 0, restObserved = 0, restExpected = 0;
                int used = 0;
                for (int k = 0; k <= rows; k++) {
                    double expected = balls * GaltonBoard.BinomialProbability(rows, k, p);
                    if (expected < 5) { restObserved += counts[k]; restExpected += expected; continue; }
                    chi += (counts[k] - expected) * (counts[k] - expected) / expected;
                    used++;
                }
                if (restExpected > 0) { chi += (restObserved - restExpected) * (restObserved - restExpected) / Math.Max(restExpected, 1e-9); used++; }
                Assert.Less(chi, ChiSquareLimit(used - 1), $"χ² at n = {rows}, p = {p}");

                var tally = new GaltonTally(rows, p);
                for (int k = 0; k <= rows; k++) for (int c = 0; c < counts[k]; c++) tally.Add(k);
                double sigma = Math.Sqrt(rows * p * (1 - p));
                Assert.AreEqual(rows * p, tally.Mean, 4 * sigma / Math.Sqrt(balls), $"mean at n = {rows}, p = {p}");
                // the sample variance's standard error ≈ σ² √(2/N) (near-normal counts)
                Assert.AreEqual(sigma * sigma, tally.StandardDeviation * tally.StandardDeviation, 5 * sigma * sigma * Math.Sqrt(2.0 / balls) + 0.002,
                                $"variance at n = {rows}, p = {p}");
            }
        }
    }

    [Test]
    public void TheBinIsTheNumberOfRights() {
        var board = new GaltonBoard(16);
        var rng = new GaltonRandom(3);
        var free = PinFree(16);
        for (int i = 0; i < 2000; i++) {
            GaltonBall b = GaltonPaths.Plan(board, 0.5, i * 0.03, rng, free, i);
            Assert.AreEqual(b.RightCount, b.Bin);
            Assert.AreEqual(b.Bin, b.PathText.Split('R').Length - 1);
            // the pins it meets: column j at row r is the number of rights before
            int rights = 0;
            for (int r = 0; r < 16; r++) {
                Assert.AreEqual(rights, b.PinColumns[r], $"ball {i}, row {r}");
                if ((b.Decisions >> r & 1) != 0) rights++;
            }
        }
    }

    [Test]
    public void PascalsNumbersCountThePaths() {
        for (int row = 0; row <= 32; row++) {
            double sum = 0;
            for (int j = 0; j <= row; j++) {
                double c = GaltonBoard.Binomial(row, j);
                sum += c;
                if (row > 0 && j > 0 && j < row) Assert.AreEqual(GaltonBoard.Binomial(row - 1, j - 1) + GaltonBoard.Binomial(row - 1, j), c, 0.5, $"C({row}, {j})");
            }
            Assert.AreEqual(Math.Pow(2, row), sum, Math.Pow(2, row) * 1e-12, $"row {row}");
        }
    }


    // ---- the drawn paths ----

    [Test]
    public void PathsTouchThePinsAndNeverPassThroughOne() {
        double R = GaltonGeometry.ContactRadius;
        foreach (int rows in new[] { 4, 16, 32 }) {
            var board = new GaltonBoard(rows);
            var rng = new GaltonRandom(11);
            var free = PinFree(rows);
            double rowTime = 0;
            int hops = 0;
            for (int i = 0; i < 25; i++) {
                GaltonBall b = GaltonPaths.Plan(board, i % 3 == 0 ? 0.2 : 0.5, i * 0.02, rng, free, i);
                // at each arrival the ball sits on its pin's contact radius
                for (int r = 0; r < rows; r++) {
                    double d = (b.PositionAt(b.PinTimes[r]) - board.Pin(r, b.PinColumns[r])).Length;
                    Assert.AreEqual(R, d, 1e-9, $"n = {rows}, ball {i}, row {r}: contact");
                }
                // in between it never comes closer to any pin, doesn't jump, and stays inside the guide walls
                Vec2d last = b.PositionAt(b.ReleaseTime);
                for (double t = b.ReleaseTime; t <= b.MouthTime; t += 2e-4) {
                    Vec2d at = b.PositionAt(t);
                    Assert.Less((at - last).Length, 0.0005, $"n = {rows}, ball {i}: a jump at {t}");
                    last = at;
                    // the pins of the rows around it, the three nearest in each
                    int r0 = Math.Max(0, (int)Math.Floor((board.FirstRowY - at.Y) / GaltonGeometry.RowSpacing) - 1);
                    for (int r = r0; r < Math.Min(rows, r0 + 4); r++) {
                        int jc = (int)Math.Round(at.X / GaltonGeometry.Spacing + r / 2.0);
                        for (int j = Math.Max(0, jc - 1); j <= Math.Min(r, jc + 1); j++) {
                            double d = (at - board.Pin(r, j)).Length;
                            Assert.GreaterOrEqual(d, R - 1e-7, $"n = {rows}, ball {i}: inside pin ({r}, {j}) at {t}");
                        }
                    }
                    double wallX = Math.Abs(board.WallTop(1).X + (board.WallBottom(1).X - board.WallTop(1).X) * (board.Neck.Y - at.Y) / (board.Neck.Y - GaltonGeometry.LastRowY));
                    if (at.Y < board.Neck.Y && at.Y > GaltonGeometry.LastRowY) Assert.Less(Math.Abs(at.X), wallX, $"n = {rows}, ball {i}: past the guide wall");
                }
                // it enters its bin between the dividers
                Vec2d mouth = b.PositionAt(b.MouthTime);
                Assert.Less(Math.Abs(mouth.X - board.BinCentre(b.Bin)), (GaltonGeometry.Spacing - GaltonGeometry.WallThickness) / 2 - GaltonGeometry.BallRadius);
                rowTime += (b.PinTimes[rows - 1] - b.PinTimes[0]) / (rows - 1);
                hops++;
            }
            rowTime /= hops;
            double free_fall = Math.Sqrt(2 * GaltonGeometry.RowSpacing / GaltonGeometry.G);
            // a hop takes about the free fall over one row; rolling over the pins' tops adds to it (and waiting, rarely)
            Assert.That(rowTime, Is.InRange(0.9 * free_fall, 1.8 * free_fall), $"n = {rows}: time per row");
        }
    }

    [Test]
    public void BallsWaitRatherThanMeetAtAPin() {
        // a fast stream: no two balls at one pin closer in time than the gap
        var board = new GaltonBoard(16);
        var rng = new GaltonRandom(5);
        var free = PinFree(16);
        var visits = new Dictionary<(int, int), List<double>>();
        for (int i = 0; i < 600; i++) {
            GaltonBall b = GaltonPaths.Plan(board, 0.5, i * 0.004, rng, free, i);
            for (int r = 0; r < 16; r++) {
                var key = (r, b.PinColumns[r]);
                if (!visits.TryGetValue(key, out var list)) visits[key] = list = new List<double>();
                list.Add(b.PinTimes[r]);
            }
        }
        foreach (var list in visits.Values) {
            list.Sort();
            for (int i = 1; i < list.Count; i++) Assert.GreaterOrEqual(list[i] - list[i - 1], GaltonPaths.PinGap - 1e-9);
        }
    }


    // ---- the pile ----

    [Test]
    public void ThePileIsPackedWithoutOverlaps() {
        GaltonMachine m = RunMachine(new GaltonSettings { Rows = 16, Balls = 1800, Rate = 100, Seed = 2 });
        Assert.AreEqual(1800, m.Landed);
        Assert.AreEqual(0, m.InFlight);
        var byBin = new List<Vec2d>[17];
        for (int k = 0; k < 17; k++) byBin[k] = new List<Vec2d>();
        foreach (GaltonBall b in m.Piled) {
            Vec2d at = b.PositionAt(m.Time);
            byBin[b.Bin].Add(at);
            double inside = (GaltonGeometry.Spacing - GaltonGeometry.WallThickness) / 2 - GaltonGeometry.BallRadius;
            Assert.LessOrEqual(Math.Abs(at.X - m.Board.BinCentre(b.Bin)), inside + 1e-9, "inside its bin");
            Assert.GreaterOrEqual(at.Y, GaltonGeometry.BinFloor + GaltonGeometry.BallRadius - 1e-9, "above the floor");
            Assert.LessOrEqual(at.Y, GaltonGeometry.BinTop - GaltonGeometry.BallRadius, "below the dividers' tops");
        }
        for (int k = 0; k < 17; k++) {
            List<Vec2d> balls = byBin[k];
            for (int i = 0; i < balls.Count; i++)
                for (int j = i + 1; j < balls.Count; j++)
                    Assert.GreaterOrEqual((balls[i] - balls[j]).Length, GaltonGeometry.BallDiameter - 1e-9, $"bin {k}");
            // the pile's height as the smoothed layer formula says, within a layer
            if (balls.Count > 0) {
                double top = double.MinValue;
                foreach (Vec2d b in balls) top = Math.Max(top, b.Y + GaltonGeometry.BallRadius);
                Assert.AreEqual(GaltonGeometry.PileTop(balls.Count), top, GaltonGeometry.LayerHeight, $"bin {k}: height of {balls.Count}");
            }
            Assert.AreEqual(m.Tally.Counts[k], balls.Count);
        }
    }

    [Test]
    public void TheCapKeepsTheBinsFromOverflowing() {
        foreach (int rows in new[] { 4, 8, 16, 32 }) {
            foreach (double p in new[] { 0.5, 0.25, 0.1 }) {
                int cap = GaltonBoard.MaxBalls(rows, p);
                double pmax = 0;
                for (int k = 0; k <= rows; k++) pmax = Math.Max(pmax, GaltonBoard.BinomialProbability(rows, k, p));
                Assert.LessOrEqual(cap * pmax + 2.5 * Math.Sqrt(cap * pmax * (1 - pmax)), GaltonGeometry.BinCapacity, $"n = {rows}, p = {p}");
                Assert.GreaterOrEqual(new GaltonBoard(rows).HopperSlots.Count, cap, $"the hopper holds the balls at n = {rows}");
            }
        }
    }

    [Test]
    public void TheHopperEmptiesFromTheTop() {
        var board = new GaltonBoard(16);
        IReadOnlyList<Vec2d> slots = board.HopperSlots;
        for (int i = 1; i < slots.Count; i++) Assert.GreaterOrEqual(slots[i].Y, slots[i - 1].Y - 1e-12);
        foreach (Vec2d s in slots) {
            Assert.Less(Math.Abs(s.X), board.HopperHalfWidth(s.Y), "inside the funnel");
            Assert.LessOrEqual(s.Y + GaltonGeometry.BallRadius, board.HopperTop + 1e-9);
        }
    }


    // ---- samples ----

    [Test]
    public void SampleMeansScatterWithSigmaOverRootN() {
        const int n = 16, size = 20, samples = 10000;
        var rng = new GaltonRandom(17);
        var means = new GaltonSamples();
        for (int s = 0; s < samples; s++) {
            int sum = 0;
            for (int b = 0; b < size; b++) for (int r = 0; r < n; r++) if (rng.Bernoulli(0.5)) sum++;
            means.Add((double)sum / size);
        }
        double expected = Math.Sqrt(n * 0.25) / Math.Sqrt(size);
        Assert.AreEqual(expected, means.StandardDeviation, 0.03 * expected);
        Assert.AreEqual(n / 2.0, means.Mean, 4 * expected / Math.Sqrt(samples));
    }

    [Test]
    public void TheSampleModeRecordsMeansAndEmptiesTheBins() {
        var m = new GaltonMachine(new GaltonSettings { Rows = 16, SampleMode = true, SampleSize = 20, Rate = 50, Seed = 4 });
        m.SetGate(true);
        for (double t = 0; t < 60; t += 0.05) { m.Advance(0.05); m.Events.Clear(); }
        Assert.Greater(m.Samples.Count, 10);
        Assert.AreEqual(m.Samples.Count, m.Beads.Count);
        foreach (GaltonBead bead in m.Beads) {
            Assert.AreEqual(0, Math.Round(bead.Mean * 20) - bead.Mean * 20, 1e-9, "a mean of 20 whole numbers");
            Assert.LessOrEqual(Math.Abs(bead.Rest.X - m.RailX(bead.Mean)), GaltonGeometry.BeadDiameter / 2 + 1e-9, "under its mean on the rail");
            Assert.AreEqual(4 * (bead.Mean - 8) * GaltonGeometry.Spacing, m.RailX(bead.Mean), 1e-12, "the rail magnifies four times about n p");
        }
        // the bins hold at most the running sample
        Assert.LessOrEqual(m.Piled.Count, 20);
        Assert.LessOrEqual(m.Tally.N, 20);
        // one sample by the button, then it stops
        m.SetGate(false);
        for (double t = 0; t < 10; t += 0.05) m.Advance(0.05);
        int before = m.Samples.Count;
        m.DropOne();
        for (double t = 0; t < 10; t += 0.05) m.Advance(0.05);
        Assert.AreEqual(before + 1, m.Samples.Count);
        Assert.IsFalse(m.GateOpen);
    }

    [Test]
    public void TheSameSeedGivesTheSameRun() {
        var a = RunMachine(new GaltonSettings { Rows = 12, Balls = 300, Rate = 40, Seed = 9 });
        var b = RunMachine(new GaltonSettings { Rows = 12, Balls = 300, Rate = 40, Seed = 9 });
        CollectionAssert.AreEqual(a.Tally.Counts, b.Tally.Counts);
        for (int i = 0; i < a.Piled.Count; i++) {
            Assert.AreEqual(a.Piled[i].Decisions, b.Piled[i].Decisions);
            Assert.AreEqual(a.Piled[i].LandTime, b.Piled[i].LandTime);
        }
        var c = RunMachine(new GaltonSettings { Rows = 12, Balls = 300, Rate = 40, Seed = 10 });
        CollectionAssert.AreNotEqual(a.Tally.Counts, c.Tally.Counts);
    }


    // ---- the collision model ----

    [Test]
    public void CollisionsLoseEnergyAndNeverPassThroughAPin() {
        var m = new GaltonMachine(new GaltonSettings { Rows = 16, Balls = 40, Rate = 20, Model = GaltonModelKind.Collisions, Restitution = 0.6, Seed = 3 });
        m.SetGate(true);
        double r = GaltonGeometry.BallRadius, inertia = 0.4 * r * r;           // per unit mass
        var energy = new Dictionary<int, double>();
        double fastest = 0;
        for (int step = 0; step < 200000 && m.Landed < 40; step++) {
            m.Advance(GaltonMachine.CollisionStep);
            m.Events.Clear();
            foreach (GaltonBall b in m.Active) {
                if (b.State != GaltonBall.Phase.Free) continue;
                double e = 0.5 * b.Velocity.LengthSquared + 0.5 * inertia * b.Spin * b.Spin + GaltonGeometry.G * b.Position.Y;
                // gravity's work within a step is exact only to first order: allow g·v·h²
                if (energy.TryGetValue(b.Id, out double before)) Assert.LessOrEqual(e, before + 1e-4, $"ball {b.Id} gains energy");
                energy[b.Id] = e;
                fastest = Math.Max(fastest, b.Velocity.Length);
                int r0 = Math.Max(0, (int)Math.Floor((m.Board.FirstRowY - b.Position.Y) / GaltonGeometry.RowSpacing) - 1);
                for (int row = r0; row < Math.Min(16, r0 + 4); row++)
                    for (int j = 0; j <= row; j++)
                        Assert.GreaterOrEqual((b.Position - m.Board.Pin(row, j)).Length, GaltonGeometry.ContactRadius - 1e-9);
            }
        }
        Assert.AreEqual(40, m.Landed);
        // a step moves a ball less than a quarter of the contact radius (pin and ball), so it can't tunnel
        Assert.Less(fastest * GaltonMachine.CollisionStep, GaltonGeometry.ContactRadius / 4);
    }

    [Test]
    public void CollisionsGiveABellWiderThanTheBinomialAndATiltBiasesIt() {
        GaltonMachine level = RunMachine(new GaltonSettings { Rows = 32, Balls = 1500, Rate = 60, Model = GaltonModelKind.Collisions, Seed = 6 });
        GaltonTally t = level.Tally;
        Assert.AreEqual(1500, level.Landed);
        Assert.AreEqual(16, t.Mean, 4 * t.StandardDeviation / Math.Sqrt(t.N), "symmetric");
        Assert.Greater(t.StandardDeviation, 1.5 * t.ExpectedSd, "the balls keep their momentum: wider than √(n p q)");
        // a bell: the middle third holds more than the outer thirds
        int middle = 0;
        for (int k = 11; k <= 21; k++) middle += t.Counts[k];
        Assert.Greater(middle, 0.45 * t.N);

        GaltonMachine tilted = RunMachine(new GaltonSettings { Rows = 32, Balls = 1500, Rate = 60, Model = GaltonModelKind.Collisions, TiltDeg = 1, Seed = 6 });
        Assert.Less(tilted.Tally.Mean, 16 - 0.5, "right side up: the balls drift left");
    }
}
