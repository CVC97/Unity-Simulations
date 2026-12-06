using System;
using System.Numerics;


// A complex vector (amplitudes of the three components).
public struct CVec3 {
    public Complex X, Y, Z;

    public CVec3(Complex x, Complex y, Complex z) { X = x; Y = y; Z = z; }

    public static CVec3 operator +(CVec3 a, CVec3 b) => new CVec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static CVec3 operator *(double s, CVec3 a) => new CVec3(s * a.X, s * a.Y, s * a.Z);
    public Complex Dot(double x, double y, double z) => X * x + Y * y + Z * z;
    public double Magnitude => Math.Sqrt(X.Magnitude * X.Magnitude + Y.Magnitude * Y.Magnitude + Z.Magnitude * Z.Magnitude);
}


// The bench (dipole_plan.md §2–3) in a right-handed frame: x along the line of sight from the transmitter, y up (the
// transmitter's axis), z across; the transmitter's feed at the origin. The reflector is an infinite conducting plane at
// x = d, perpendicular to x (exact for a large plate far from its edges): its image is a dipole at x = 2d with the
// opposite current, and behind the plate there is no field. Receivers don't disturb the field (the page says so).
public sealed class DipoleBench {
    public Antenna Transmitter = Antenna.HalfWave(Radio.KitFrequency, 0.5);
    public bool Reflector;
    public double ReflectorDistance = 1.4;                      // m, transmitter → plate

    public int SourceCount => Reflector ? 2 : 1;
    public double SourceX(int index) => index == 0 ? 0 : 2 * ReflectorDistance;
    public double SourceSign(int index) => index == 0 ? 1 : -1;

    // the field of one source at (x, y, z); zero behind the plate
    public CVec3 E(int source, double x, double y, double z) {
        if (Reflector && x >= ReflectorDistance) return default;
        double dx = x - SourceX(source);
        double rho = Math.Max(1e-6, Math.Sqrt(dx * dx + z * z));
        Fields f = Transmitter.At(rho, y);
        double s = SourceSign(source);
        return new CVec3(s * f.ERho * dx / rho, s * f.EZ, s * f.ERho * z / rho);
    }

    public CVec3 E(double x, double y, double z) {
        CVec3 sum = E(0, x, y, z);
        if (Reflector) sum += E(1, x, y, z);
        return sum;
    }

    // a receiving dipole's open-circuit voltage from one source: ∫ E · û w(s) ds over the rods, w the receiver's own
    // current shape normalised at its feed (the induced-EMF method; its "effective length" λ/π for λ/2 far out)
    public Complex OpenCircuitVoltage(int source, ReceivingDipole receiver) {
        double k = Transmitter.K, h = receiver.HalfLength;
        double ux = 0, uy = Math.Cos(receiver.AngleRad), uz = Math.Sin(receiver.AngleRad);
        const int n = 64;                                       // Simpson, even
        Complex sum = 0;
        for (int i = 0; i <= n; i++) {
            double s = -h + 2 * h * i / n;
            double w = Math.Sin(k * (h - Math.Abs(s))) / Math.Sin(k * h);
            double weight = i == 0 || i == n ? 1 : i % 2 == 1 ? 4 : 2;
            CVec3 e = E(source, receiver.Distance + s * ux, receiver.Height + s * uy, s * uz);
            sum += weight * w * e.Dot(ux, uy, uz);
        }
        return sum * (2 * h / n) / 3;
    }

    public Complex OpenCircuitVoltage(ReceivingDipole receiver) {
        Complex v = OpenCircuitVoltage(0, receiver);
        if (Reflector) v += OpenCircuitVoltage(1, receiver);
        return v;
    }

    // the distance a source's wave travels to the receiver (for its switching delay)
    public double PathLength(int source, ReceivingDipole receiver) {
        double dx = receiver.Distance - SourceX(source);
        return Math.Sqrt(dx * dx + receiver.Height * receiver.Height);
    }
}


// A receiving half-wave dipole with a small lamp at its feed, turnable about the line of sight (x): 0 = parallel to
// the transmitter. The lamp is matched to the dipole's radiation resistance (the dipole slightly shortened to
// resonance, so its reactance is gone): it takes |V|² / 8R.
public sealed class ReceivingDipole {
    public double HalfLength = Radio.C / Radio.KitFrequency / 4;
    public double Distance = 0.8;                               // m along x from the transmitter
    public double Height;                                       // m above the transmitter's feed (0: its equator)
    public double AngleDeg;
    public double Resistance = 73.08;                           // Ω, the λ/2 dipole's radiation resistance

    public double AngleRad => AngleDeg * Math.PI / 180;
    public double LampPower(Complex openCircuitVoltage) => openCircuitVoltage.Magnitude * openCircuitVoltage.Magnitude / (8 * Resistance);
}


// A small incandescent lamp: the filament's temperature from the power it takes (radiation ∝ T⁴ above the room), with
// a thermal time constant; the colour and brightness are drawn from it (DipoleLamp).
public sealed class Filament {
    public double RatedPower = 0.05;                            // W
    public double RatedKelvin = 2500;
    public double TimeConstant = 0.1;                           // s
    public double RoomKelvin = 293;
    public double Kelvin = 293;

    public double EquilibriumKelvin(double power) {
        double t0 = Math.Pow(RoomKelvin, 4), t1 = Math.Pow(RatedKelvin, 4);
        return Math.Pow(t0 + (t1 - t0) * Math.Max(0, power) / RatedPower, 0.25);
    }

    public void Step(double seconds, double power) {
        double target = EquilibriumKelvin(power);
        Kelvin += (target - Kelvin) * (1 - Math.Exp(-seconds / TimeConstant));
    }

    public void Reset(double power) => Kelvin = EquilibriumKelvin(power);
}


// The Lecher line: two parallel wires (a transmission line in air, so the wave runs at c), fed at s = 0 by the
// coupling loop — a short with the transmitter's induced EMF in series — and ended at s = ℓ by the sliding short bar
// (Γ = −1) or open at the wires' end (Γ = +1). A small loss keeps the nodes deep but not black and the resonances
// (ℓ = n λ/2 with the bar) finite. The lamps don't disturb the line: one across the wires (lights at voltage maxima),
// one in the bar (at current maxima). Their resistances are calibrated so that both reach their rating at the
// resonance ℓ = λ (the bar two half-waves from the loop).
public sealed class LecherLine {
    public double Frequency = Radio.KitFrequency;
    public double Spacing = 0.04;                               // m between the wires' axes
    public double WireRadius = 0.001;                           // m
    public double Attenuation = 0.05;                           // Np/m
    public double SourceImpedance = 60;                         // Ω, the coupling loop's
    public double SourceVoltage = 1;                            // V, the EMF in the loop (the lamps are calibrated to it)
    public double OpenLength;                                   // m, the wires' length: 4½ half-waves, so open it resonates
    public bool Shorted = true;
    public double BarPosition;                                  // m from the loop
    public Filament VoltageLamp = new Filament { RatedPower = 0.05, RatedKelvin = 2500 };
    public Filament BarLamp = new Filament { RatedPower = 0.05, RatedKelvin = 2500 };
    public double VoltageLampResistance { get; private set; }
    public double BarLampResistance { get; private set; }

    public double Wavelength => Radio.C / Frequency;
    public double K => 2 * Math.PI / Wavelength;
    // the two-wire line: Z₀ = (η/π) arcosh(D / 2a)
    public double Impedance => Radio.Eta0 / Math.PI * Acosh(Spacing / (2 * WireRadius));
    public double Length => Shorted ? BarPosition : OpenLength;
    public double Reflection => Shorted ? -1 : 1;

    public LecherLine() {
        OpenLength = 4.5 * Wavelength / 2;
        BarPosition = Wavelength;
        Calibrate();
    }

    private static double Acosh(double x) => Math.Log(x + Math.Sqrt(x * x - 1));

    // the forward wave's amplitude at the loop: V(0) = V_s − Z_s I(0), V(ℓ) = Γ-reflected
    private Complex Forward(out Complex reflectedFactor) {
        var gamma = new Complex(-Attenuation, K);               // e^{γ s}: forward, decaying
        Complex f2 = Complex.Exp(2 * gamma * Length);
        reflectedFactor = Reflection * f2;
        double zs = SourceImpedance / Impedance;
        return SourceVoltage / (1 + reflectedFactor + zs * (1 - reflectedFactor));
    }

    public Complex Voltage(double s) {
        Complex vf = Forward(out Complex g);
        var gamma = new Complex(-Attenuation, K);
        return vf * (Complex.Exp(gamma * s) + g * Complex.Exp(-gamma * s));
    }

    public Complex Current(double s) {
        Complex vf = Forward(out Complex g);
        var gamma = new Complex(-Attenuation, K);
        return vf / Impedance * (Complex.Exp(gamma * s) - g * Complex.Exp(-gamma * s));
    }

    public double VoltageLampPower(double s) => s > Length ? 0 : Math.Pow(Voltage(s).Magnitude, 2) / (2 * VoltageLampResistance);
    public double BarLampPower => Shorted ? Math.Pow(Current(BarPosition).Magnitude, 2) * BarLampResistance / 2 : 0;

    // the largest |V| on the line (for the envelopes' scale)
    public double MaxVoltage() {
        double max = 0;
        for (int i = 0; i <= 400; i++) max = Math.Max(max, Voltage(Length * i / 400).Magnitude);
        return max;
    }

    private void Calibrate() {
        bool shorted = Shorted;
        double bar = BarPosition;
        Shorted = true;
        BarPosition = Wavelength;
        double v = MaxVoltage(), i = Current(BarPosition).Magnitude;
        VoltageLampResistance = v * v / (2 * VoltageLamp.RatedPower);
        BarLampResistance = 2 * BarLamp.RatedPower / (i * i);
        Shorted = shorted;
        BarPosition = bar;
    }
}
