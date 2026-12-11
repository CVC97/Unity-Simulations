using System;


// The magnet's field (cloud_chamber_plan.md §3, Field): a block magnet under the plate, magnetised vertically, whose
// field is that of two charged sheets at its pole faces (±M, the usual closed form for a rectangle): per sheet in the
// plane y0 over x' ∈ [x1, x2], z' ∈ [z1, z2], with X = x − x', Y = y − y0, Z = z − z', R = |(X, Y, Z)|,
//   F_x = [[ −ln(Z + R) ]],  F_y = [[ atan(X Z / (Y R)) ]],  F_z = [[ −ln(X + R) ]]
// taken between the corners, and B = B_r/4π (F_top − F_bottom). The strength is set as the vertical field at the
// source (in the middle of the layer): the map keeps its shape, positive = up. Or a uniform vertical field (the tests;
// an idealisation).
public sealed class CloudField {
    private readonly bool uniform;
    private readonly double strength;                                           // T: at the source (map) or everywhere (uniform)
    private readonly double scale;                                              // B_r/4π that gives `strength` at the source
    private readonly Vec3d centre;
    private readonly double half, top, bottom;

    public static readonly CloudField None = new CloudField(0, true);

    public static CloudField Uniform(double tesla) => new CloudField(tesla, true);

    // the block magnet under the source; `tesla` the vertical field at the source's place
    public static CloudField Magnet(double tesla) => new CloudField(tesla, false);

    private CloudField(double tesla, bool isUniform) {
        uniform = isUniform;
        strength = tesla;
        centre = CloudGeometry.MagnetCentre;
        half = CloudGeometry.MagnetHalf;
        top = -CloudGeometry.MagnetDepth;
        bottom = top - CloudGeometry.MagnetHeight;
        if (!uniform) {
            Vec3d unit = Raw(CloudGeometry.SourcePosition, 1.0);
            scale = Math.Abs(unit.Y) > 0 ? tesla / unit.Y : 0;
        }
    }

    public double Strength => strength;
    public bool IsUniform => uniform;
    public bool IsZero => strength == 0;

    // B at p (T)
    public Vec3d At(Vec3d p) {
        if (strength == 0) return default;
        if (uniform) return new Vec3d(0, strength, 0);
        return Raw(p, scale);
    }

    private Vec3d Raw(Vec3d p, double factor) {
        Vec3d upper = Sheet(p, top), lower = Sheet(p, bottom);
        return (upper - lower) * factor;
    }

    // the field of the unit-charged rectangle at height y0 (without the 1/4π, which is in `scale`)
    private Vec3d Sheet(Vec3d p, double y0) {
        double y = p.Y - y0;
        double fx = 0, fy = 0, fz = 0;
        for (int i = 0; i < 2; i++) {
            double x = p.X - (centre.X + (i == 0 ? half : -half));           // X at x' = x2, then x1
            double si = i == 0 ? -1 : 1;                                        // [[ ]] = G(x − x1) − G(x − x2)
            for (int j = 0; j < 2; j++) {
                double z = p.Z - (centre.Z + (j == 0 ? half : -half));
                double sj = j == 0 ? -1 : 1;
                double r = Math.Sqrt(x * x + y * y + z * z);
                double s = si * sj;
                fy += s * Math.Atan(x * z / (y * r));
                fx -= s * Math.Log(z + r);
                fz -= s * Math.Log(x + r);
            }
        }
        return new Vec3d(fx, fy, fz);
    }

    // the field of the same sheets by brute-force integration (the tests)
    public Vec3d Integrated(Vec3d p, int n) {
        if (uniform) return At(p);
        Vec3d sum = default;
        double cell = 2 * half / n;
        foreach ((double y0, double sign) in new[] { (top, 1.0), (bottom, -1.0) }) {
            for (int i = 0; i < n; i++) {
                for (int j = 0; j < n; j++) {
                    var q = new Vec3d(centre.X - half + (i + 0.5) * cell, y0, centre.Z - half + (j + 0.5) * cell);
                    Vec3d d = p - q;
                    double r = d.Length;
                    sum = sum + d * (sign * cell * cell / (r * r * r));
                }
            }
        }
        return sum * scale;
    }
}
