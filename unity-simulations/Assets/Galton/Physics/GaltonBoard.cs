using System;
using System.Collections.Generic;


// The Galton-Brett's dimensions (galton_plan.md §2, estimated): a board standing upright, turned over about its axle in
// its plane. Board coordinates in metres: x to the right, y up, the origin on the axle (the board's middle); the balls
// roll in the plane z = 0 between the back panel and the glass. The pin field, the hopper and the guide walls depend on
// the number of rows (GaltonBoard); the bins, the floor slide and the bead rail are fixed.
public static class GaltonGeometry {
    public const double G = 9.81;

    public const double BallDiameter = 0.003, BallRadius = BallDiameter / 2;   // steel balls
    public const double PinDiameter = 0.002, PinRadius = PinDiameter / 2;
    public const double ContactRadius = BallRadius + PinRadius;                 // ball centre to pin centre in contact
    public const double Spacing = 0.013;                                        // pins in a row; one bin per spacing
    public static readonly double RowSpacing = Spacing * Math.Sqrt(3) / 2;     // a triangular lattice: 11.26 mm
    public const double WallThickness = 0.0006;                                 // the bins' dividers: inside 12.4 mm = 4.1 balls

    // the panel
    public const double PanelWidth = 0.52, PanelHeight = 1.00;                 // inside the frame, centred on the axle

    // the bins: dividers from the floor slide up to BinTop; the last row's pins stand right above the dividers
    public const double BinFloor = -0.335, BinHeight = 0.30;
    public const double BinTop = BinFloor + BinHeight;
    public const double LastRowAboveBins = 0.004;                               // the last pins' centres above the dividers' tops
    public const double LastRowY = BinTop + LastRowAboveBins;
    public const double SlideHeight = 0.02;                                     // the floor slide (bar) under the bins
    public const double SlideBottom = BinFloor - SlideHeight;

    // the hopper above the first pin: a funnel, its neck one ball and a bit wide
    public const double NeckAboveFirstPin = 0.022;
    public const double NeckWidth = 0.0062, HopperHeight = 0.13, HopperTopWidth = 0.40;
    // the gate: a slide under the neck (the hopper's lowest ball rests on it); a released ball starts below it
    public const double GateBelowNeck = 0.0002, GateThickness = 0.001;
    public const double StartBelowNeck = GateBelowNeck + GateThickness + BallRadius;

    // the bead rail under the slide (Stichprobe): beads stacked in columns one bead wide. The rail is a magnifier: its
    // scale is stretched four times about n p, so a column is 0.05 of a bin (the step of a mean of 20 balls) and the
    // means' narrow bell (σ/√20 ≈ 0.45 bins at 16 rows) spreads over a few centimetres
    public const double BeadDiameter = 0.0026;
    public const double RailMagnification = 4;
    public const double RailHalfWidth = 0.235;
    public const double RailY = -0.475;                                         // the rail's top (the beads stand on it)
    public const double RailHeight = SlideBottom - 0.008 - RailY;              // room for the beads
    public static int RailMaxBeads => (int)Math.Floor(RailHeight / BeadDiameter);

    public const int MinRows = 4, MaxRows = 32;

    // hexagonal packing in a bin: layers of 4 and 3 balls, √3/2 d apart
    public static readonly double LayerHeight = BallDiameter * Math.Sqrt(3) / 2;
    public static int LayerSize(int layer) => layer % 2 == 0 ? 4 : 3;
    public static double LayerX(int layer, int i) => layer % 2 == 0 ? (i - 1.5) * BallDiameter : (i - 1.0) * BallDiameter;
    public static double LayerY(int layer) => BinFloor + BallRadius + layer * LayerHeight;
    public static int BinLayers => (int)Math.Floor((BinHeight - BallDiameter) / LayerHeight) + 1;
    public static int BinCapacity {
        get {
            int c = 0;
            for (int l = 0; l < BinLayers; l++) c += LayerSize(l);
            return c;
        }
    }

    // the pile's top for c balls in a bin (smoothed over the layers: 3.5 balls per layer; for scales and the curve)
    public static double PileTop(double count) =>
        count <= 0 ? BinFloor : BinFloor + BallDiameter * (1 - Math.Sqrt(3) / 2) + count * LayerHeight / 3.5;

    // the inverse: how many balls fill a bin up to y
    public static double CountAt(double y) => Math.Max(0, (y - BinFloor - BallDiameter * (1 - Math.Sqrt(3) / 2)) * 3.5 / LayerHeight);
}


// One board: n rows of pins in a triangle (row r has r + 1 pins), n + 1 bins, the hopper's neck above the first pin, the
// guide walls from the neck down to the outermost dividers. Row 0 is the top pin.
public sealed class GaltonBoard {
    public readonly int Rows;
    public readonly double FirstRowY;
    public readonly Vec2d Neck;                                                 // the neck's lower end, on the axis
    private List<Vec2d> hopperSlots;

    public GaltonBoard(int rows) {
        Rows = Math.Max(GaltonGeometry.MinRows, Math.Min(GaltonGeometry.MaxRows, rows));
        FirstRowY = GaltonGeometry.LastRowY + (Rows - 1) * GaltonGeometry.RowSpacing;
        Neck = new Vec2d(0, FirstRowY + GaltonGeometry.NeckAboveFirstPin);
    }

    public int Bins => Rows + 1;
    public double HopperTop => Neck.Y + GaltonGeometry.HopperHeight;
    public double StartY => Neck.Y - GaltonGeometry.StartBelowNeck;            // a released ball, under the gate

    public Vec2d Pin(int row, int j) => new Vec2d((j - row / 2.0) * GaltonGeometry.Spacing, FirstRowY - row * GaltonGeometry.RowSpacing);
    public double BinCentre(int k) => (k - Rows / 2.0) * GaltonGeometry.Spacing;
    // divider i: between bin i − 1 and bin i (i = 0 … n + 1); the inner ones stand under the last row's pins
    public double DividerX(int i) => (i - Rows / 2.0 - 0.5) * GaltonGeometry.Spacing;
    public int BinOf(double x) => Math.Max(0, Math.Min(Rows, (int)Math.Floor(x / GaltonGeometry.Spacing + Rows / 2.0 + 0.5)));

    // the guide walls: from the neck's edges to the outermost dividers' tops, one spacing outside the outermost pins
    public Vec2d WallTop(int side) => new Vec2d(side * GaltonGeometry.NeckWidth / 2, Neck.Y);
    public Vec2d WallBottom(int side) => new Vec2d(side * (Rows + 1) / 2.0 * GaltonGeometry.Spacing, GaltonGeometry.LastRowY);

    // the hopper's inner half width at height y
    public double HopperHalfWidth(double y) {
        double t = Math.Max(0, Math.Min(1, (y - Neck.Y) / GaltonGeometry.HopperHeight));
        return GaltonGeometry.NeckWidth / 2 + t * (GaltonGeometry.HopperTopWidth - GaltonGeometry.NeckWidth) / 2;
    }

    // places for the balls waiting in the hopper, a hexagonal heap from the neck up; the first `count` are filled
    // (lowest first, so the heap's top sinks as balls leave), ordered by height, then from the middle out
    public IReadOnlyList<Vec2d> HopperSlots {
        get {
            if (hopperSlots != null) return hopperSlots;
            hopperSlots = new List<Vec2d>();
            double d = GaltonGeometry.BallDiameter, r = GaltonGeometry.BallRadius;
            // the walls lean out by `slope` from the vertical: a ball touching one has its centre r / cos(slope) inside it,
            // measured across
            double slope = Math.Atan((GaltonGeometry.HopperTopWidth - GaltonGeometry.NeckWidth) / 2 / GaltonGeometry.HopperHeight);
            double inset = r / Math.Cos(slope);
            for (int row = 0; ; row++) {
                double y = Neck.Y + r + row * GaltonGeometry.LayerHeight;
                if (y + r > HopperTop) break;
                double half = HopperHalfWidth(y) - inset - 1e-6;
                double offset = row % 2 == 0 ? 0 : d / 2;
                var rowSlots = new List<Vec2d>();
                for (int m = -200; m <= 200; m++) {
                    double x = offset + m * d;
                    if (Math.Abs(x) <= half) rowSlots.Add(new Vec2d(x, y));
                }
                rowSlots.Sort((a, b) => Math.Abs(a.X).CompareTo(Math.Abs(b.X)));
                hopperSlots.AddRange(rowSlots);
            }
            return hopperSlots;
        }
    }

    // the most balls the bins take at this probability: the fullest bin's expected count plus 2.5 of its standard
    // deviations must fit (in hundreds, 100 … 3000)
    public static int MaxBalls(int rows, double p) {
        double pmax = 0;
        for (int k = 0; k <= rows; k++) pmax = Math.Max(pmax, BinomialProbability(rows, k, p));
        double capacity = GaltonGeometry.BinCapacity, z = 2.5;
        // N pmax + z √(N pmax q) = C  →  a quadratic in u = √N
        double a = pmax, b = z * Math.Sqrt(pmax * (1 - pmax)), u = (-b + Math.Sqrt(b * b + 4 * a * capacity)) / (2 * a);
        int n = (int)Math.Floor(u * u / 100) * 100;
        return Math.Max(100, Math.Min(3000, n));
    }


    // ---- the binomial distribution ----

    public static double LogFactorial(int n) {
        double s = 0;
        for (int i = 2; i <= n; i++) s += Math.Log(i);
        return s;
    }

    public static double Binomial(int n, int k) {
        if (k < 0 || k > n) return 0;
        return Math.Round(Math.Exp(LogFactorial(n) - LogFactorial(k) - LogFactorial(n - k)));
    }

    public static double BinomialProbability(int n, int k, double p) {
        if (k < 0 || k > n) return 0;
        if (p <= 0) return k == 0 ? 1 : 0;
        if (p >= 1) return k == n ? 1 : 0;
        return Math.Exp(LogFactorial(n) - LogFactorial(k) - LogFactorial(n - k) + k * Math.Log(p) + (n - k) * Math.Log(1 - p));
    }
}
