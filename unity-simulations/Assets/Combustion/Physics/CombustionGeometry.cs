using System;


// The single-cylinder four-stroke engine's mechanism (estimated, roadmap_plans/combustion_plan.md §2): an optical
// research engine with a glass cylinder, bore 80 mm, stroke 88 mm (442 cm³), a slider crank, two overhead valves
// worked by push rods and rockers from a camshaft at half crank speed. The head (and the glass with it) is raised or
// lowered to set the compression ratio, as on the classic variable-compression test engines, so one apparatus covers
// petrol and diesel ratios. Lengths in m, heights above the floor.
//
// Crank angle θ (rad, unwrapped), cycle angle φ = θ mod 4π: φ = 0 is the top dead centre at the start of the intake
// stroke, so the strokes are intake 0…π, compression π…2π, power 2π…3π, exhaust 3π…4π; the firing TDC is φ = 2π.
// The crank pin is at the top at θ = 0 and moves towards +x as θ grows. Pin offset from TDC (crank r, rod l):
//     u(θ) = r cos θ + √(l² − r² sin² θ) − l          (u(0) = r, u(π) = −r)
//     V(θ) = V_c + A (r − u(θ)),   V_c = V_d / (ε − 1)
public class CombustionGeometry {
    public double Bore = 0.080;
    public double Stroke = 0.088;
    public double RodLength = 0.145;
    public double CompressionRatio = 10;                                        // ε, 6 … 22

    public double CrankAxisHeight = 0.20;                                       // crankshaft above the floor (flywheel Ø 36 cm)
    public double CompressionHeight = 0.034;                                    // piston pin below the piston's top
    public double PistonLength = 0.064;

    // valves (Ø, max lift), timing in degrees of the cycle angle; intake at the back (+z), exhaust in front (−z)
    public double IntakeDiameter = 0.032, ExhaustDiameter = 0.028;
    public double IntakeMaxLift = 0.0085, ExhaustMaxLift = 0.008;
    public double IntakeOpensDeg = -12, IntakeClosesDeg = 228;                 // 12° before TDC, 48° after BDC
    public double ExhaustOpensDeg = 490, ExhaustClosesDeg = 735;               // 50° before BDC, 15° after TDC
    public double PortShare = 0.85;                                             // port throat Ø / valve Ø
    public double RockerRatio = 1.15;                                           // valve lift / push-rod lift

    // positions in the head (x, z): valves on the z axis, spark plug on the left, injector in the middle
    public double ValveOffset = 0.018;                                          // |z| of both valves
    public double SparkPlugX = -0.022;
    public double InjectorX = 0.0;


    public double CrankRadius => Stroke / 2;
    public double Area => Math.PI * Bore * Bore / 4;
    public double Displacement => Area * Stroke;                               // V_d, m³
    public double ClearanceVolume => Displacement / (CompressionRatio - 1);    // V_c
    public double ClearanceHeight => ClearanceVolume / Area;                   // flat head, flat piston
    public double MaxVolume => ClearanceVolume + Displacement;
    public double MaxVolumeAt(double compressionRatio) => Displacement / (compressionRatio - 1) + Displacement;


    // ---- kinematics ----

    public double PinOffset(double theta) {
        double r = CrankRadius, s = r * Math.Sin(theta);
        return r * Math.Cos(theta) + Math.Sqrt(RodLength * RodLength - s * s) - RodLength;
    }

    public double PinOffsetDerivative(double theta) {
        double r = CrankRadius, sin = Math.Sin(theta), cos = Math.Cos(theta), s = r * sin;
        return -r * sin - r * r * sin * cos / Math.Sqrt(RodLength * RodLength - s * s);
    }

    public double Volume(double theta) => ClearanceVolume + Area * (CrankRadius - PinOffset(theta));
    public double VolumeDerivative(double theta) => -Area * PinOffsetDerivative(theta);    // dV/dθ

    // the cycle angle 0 … 4π of an unwrapped crank angle
    public static double CycleAngle(double theta) {
        double c = theta % (4 * Math.PI);
        return c < 0 ? c + 4 * Math.PI : c;
    }


    // ---- valves ----

    // lift of a valve at cycle angle φ (rad): a smooth sin² hump between opening and closing, wrapping over 720°
    public static double Lift(double phi, double opensDeg, double closesDeg, double maxLift) {
        double deg = phi * 180 / Math.PI;
        double duration = closesDeg - opensDeg;
        double d = (deg - opensDeg) % 720;
        if (d < 0) d += 720;
        if (d >= duration) return 0;
        double s = Math.Sin(Math.PI * d / duration);
        return maxLift * s * s;
    }

    public double IntakeLift(double phi) => Lift(phi, IntakeOpensDeg, IntakeClosesDeg, IntakeMaxLift);
    public double ExhaustLift(double phi) => Lift(phi, ExhaustOpensDeg, ExhaustClosesDeg, ExhaustMaxLift);

    // geometric flow area: the curtain π D L, at most the port's throat
    public double FlowArea(double lift, double diameter) {
        double port = Math.PI / 4 * (PortShare * diameter) * (PortShare * diameter);
        return Math.Min(Math.PI * diameter * lift, port);
    }

    public double IntakeArea(double phi) => FlowArea(IntakeLift(phi), IntakeDiameter);
    public double ExhaustArea(double phi) => FlowArea(ExhaustLift(phi), ExhaustDiameter);


    // ---- heights above the floor (m), for placing the parts ----

    public double PistonPinHeight(double theta) => CrankAxisHeight + RodLength + PinOffset(theta);
    public double PistonTopHeight(double theta) => PistonPinHeight(theta) + CompressionHeight;
    public double PistonTopAtTdc => CrankAxisHeight + RodLength + CrankRadius + CompressionHeight;
    public double PistonBottomLowest => PistonTopAtTdc - Stroke - PistonLength;
    // the head's face: the clearance above the piston at TDC; it moves with the compression ratio
    public double HeadFaceHeight => PistonTopAtTdc + ClearanceHeight;
    public double HeadFaceHeightAt(double compressionRatio) =>
        PistonTopAtTdc + Displacement / (compressionRatio - 1) / Area;
}
