using System;


// The estimated apparatus and the constants of the model (bucket_plan.md §2, §3). Lengths in m, rates in rad/s.
public class BucketParameters {
    public double Radius = 0.10;                    // inside the glass
    public double FillDepth = 0.12;                 // the liquid at rest
    public double Viscosity = 1.0e-6;               // m²/s: the liquid is water
    public double? RadialViscosity = null;          // the radial diffusion's (null: Viscosity; 0: Wedemeyer's inviscid interior)
    public double Gravity = 9.81;
    public int Intervals = 160;                     // radial grid: nodes r_i = i R / Intervals, i = 0 … Intervals
    public double MotorTime = 0.4;                  // s: the motor's speed control (first order) …
    public double MotorMaxAcceleration = 3.0;       // … and its ramp, rad/s² (≈ 29 rpm per second; no sloshing)
    public double MaxRate = 180 * Math.PI / 30;     // the slider's end: 180 rpm (the centre runs dry at ≈ 207)
    public double MinReferenceRate = 0.05;          // rad/s: the boundary layer's rate never below this
    public double FloatRadius = 0.015;              // the float at the centre

    // Radial transport in the bottom boundary layer, per unit length of circumference: k √(ν/Ω) · (relative swirl).
    // k from the exact similarity solutions of a rotating flow over a disc (in units √(νΩ) of their axial velocity, / 2):
    // the disc turning under liquid at rest (von Kármán, spin-up from rest) 0.886 / 2, a small difference (linear
    // Ekman layer) 1 / 2, liquid turning over a disc at rest (Bödewadt, spin-down to rest) 1.349 / 2.
    public double KarmanTransport = 0.443;
    public double EkmanTransport = 0.5;
    public double BoedewadtTransport = 0.675;
}


// Newton's bucket: a cylinder of liquid on a turntable, its swirl and its free surface (bucket_plan.md §3).
//
// The flow is axisymmetric; the state is the angular velocity ω(r) of the liquid on a radial grid, plus the bucket's
// rate and angle (the motor sets them). The liquid does not spin up by viscous diffusion from the wall (R²/ν ≈ 3 h) but
// through the boundary layer on the bottom (Greenspan & Howard 1963): where the liquid lags the bottom, the layer flings
// it outwards and draws the interior inwards; the interior, inviscid and in Taylor columns, carries its angular
// momentum Γ = r²ω with that radial flow (Wedemeyer 1964). With the transport k √(ν/Ω) r (ω − Ω_b) of the layer, mass
// balance through a cylinder of radius r gives the interior's radial velocity
//     u(r) = k √(ν/Ω_ref) r (ω − Ω_b) / h(r),          ∂Γ/∂t + u ∂Γ/∂r = 0,
// with the local depth h(r) and Ω_ref the faster of liquid and bottom. A small change relaxes with the Greenspan–Howard
// time H / √(νΩ) (≈ 40 s at 90 rpm); a spin-up from rest sends a front in from the wall, the core at rest shrinking
// as e^(−t/τ). Radial viscous diffusion with the no-slip wall smooths the front (and is all there is at the wall).
// Spin-down (the bucket stopped) is the same model; it is less exact there (the layer under liquid turning over a
// standing bottom is unstable in reality), so the page says the times are "about".
//
// The surface: the swirl changes slowly against surface waves (√(gH) ≈ 1 m/s crosses the bucket in 0.1 s, against
// tens of seconds), so the surface is in equilibrium with the momentary profile, dh/dr = r ω² / g, its level fixed by
// the volume. Integrated in s = r² (dh/ds = ω²/2g), so a solid body gives the paraboloid exactly.
//
// Numerics: semi-Lagrangian transport of Γ (cubic interpolation of ω, clipped to its interval, the characteristic's
// foot by the midpoint rule), then explicit diffusion of ω in the conservative form ∂ω/∂t = ν r⁻³ ∂_r(r³ ∂_r ω). The step is free
// up to ≈ 0.05 s (the diffusion's limit at the axis, sub-stepped beyond).
public class BucketModel {
    public enum Stage { Rest, SpinUp, Rigid, SpinDown }

    public readonly BucketParameters Parameters;
    private readonly int n;
    private readonly double dr, radius;
    private readonly double[] r, omega, next, height, sum, slope, u, cellR3;

    public double Time { get; private set; }
    public double BucketRate { get; private set; }                              // rad/s, counter-clockwise from above
    public double BucketAngle { get; private set; }                             // rad
    public double CommandRate { get; set; }                                     // the motor's set point
    public double FloatAngle { get; private set; }                              // the float at the centre, rad
    public bool Dry { get; private set; }                                       // the centre ran dry (not on the slider)
    private double centreHeight;

    public BucketModel(BucketParameters parameters = null) {
        Parameters = parameters ?? new BucketParameters();
        n = Parameters.Intervals;
        radius = Parameters.Radius;
        dr = radius / n;
        r = new double[n + 1];
        omega = new double[n + 1];
        next = new double[n + 1];
        height = new double[n + 1];
        sum = new double[n + 1];
        slope = new double[n + 1];
        u = new double[n + 1];
        cellR3 = new double[n + 1];
        for (int i = 0; i <= n; i++) r[i] = i * dr;
        // ∫ r³ dr over each node's cell (the weight of ω in the angular momentum, uniform depth)
        for (int i = 0; i <= n; i++) {
            double lo = Math.Max(0, r[i] - dr / 2), hi = Math.Min(radius, r[i] + dr / 2);
            cellR3[i] = (Math.Pow(hi, 4) - Math.Pow(lo, 4)) / 4;
        }
        SetRest();
    }


    // ---- states ----

    public void SetRest() => SetRigid(0);

    // liquid and bucket turning together at `rate` (a settled start)
    public void SetRigid(double rate) {
        for (int i = 0; i <= n; i++) omega[i] = rate;
        BucketRate = CommandRate = rate;
        BucketAngle = FloatAngle = 0;
        Time = 0;
        UpdateSurface();
    }

    // the clocks back to zero, the state kept
    public void Restart() {
        Time = 0;
        BucketAngle = FloatAngle = 0;
    }


    // ---- the profile ----

    public int Intervals => n;
    public double Radius => radius;
    public double NodeRadius(int i) => r[i];
    public double NodeRate(int i) => omega[i];
    public double NodeHeight(int i) => height[i];                               // above the bottom

    public double RateAt(double x) {
        x = Clamp(Math.Abs(x), 0, radius);
        int i = Math.Min((int)(x / dr), n - 1);
        double f = (x - r[i]) / dr;
        return omega[i] + f * (omega[i + 1] - omega[i]);
    }

    // the surface's height above the bottom, linear in r² between nodes (exact for a solid body)
    public double HeightAt(double x) {
        x = Clamp(Math.Abs(x), 0, radius);
        int i = Math.Min((int)(x / dr), n - 1);
        double s0 = r[i] * r[i], s1 = r[i + 1] * r[i + 1];
        double f = (x * x - s0) / (s1 - s0);
        return height[i] + f * (height[i + 1] - height[i]);
    }

    // dh/dr at radius x (the pressure balance with the local rate); for x < 0 the slope on the other side
    public double SlopeAt(double x) {
        double w = RateAt(x);
        return x * w * w / Parameters.Gravity;
    }

    // the interior's radial velocity, m/s (< 0: inwards)
    public double RadialVelocityAt(double x) => Math.Sign(x) * RadialVelocity(Math.Abs(x), RateAt(x), HeightAt(x));

    // the azimuthal shear r dω/dr, 1/s
    public double ShearAt(double x) {
        x = Clamp(Math.Abs(x), 0, radius);
        int i = Math.Min((int)(x / dr), n - 1);
        return x * (omega[i + 1] - omega[i]) / dr;
    }

    public double CentreRate => omega[0];
    public double CentreHeight => centreHeight;
    public double RimHeight => height[n];

    // the float at the centre turns with the liquid under it (r³-weighted, as its moment of inertia)
    public double FloatRate {
        get {
            double w = 0, total = 0;
            for (int i = 0; i <= n && r[i] <= Parameters.FloatRadius; i++) { w += cellR3[i] * omega[i]; total += cellR3[i]; }
            return w / total;
        }
    }

    // the largest |ω − Ω_b| (zero for a solid body)
    public double MaxRelativeRate {
        get {
            double m = 0;
            for (int i = 0; i <= n; i++) m = Math.Max(m, Math.Abs(omega[i] - BucketRate));
            return m;
        }
    }

    public double MaxRate {
        get {
            double m = Math.Abs(BucketRate);
            for (int i = 0; i <= n; i++) m = Math.Max(m, Math.Abs(omega[i]));
            return m;
        }
    }

    // the liquid's volume, m³ (trapezoid in r², the surface's own quadrature)
    public double Volume {
        get {
            double v = 0;
            for (int i = 0; i < n; i++) v += (r[i + 1] * r[i + 1] - r[i] * r[i]) * (height[i] + height[i + 1]) / 2;
            return Math.PI * v;
        }
    }

    // the liquid's angular momentum per density, m⁵/s: ∫ ω r² dV
    public double AngularMomentum {
        get {
            double l = 0;
            for (int i = 0; i < n; i++) {
                double a = r[i] * r[i] * r[i] * height[i] * omega[i], b = r[i + 1] * r[i + 1] * r[i + 1] * height[i + 1] * omega[i + 1];
                l += dr * (a + b) / 2;
            }
            return 2 * Math.PI * l;
        }
    }

    public Stage CurrentStage {
        get {
            double bucket = Math.Abs(BucketRate), command = Math.Abs(CommandRate), maxRel = MaxRelativeRate;
            if (bucket < 1e-3 && command < 1e-3) return MaxRate > 0.05 ? Stage.SpinDown : Stage.Rest;
            if (command < 1e-3) return Stage.SpinDown;                         // braking
            return maxRel < 0.02 * Math.Max(bucket, command) && Math.Abs(CommandRate - BucketRate) < 1e-3 ? Stage.Rigid : Stage.SpinUp;
        }
    }

    // the steady paraboloid at the bucket's rate: its centre this far below the rest level, its rim as far above
    public double IdealDrop(double rate) => rate * rate * radius * radius / (4 * Parameters.Gravity);


    // ---- time ----

    public void Step(double dt) {
        if (dt <= 0) return;
        BucketParameters p = Parameters;

        // the motor: first order towards its set point, at most its ramp
        double command = Clamp(CommandRate, -p.MaxRate, p.MaxRate);
        double before = BucketRate;
        double change = (command - BucketRate) * (1 - Math.Exp(-dt / p.MotorTime));
        double limit = p.MotorMaxAcceleration * dt;
        BucketRate += Clamp(change, -limit, limit);
        if (Math.Abs(command - BucketRate) < 1e-6) BucketRate = command;       // the controller's dead band
        BucketAngle += 0.5 * (before + BucketRate) * dt;

        Transport(dt);

        // viscous diffusion, sub-stepped below its limit at the axis (dr² / 8ν)
        double nu = p.RadialViscosity ?? p.Viscosity;
        if (nu > 0) {
            int sub = Math.Max(1, (int)Math.Ceiling(dt / (0.8 * dr * dr / (8 * nu))));
            for (int k = 0; k < sub; k++) Diffuse(dt / sub, nu);
        }
        omega[n] = BucketRate;                                                  // no slip at the wall

        double floatBefore = FloatRate;
        UpdateSurface();
        FloatAngle += 0.5 * (floatBefore + FloatRate) * dt;
        Time += dt;
    }

    // u(x) for a rate w and depth h at radius x (x ≥ 0)
    private double RadialVelocity(double x, double w, double depth) {
        BucketParameters p = Parameters;
        double reference = Math.Max(Math.Max(Math.Abs(w), Math.Abs(BucketRate)), p.MinReferenceRate);
        double s = Clamp((w - BucketRate) / reference, -1, 1);                  // −1: bottom turning under still liquid
        double a = (p.BoedewadtTransport - p.KarmanTransport) / 2;
        double b = (p.BoedewadtTransport + p.KarmanTransport) / 2 - p.EkmanTransport;
        double k = p.EkmanTransport + a * s + b * s * s;
        return k * Math.Sqrt(p.Viscosity / reference) * x * (w - BucketRate) / Math.Max(depth, 0.005);
    }

    // Γ = r²ω along the characteristics dr/dt = u (the surface and u from the start of the step)
    private void Transport(double dt) {
        for (int i = 0; i <= n; i++) u[i] = RadialVelocity(r[i], omega[i], height[i]);
        CentredSlopes();
        for (int i = 1; i < n; i++) {
            double mid = r[i] - 0.5 * dt * u[i];
            double foot = r[i] - dt * Linear(u, mid);
            if (foot >= radius) { next[i] = BucketRate; continue; }             // from the wall's layer: its rate
            foot = Math.Max(foot, 0);
            next[i] = Cubic(foot) * foot * foot / (r[i] * r[i]);
        }
        // at the axis u = a r: ω(0) changes as e^(−2a dt) (Γ conserved while the ring shrinks or grows)
        double a0 = RadialVelocity(1, omega[0], height[0]);
        next[0] = omega[0] * Math.Exp(-2 * a0 * dt);
        next[n] = BucketRate;
        Array.Copy(next, omega, n + 1);
    }

    // ∂ω/∂t = ν r⁻³ ∂_r(r³ ∂_r ω): cell fluxes r³ ∂ω/∂r at the half nodes, none through the axis
    private void Diffuse(double dt, double nu) {
        omega[n] = BucketRate;
        double fluxBelow = 0;
        for (int i = 0; i < n; i++) {
            double rh = r[i] + dr / 2;
            double fluxAbove = rh * rh * rh * (omega[i + 1] - omega[i]) / dr;
            next[i] = omega[i] + nu * dt * (fluxAbove - fluxBelow) / cellR3[i];
            fluxBelow = fluxAbove;
        }
        for (int i = 0; i < n; i++) omega[i] = next[i];
    }

    // dh/ds = ω²/2g (s = r²), the level from the volume
    private void UpdateSurface() {
        double g = Parameters.Gravity;
        sum[0] = 0;
        for (int i = 0; i < n; i++) {
            double ds = r[i + 1] * r[i + 1] - r[i] * r[i];
            sum[i + 1] = sum[i] + ds * (omega[i] * omega[i] + omega[i + 1] * omega[i + 1]) / (4 * g);
        }
        double mean = 0;
        for (int i = 0; i < n; i++) mean += (r[i + 1] * r[i + 1] - r[i] * r[i]) * (sum[i] + sum[i + 1]) / 2;
        mean /= radius * radius;
        centreHeight = Parameters.FillDepth - mean;
        Dry = centreHeight < 0;
        for (int i = 0; i <= n; i++) height[i] = centreHeight + sum[i];
    }


    // ---- interpolation on the grid ----

    private double Linear(double[] values, double x) {
        x = Clamp(x, 0, radius);
        int i = Math.Min((int)(x / dr), n - 1);
        double f = (x - r[i]) / dr;
        return values[i] + f * (values[i + 1] - values[i]);
    }

    // centred slopes (Catmull–Rom); ω is even in r, so its slope at the axis is 0. No limiter on the slopes (Fritsch–
    // Carlson's flattened the spin-up front's kink and made the front lag, step by step); Cubic clips to the interval's
    // ends instead, which keeps the interpolation free of new extrema
    private void CentredSlopes() {
        slope[0] = 0;
        for (int i = 1; i < n; i++) slope[i] = (omega[i + 1] - omega[i - 1]) / (2 * dr);
        slope[n] = (omega[n] - omega[n - 1]) / dr;
    }

    private double Cubic(double x) {
        int i = Math.Min((int)(x / dr), n - 1);
        double t = (x - r[i]) / dr, t2 = t * t, t3 = t2 * t;
        double value = (2 * t3 - 3 * t2 + 1) * omega[i] + (t3 - 2 * t2 + t) * dr * slope[i]
                     + (-2 * t3 + 3 * t2) * omega[i + 1] + (t3 - t2) * dr * slope[i + 1];
        return Clamp(value, Math.Min(omega[i], omega[i + 1]), Math.Max(omega[i], omega[i + 1]));
    }

    private static double Clamp(double x, double lo, double hi) => x < lo ? lo : x > hi ? hi : x;
}
