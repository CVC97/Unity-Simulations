using System;


// The liquid mirror (bucket_plan.md §3): light coming straight down (a collimated lamp above the axis) reflected at the
// computed surface. In the plane through the axis a ray at radius r meets the surface at height h(r) with slope
// m = dh/dr and leaves in the direction (−2m, 1 − m²) / (1 + m²), (radial, up). For the steady paraboloid,
// m = r ω²/g, every ray crosses the axis at f = g / (2ω²) above the vertex; during spin-up or spin-down the surface is
// no paraboloid and the focus is a blur. Heights above the bottom of the liquid, like BucketModel's.
public static class BucketOptics {
    // the reflected ray's direction in the plane through the axis (radial, up), for a surface of slope m
    public static void Reflected(double m, out double radial, out double up) {
        double q = 1 + m * m;
        radial = -2 * m / q;
        up = (1 - m * m) / q;
    }

    // Where a ray coming down at radius r (signed: the other side < 0), reflected at height h with slope m, passes the
    // height z (signed radius). False if it never reaches z (it leaves upwards and z is below, or the other way round).
    public static bool Crossing(double r, double h, double m, double z, out double at) {
        Reflected(m, out double radial, out double up);
        at = double.NaN;
        if (Math.Abs(up) < 1e-12) return false;
        double t = (z - h) / up;
        if (t < 0) return false;
        at = r + t * radial;
        return true;
    }

    // the vertex's focal height above the bottom: the surface's curvature at the axis, h ≈ h₀ + ω₀² r² / 2g, focuses at
    // h₀ + g / (2ω₀²); infinity while the liquid at the axis stands
    public static double FocalHeight(BucketModel model) {
        double w = model.CentreRate;
        if (Math.Abs(w) < 1e-3) return double.PositiveInfinity;
        return model.CentreHeight + model.Parameters.Gravity / (2 * w * w);
    }

    public struct Spot {
        public double Caught;           // share of the light coming down outside the screen's shadow that hits the screen
        public double RmsRadius;        // m, of the light on the screen
    }

    // The light on a screen of radius `screenRadius` at height `screenHeight`, centred on the axis: `rays` rings of
    // light between the screen's shadow and the wall, each with the power of its ring (∝ r dr), binned by the radius
    // where it meets the screen into `intensity` (per area, relative to the light coming down: 1 = as bright as the
    // lamp's own light, i.e. a flat mirror with the screen right on it). Light reflected a second time is ignored.
    public static Spot ScreenSpot(BucketModel model, double screenHeight, double screenRadius, int rays, double[] intensity) {
        var spot = new Spot();
        int bins = intensity?.Length ?? 0;
        if (bins > 0) Array.Clear(intensity, 0, bins);
        double inner = Math.Min(screenRadius, model.Radius), width = (model.Radius - inner) / rays;
        double total = 0, caught = 0, second = 0;
        for (int k = 0; k < rays; k++) {
            double r = inner + (k + 0.5) * width;
            double power = r * width;                                           // ∝ the ring's area
            total += power;
            if (!Crossing(r, model.HeightAt(r), model.SlopeAt(r), screenHeight, out double at)) continue;
            double rho = Math.Abs(at);
            if (rho > screenRadius) continue;
            caught += power;
            second += power * rho * rho;
            if (bins > 0) {
                int b = Math.Min((int)(rho / screenRadius * bins), bins - 1);
                intensity[b] += power;
            }
        }
        if (bins > 0) {
            double ring = screenRadius / bins;
            for (int b = 0; b < bins; b++) {
                double area = ((b + 1) * (b + 1) - b * b) * ring * ring / 2;   // ∫ r dr of the bin, like `power`
                intensity[b] /= area;
            }
        }
        spot.Caught = total > 0 ? caught / total : 0;
        spot.RmsRadius = caught > 0 ? Math.Sqrt(second / caught) : double.NaN;
        return spot;
    }
}
