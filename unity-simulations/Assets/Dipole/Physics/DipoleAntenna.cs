using System;
using System.Numerics;


// Hertzscher Dipol und Lecher-Leitung (dipole_plan.md §3): the fields of the transmitting antenna, exact for the usual
// thin-antenna assumption, near field included. SI units; complex amplitudes for the time dependence e^{−iωt} (the
// physical value is Re(F e^{−iωt})), so outgoing waves go as e^{+ikr}. Cylindrical coordinates about the antenna's axis:
// ρ from the axis, z along it from the feed point (the centre).
//
// Field lines: the fields are axisymmetric and transverse-magnetic (H only round the axis), and Ampère's law in free
// space, ∇ × H = ε₀ ∂E/∂t, gives E = ∇Ψ × φ̂ / ρ with the stream function Ψ = ρ H_φ / (−iωε₀). So E is tangent to
// the contour lines of Ψ in a meridian plane: the field lines are those contours, at equal steps of Ψ equal steps of
// flux (2π ε₀ ΔΨ through the surface of revolution between two of them). No integration, no seeds: the loops close and
// detach by themselves. The shader (Assets/Dipole/Shaders/DipoleField.shader) draws the contours of PsiNormalised.
public static class Radio {
    public const double C = 299792458.0;                        // m/s
    public const double Mu0 = 1.25663706212e-6;                 // H/m
    public static readonly double Eps0 = 1.0 / (Mu0 * C * C);   // F/m
    public static readonly double Eta0 = Mu0 * C;               // Ω, the impedance of free space (≈ 376.7)
    public const double KitFrequency = 434e6;                   // Hz, the ISM band the lecture kits use: λ ≈ 69 cm
}


public enum AntennaKind {
    Hertz,                                                      // a point dipole (short, with end capacities: uniform current)
    Linear,                                                     // a thin straight antenna with a sinusoidal current (λ/2: h = λ/4)
}


// the complex amplitudes at a point: E's two components, H round the axis, and the stream function
public struct Fields {
    public Complex ERho, EZ, HPhi, Psi;
}


public sealed class Antenna {
    public AntennaKind Kind;
    public double Frequency = Radio.KitFrequency;               // Hz
    public double HalfLength;                                   // m, the linear antenna's h (each rod); 0 for the Hertzian dipole
    // the drive's amplitude: Linear the current's maximum I_m (A; the current is I_m sin k(h − |z|), at the feed I_m sin kh);
    // Hertz the current moment I ℓ (A m), so the dipole moment is p₀ = i I ℓ / ω. Both: the current ∝ cos ωt.
    public double Drive = 1.0;

    public double Omega => 2 * Math.PI * Frequency;
    public double K => Omega / Radio.C;
    public double Wavelength => Radio.C / Frequency;


    public static Antenna HalfWave(double frequency, double radiatedPower) {
        var a = new Antenna { Kind = AntennaKind.Linear, Frequency = frequency, HalfLength = Radio.C / frequency / 4 };
        a.Drive = Math.Sqrt(2 * radiatedPower / a.RadiationResistance);
        return a;
    }

    public static Antenna Hertzian(double frequency, double radiatedPower) {
        var a = new Antenna { Kind = AntennaKind.Hertz, Frequency = frequency };
        a.Drive = Math.Sqrt(2 * radiatedPower / a.RadiationResistance);
        return a;
    }


    // P = ½ R |Drive|². Linear: the radiation resistance referred to I_m (Ω; 73.1 for λ/2), from the far-field pattern;
    // Hertz: η k² / 6π (Ω per m², referred to I ℓ), so a short dipole of length ℓ with a uniform current has 80 π² (ℓ/λ)².
    public double RadiationResistance {
        get {
            if (Kind == AntennaKind.Hertz) return Radio.Eta0 * K * K / (6 * Math.PI);
            // (η/2π) ∫₀^π [cos(kh cos θ) − cos kh]² / sin θ dθ, midpoint rule (the integrand → 0 at both ends)
            double kh = K * HalfLength, sum = 0;
            const int n = 20000;
            for (int i = 0; i < n; i++) {
                double theta = Math.PI * (i + 0.5) / n;
                double f = Math.Cos(kh * Math.Cos(theta)) - Math.Cos(kh);
                sum += f * f / Math.Sin(theta);
            }
            return Radio.Eta0 / (2 * Math.PI) * sum * Math.PI / n;
        }
    }

    public double RadiatedPower => 0.5 * RadiationResistance * Drive * Drive;

    // the stream function's amplitude far out on the equator: Ψ / PsiScale is the shader's Ψn, which oscillates
    // between −1 and 1 there (and as sin²θ, resp. the pattern, elsewhere)
    public double PsiScale {
        get {
            if (Kind == AntennaKind.Hertz) return Drive / Omega * K / (4 * Math.PI * Radio.Eps0);
            return Drive * (1 - Math.Cos(K * HalfLength)) / (2 * Math.PI * Omega * Radio.Eps0);
        }
    }

    // the far field's power pattern, normalised to 1 on the equator (θ from the axis)
    public double Pattern(double theta) {
        double s = Math.Sin(theta);
        if (Kind == AntennaKind.Hertz) return s * s;
        if (s < 1e-9) return 0;
        double kh = K * HalfLength;
        double f = (Math.Cos(kh * Math.Cos(theta)) - Math.Cos(kh)) / (s * (1 - Math.Cos(kh)));
        return f * f;
    }


    // the exact complex amplitudes at (ρ, z), ρ > 0
    public Fields At(double rho, double z) {
        double k = K;
        var i = Complex.ImaginaryOne;
        var f = new Fields();
        if (Kind == AntennaKind.Hertz) {
            Complex p0 = i * Drive / Omega;
            double r = Math.Sqrt(rho * rho + z * z);
            double sin = rho / r, cos = z / r;
            Complex e = Complex.Exp(i * k * r);
            Complex scale = p0 / (4 * Math.PI * Radio.Eps0);
            Complex er = scale * 2 * cos * (1 / (r * r * r) - i * k / (r * r)) * e;
            Complex et = scale * sin * (1 / (r * r * r) - i * k / (r * r) - k * k / r) * e;
            f.ERho = er * sin + et * cos;
            f.EZ = er * cos - et * sin;
            f.HPhi = -i * Omega * p0 / (4 * Math.PI) * sin * (1 / (r * r) - i * k / r) * e;
            f.Psi = scale * sin * sin * (1 / r - i * k) * e;
            return f;
        }
        // Schelkunoff's closed form: R₁, R₂ to the rods' ends, r to the feed (King, Balanis ch. 8)
        double h = HalfLength;
        double r0 = Math.Sqrt(rho * rho + z * z);
        double r1 = Math.Sqrt(rho * rho + (z - h) * (z - h));
        double r2 = Math.Sqrt(rho * rho + (z + h) * (z + h));
        Complex e0 = Complex.Exp(i * k * r0), e1 = Complex.Exp(i * k * r1), e2 = Complex.Exp(i * k * r2);
        double ckh = Math.Cos(k * h);
        Complex psiScale = Drive / (4 * Math.PI * Omega * Radio.Eps0);
        f.Psi = psiScale * (e1 + e2 - 2 * ckh * e0);
        f.HPhi = -i * Omega * Radio.Eps0 * f.Psi / rho;
        f.EZ = psiScale * i * k * (e1 / r1 + e2 / r2 - 2 * ckh * e0 / r0);
        f.ERho = -psiScale * i * k / rho * ((z - h) * e1 / r1 + (z + h) * e2 / r2 - 2 * ckh * z * e0 / r0);
        return f;
    }

    // the current along the antenna (linear) at z, its amplitude; for checks (Ampère next to the wire)
    public double CurrentAt(double z) => Kind == AntennaKind.Linear ? Drive * Math.Sin(K * (HalfLength - Math.Abs(z))) : 0;


    // ---- time domain, as the shader draws it ----

    // Ψ / PsiScale at time τ (in cycles of the transmitter), with the transmitter switched by `envelope`. The Hertzian
    // dipole exactly (a point dipole with any p(t): Ψ = sin²θ [p(t_r)/r + ṗ(t_r)/c] / 4πε₀, t_r = t − r/c, here
    // p ∝ A(τ) sin 2πτ); the linear antenna by its three contributions (the feed and the two ends), each with its own
    // retarded switching, the ends' a further h/c later: exact in the steady state, a model while it switches.
    public double PsiNormalised(double rho, double z, double tau, Envelope envelope) {
        double lambda = Wavelength, k = K;
        if (Kind == AntennaKind.Hertz) {
            double r = Math.Sqrt(rho * rho + z * z);
            double sin2 = rho * rho / (r * r);
            double t = tau - r / lambda;
            double a = envelope.Level(t), da = envelope.Slope(t);
            double q = a * Math.Sin(2 * Math.PI * t);
            double dq = da * Math.Sin(2 * Math.PI * t) + 2 * Math.PI * a * Math.Cos(2 * Math.PI * t);
            return sin2 * (q / (k * r) + dq / (2 * Math.PI));
        }
        double h = HalfLength;
        double r0 = Math.Sqrt(rho * rho + z * z);
        double r1 = Math.Sqrt(rho * rho + (z - h) * (z - h));
        double r2 = Math.Sqrt(rho * rho + (z + h) * (z + h));
        double ckh = Math.Cos(k * h);
        double Term(double r, double delay) => envelope.Level(tau - delay - r / lambda) * Math.Cos(2 * Math.PI * (r / lambda - tau));
        return (Term(r1, h / lambda) + Term(r2, h / lambda) - 2 * ckh * Term(r0, 0)) / (2 * (1 - ckh));
    }
}


// The transmitter's switching, in cycles: a level that starts at `Initial` (0 or 1) and steps by ±1 at each event,
// each step a smoothstep over `Ramp` cycles (so p(t) and its derivative stay continuous). The shader gets the same as
// uniforms (the last four events; older ones are folded into Initial once their front has left the picture).
public sealed class Envelope {
    public double Initial = 1;
    public double Ramp = 1;
    public readonly double[] Times = new double[4];
    public readonly double[] Steps = new double[4];             // +1 on, −1 off, 0 unused
    public int Count;

    public static double Smooth(double x) => x <= 0 ? 0 : x >= 1 ? 1 : x * x * (3 - 2 * x);
    public static double SmoothSlope(double x) => x <= 0 || x >= 1 ? 0 : 6 * x * (1 - x);

    public double Level(double tau) {
        double a = Initial;
        for (int i = 0; i < Count; i++) a += Steps[i] * Smooth((tau - Times[i]) / Ramp);
        return a;
    }

    public double Slope(double tau) {
        double d = 0;
        for (int i = 0; i < Count; i++) d += Steps[i] * SmoothSlope((tau - Times[i]) / Ramp) / Ramp;
        return d;
    }

    // the level the transmitter is heading to (after the last event's ramp)
    public double Final {
        get {
            double a = Initial;
            for (int i = 0; i < Count; i++) a += Steps[i];
            return a;
        }
    }

    public void Reset(bool on) {
        Initial = on ? 1 : 0;
        Count = 0;
        Array.Clear(Times, 0, Times.Length);
        Array.Clear(Steps, 0, Steps.Length);
    }

    // switch on or off at τ (ignored if it is already heading there); the oldest event is folded in when four are kept
    public void Switch(bool on, double tau) {
        double target = on ? 1 : 0;
        if (Math.Abs(Final - target) < 1e-9) return;
        if (Count == Times.Length) Fold(0);
        Times[Count] = tau;
        Steps[Count] = target - Final;
        Count++;
    }

    // events whose ramp ended more than `age` cycles before τ no longer matter within `age` wavelengths: fold them in
    public void Prune(double tau, double age) {
        while (Count > 0 && tau - Times[0] - Ramp > age) Fold(0);
    }

    // shift the time origin by whole cycles (keeps float precision in the shader; sin and cos are unchanged)
    public void Shift(double cycles) {
        for (int i = 0; i < Count; i++) Times[i] -= cycles;
    }

    private void Fold(int index) {
        Initial += Steps[index];
        for (int i = index; i < Count - 1; i++) {
            Times[i] = Times[i + 1];
            Steps[i] = Steps[i + 1];
        }
        Count--;
        Times[Count] = 0;
        Steps[Count] = 0;
    }
}
