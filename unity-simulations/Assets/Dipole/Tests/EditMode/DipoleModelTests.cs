using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;


// The fields of the transmitter, the reflector, the receiver and the Lecher line (dipole_plan.md §3). Also run
// outside Unity with `dotnet test` (design notes §11).
public class DipoleModelTests {
    private const double F = Radio.KitFrequency;
    private static readonly double Lambda = Radio.C / F;

    private static IEnumerable<Antenna> Antennas() {
        yield return Antenna.HalfWave(F, 1);
        yield return Antenna.Hertzian(F, 1);
    }

    private static readonly double[] Rhos = { 0.02, 0.1, 0.3, 0.7, 1.5 };
    private static readonly double[] Zs = { -0.4, -0.17, 0, 0.1, 0.25, 0.8 };

    private static void Near(Complex actual, Complex expected, double scale, double relative, string what) {
        Assert.That((actual - expected).Magnitude, Is.LessThanOrEqualTo(relative * scale), what);
    }


    // ---- the closed forms ----

    [Test]
    public void RadiationResistances() {
        Assert.That(Antenna.HalfWave(F, 1).RadiationResistance, Is.EqualTo(73.08).Within(0.01), "λ/2: (η/4π) Cin(2π)");
        // a short dipole of length ℓ with a uniform current: 80 π² (ℓ/λ)² (with η ≈ 120π)
        var hertz = Antenna.Hertzian(F, 1);
        double l = 0.05;
        Assert.That(hertz.RadiationResistance * l * l, Is.EqualTo(80 * Math.PI * Math.PI * l * l / (Lambda * Lambda)).Within(0.1).Percent);
        Assert.That(hertz.RadiatedPower, Is.EqualTo(1).Within(1e-12));
    }

    // H from the vector potential of the current, integrated numerically: an independent check of the closed forms
    [Test]
    public void MagneticFieldIsTheVectorPotentialsCurl() {
        foreach (Antenna a in Antennas()) {
            double k = a.K;
            foreach (double rho in Rhos) {
                foreach (double z in Zs) {
                    Complex h;
                    if (a.Kind == AntennaKind.Hertz) {
                        double r = Math.Sqrt(rho * rho + z * z);
                        h = -a.Drive / (4 * Math.PI) * (rho / r) * (Complex.ImaginaryOne * k / r - 1 / (r * r)) * Complex.Exp(Complex.ImaginaryOne * k * r);
                    } else {
                        // H_φ = −(1/4π) ∫ I(z′) ∂ρ (e^{ikR}/R) dz′, Simpson
                        const int n = 20000;
                        double hl = a.HalfLength;
                        Complex sum = 0;
                        for (int i = 0; i <= n; i++) {
                            double zp = -hl + 2 * hl * i / n;
                            double rr = Math.Sqrt(rho * rho + (z - zp) * (z - zp));
                            Complex d = (rho / rr) * (Complex.ImaginaryOne * k / rr - 1 / (rr * rr)) * Complex.Exp(Complex.ImaginaryOne * k * rr);
                            double w = i == 0 || i == n ? 1 : i % 2 == 1 ? 4 : 2;
                            sum += w * a.CurrentAt(zp) * d;
                        }
                        h = -sum * (2 * hl / n) / 3 / (4 * Math.PI);
                    }
                    Complex closed = a.At(rho, z).HPhi;
                    Near(closed, h, closed.Magnitude + h.Magnitude, rho < 0.05 ? 1e-5 : 1e-7, $"{a.Kind} H_φ at ρ {rho}, z {z}");
                }
            }
        }
    }

    // next to the wire: ρ H_φ = I(z) / 2π (Ampère)
    [Test]
    public void AmpereNextToTheWire() {
        Antenna a = Antenna.HalfWave(F, 1);
        foreach (double z in new[] { -0.15, -0.05, 0.0, 0.08, 0.16 }) {
            double rho = 1e-7;
            Complex rh = rho * a.At(rho, z).HPhi;
            Assert.That(rh.Real, Is.EqualTo(a.CurrentAt(z) / (2 * Math.PI)).Within(1e-6 * a.Drive), $"z {z}");
        }
    }

    // Maxwell's equations by finite differences, off the antenna: ∇·E = 0, ∇ × E = iωμ₀H, ∇ × H = −iωε₀E
    [Test]
    public void FieldsSatisfyMaxwell() {
        const double d = 2e-6;                                  // a step small against the distance to a rod's end
        foreach (Antenna a in Antennas()) {
            double w = a.Omega;
            foreach (double rho in Rhos) {
                foreach (double z in Zs) {
                    Fields f = a.At(rho, z);
                    Fields rp = a.At(rho + d, z), rm = a.At(rho - d, z), zp = a.At(rho, z + d), zm = a.At(rho, z - d);
                    double eScale = a.K * (Math.Abs(f.ERho.Magnitude) + f.EZ.Magnitude + Radio.Eta0 * f.HPhi.Magnitude);
                    double hScale = a.K * (f.HPhi.Magnitude + (f.ERho.Magnitude + f.EZ.Magnitude) / Radio.Eta0);
                    string at = $"{a.Kind} at ρ {rho}, z {z}";
                    Complex div = ((rho + d) * rp.ERho - (rho - d) * rm.ERho) / (2 * d * rho) + (zp.EZ - zm.EZ) / (2 * d);
                    Near(div, 0, eScale, 1e-6, "div E " + at);
                    Complex curlE = (zp.ERho - zm.ERho) / (2 * d) - (rp.EZ - rm.EZ) / (2 * d);
                    Near(curlE, Complex.ImaginaryOne * w * Radio.Mu0 * f.HPhi, eScale, 1e-6, "Faraday " + at);
                    Complex curlHz = ((rho + d) * rp.HPhi - (rho - d) * rm.HPhi) / (2 * d * rho);
                    Near(curlHz, -Complex.ImaginaryOne * w * Radio.Eps0 * f.EZ, hScale, 1e-6, "Ampère z " + at);
                    Complex curlHr = -(zp.HPhi - zm.HPhi) / (2 * d);
                    Near(curlHr, -Complex.ImaginaryOne * w * Radio.Eps0 * f.ERho, hScale, 1e-6, "Ampère ρ " + at);
                }
            }
        }
    }

    // the field lines: E is tangent to the contours of Ψ at every instant, and E = ∇Ψ × φ̂ / ρ
    [Test]
    public void FieldLinesAreTheStreamFunctionsContours() {
        const double d = 1e-5;
        foreach (Antenna a in Antennas()) {
            foreach (double rho in Rhos) {
                foreach (double z in Zs) {
                    Fields f = a.At(rho, z);
                    Complex dRho = (a.At(rho + d, z).Psi - a.At(rho - d, z).Psi) / (2 * d);
                    Complex dZ = (a.At(rho, z + d).Psi - a.At(rho, z - d).Psi) / (2 * d);
                    double scale = f.ERho.Magnitude + f.EZ.Magnitude;
                    Near(dRho / rho, f.EZ, scale, 1e-6, $"{a.Kind} E_z");
                    Near(-dZ / rho, f.ERho, scale, 1e-6, $"{a.Kind} E_ρ");
                    foreach (double phase in new[] { 0, 0.3, 1.7, 4.0 }) {
                        Complex rot = Complex.Exp(-Complex.ImaginaryOne * phase);
                        double dot = (f.ERho * rot).Real * (dRho * rot).Real + (f.EZ * rot).Real * (dZ * rot).Real;
                        double norm = (f.ERho.Magnitude + f.EZ.Magnitude) * (dRho.Magnitude + dZ.Magnitude);
                        Assert.That(Math.Abs(dot), Is.LessThanOrEqualTo(1e-6 * norm), $"{a.Kind} E·∇Ψ at ρ {rho}, z {z}");
                    }
                }
            }
        }
    }

    // what the shader draws: the time-domain Ψn, steady, is the closed form's Re(Ψ e^{−iωt}) / PsiScale
    [Test]
    public void TimeDomainStreamFunctionIsTheClosedForm() {
        var steady = new Envelope();
        foreach (Antenna a in Antennas()) {
            foreach (double rho in Rhos) {
                foreach (double z in Zs) {
                    Complex psi = a.At(rho, z).Psi / a.PsiScale;
                    foreach (double tau in new[] { 0, 0.13, 0.5, 2.71 }) {
                        double expected = (psi * Complex.Exp(-2 * Math.PI * Complex.ImaginaryOne * tau)).Real;
                        Assert.That(a.PsiNormalised(rho, z, tau, steady), Is.EqualTo(expected).Within(1e-9 * (1 + psi.Magnitude)),
                            $"{a.Kind} at ρ {rho}, z {z}, τ {tau}");
                    }
                }
            }
            // far out on the equator Ψn swings between −1 and 1
            double far = 200 * Lambda;
            Assert.That(a.At(far, 0).Psi.Magnitude / a.PsiScale, Is.EqualTo(1).Within(2e-3), $"{a.Kind} far amplitude");
        }
    }

    // switched on at τ = 0: nothing beyond the front r = c t (the field travels out at c)
    [Test]
    public void SwitchedOnFieldTravelsAtC() {
        var env = new Envelope();
        env.Reset(false);
        env.Switch(true, 0);
        foreach (Antenna a in Antennas()) {
            double tau = 2.0;
            double front = tau * Lambda;
            Assert.That(a.PsiNormalised(front + a.HalfLength + 0.01, 0.1, tau, env), Is.EqualTo(0).Within(1e-15), $"{a.Kind} beyond the front");
            Assert.That(Math.Abs(a.PsiNormalised(0.5 * front, 0.1, 1.73, env)), Is.GreaterThan(1e-3), $"{a.Kind} inside");
            // switched off again: after the ramp and the travel time the field near the antenna is gone
            var off = new Envelope();
            off.Switch(false, 0);
            Assert.That(a.PsiNormalised(0.3, 0.05, 2.0 + 0.3 / Lambda + 0.5, off), Is.EqualTo(0).Within(1e-12), $"{a.Kind} off");
        }
    }

    [Test]
    public void EnvelopeKeepsFourEventsAndFolds() {
        var env = new Envelope();
        env.Switch(false, 1);
        env.Switch(true, 3);
        env.Switch(false, 5);
        env.Switch(true, 7);
        env.Switch(false, 9);                                   // folds the first
        Assert.That(env.Count, Is.EqualTo(4));
        Assert.That(env.Level(100), Is.EqualTo(0).Within(1e-12));
        Assert.That(env.Level(8.5), Is.EqualTo(1).Within(1e-12));
        env.Switch(false, 10);                                  // already heading off: ignored
        Assert.That(env.Count, Is.EqualTo(4));
        env.Prune(100, 20);
        Assert.That(env.Count, Is.EqualTo(0));
        Assert.That(env.Initial, Is.EqualTo(0));
        Assert.That(env.Slope(0.5), Is.EqualTo(0));
    }


    // ---- radiation ----

    // the time-averaged Poynting flux through spheres of different radii is the same (energy conserved), and is the
    // radiated power, i.e. the radiation resistance
    [Test]
    public void PowerThroughSpheresIsConserved() {
        foreach (Antenna a in Antennas()) {
            foreach (double r in new[] { 0.3, 0.7, 7.0, 70.0 }) {
                const int n = 4000;
                double sum = 0;
                for (int i = 0; i <= n; i++) {
                    double theta = Math.PI * i / n;
                    double sin = Math.Sin(theta), cos = Math.Cos(theta);
                    double rho = Math.Max(1e-9, r * sin);
                    Fields f = a.At(rho, r * cos);
                    Complex eTheta = f.ERho * cos - f.EZ * sin;
                    double s = 0.5 * (eTheta * Complex.Conjugate(f.HPhi)).Real;   // S_r = ½ Re(E_θ H_φ*)
                    double w = i == 0 || i == n ? 1 : i % 2 == 1 ? 4 : 2;
                    sum += w * s * 2 * Math.PI * r * r * sin;
                }
                double power = sum * (Math.PI / n) / 3;
                Assert.That(power, Is.EqualTo(1).Within(1e-5), $"{a.Kind} through r = {r} m");
            }
        }
    }

    [Test]
    public void FarFieldFallsAsOneOverRWithThePattern() {
        foreach (Antenna a in Antennas()) {
            double r1 = 50 * Lambda, r2 = 100 * Lambda;
            double e1 = r1 * a.At(r1, 0).EZ.Magnitude, e2 = r2 * a.At(r2, 0).EZ.Magnitude;
            Assert.That(e2 / e1, Is.EqualTo(1).Within(1e-3), $"{a.Kind} 1/r");
            foreach (double thetaDeg in new[] { 20, 45, 70 }) {
                double theta = thetaDeg * Math.PI / 180;
                Fields f = a.At(r2 * Math.Sin(theta), r2 * Math.Cos(theta));
                double et = (f.ERho * Math.Cos(theta) - f.EZ * Math.Sin(theta)).Magnitude * r2;
                Assert.That(et * et / (e2 * e2), Is.EqualTo(a.Pattern(theta)).Within(2e-3), $"{a.Kind} pattern at {thetaDeg}°");
            }
            // along the axis nothing is radiated: what is left falls off faster than 1/r (λ/2: a longitudinal field
            // of relative size h/r)
            Fields axis1 = a.At(1e-9, r1), axis2 = a.At(1e-9, r2);
            double a1 = r1 * (axis1.ERho.Magnitude + axis1.EZ.Magnitude), a2 = r2 * (axis2.ERho.Magnitude + axis2.EZ.Magnitude);
            Assert.That(a1, Is.LessThan(1e-2 * e1), $"{a.Kind} axis");
            Assert.That(a2 / a1, Is.EqualTo(0.5).Within(0.01), $"{a.Kind} axis falls as 1/r²");
        }
        Assert.That(Antenna.HalfWave(F, 1).Pattern(Math.PI / 4), Is.LessThan(Antenna.Hertzian(F, 1).Pattern(Math.PI / 4)), "λ/2 narrower");
    }


    // ---- receiver and reflector ----

    [Test]
    public void ReceiverLampFollowsCosSquaredAndInverseSquare() {
        var bench = new DipoleBench();
        var rx = new ReceivingDipole { Distance = 20 * Lambda };
        double p0 = rx.LampPower(bench.OpenCircuitVoltage(rx));
        foreach (double deg in new[] { 30.0, 45, 60, 80 }) {
            rx.AngleDeg = deg;
            double c = Math.Cos(deg * Math.PI / 180);
            Assert.That(rx.LampPower(bench.OpenCircuitVoltage(rx)) / p0, Is.EqualTo(c * c).Within(1e-3), $"{deg}°");
        }
        rx.AngleDeg = 90;
        Assert.That(rx.LampPower(bench.OpenCircuitVoltage(rx)), Is.LessThan(1e-12 * p0), "crossed: dark");
        rx.AngleDeg = 0;
        rx.Distance = 40 * Lambda;
        double p1 = rx.LampPower(bench.OpenCircuitVoltage(rx));
        Assert.That(p1 * 4 / p0, Is.EqualTo(1).Within(1e-2), "1/r²");
        // far out the open-circuit voltage is E times the effective length λ/π
        double e = bench.E(rx.Distance, 0, 0).Magnitude;
        Assert.That(bench.OpenCircuitVoltage(rx).Magnitude / (e * Lambda / Math.PI), Is.EqualTo(1).Within(1e-2), "effective length");
    }

    [Test]
    public void ReflectorKillsTheTangentialFieldAndMakesAStandingWave() {
        var bench = new DipoleBench { Reflector = true, ReflectorDistance = 1.4 };
        double d = bench.ReflectorDistance;
        double scale = bench.E(0, 0, 0.6).Magnitude + bench.E(0.5, 0, 0).Magnitude;
        foreach (double y in new[] { -0.3, 0, 0.2 }) {
            foreach (double z in new[] { -0.4, 0, 0.25 }) {
                CVec3 e = bench.E(d * (1 - 1e-13), y, z);
                Assert.That(e.Y.Magnitude + e.Z.Magnitude, Is.LessThan(1e-9 * scale), $"tangential at y {y}, z {z}");
            }
        }
        Assert.That(bench.E(d + 0.1, 0, 0).Magnitude, Is.EqualTo(0), "behind the plate");

        // far from the transmitter the nodes of E lie at multiples of λ/2 from the plate, the first maximum λ/4 in front
        bench.ReflectorDistance = 12 * Lambda;
        d = bench.ReflectorDistance;
        List<double> minima = Extrema(x => bench.E(x, 0, 0).Magnitude, d - 2.2 * Lambda, d - 1e-6, true);
        List<double> maxima = Extrema(x => bench.E(x, 0, 0).Magnitude, d - 2.2 * Lambda, d - 1e-6, false);
        Assert.That(minima.Count, Is.GreaterThanOrEqualTo(4));
        foreach (double x in minima) {
            double n = (d - x) / (Lambda / 2);
            Assert.That(Math.Abs(n - Math.Round(n)) * Lambda / 2, Is.LessThan(0.002), $"node at {d - x:0.000} m from the plate");
        }
        Assert.That(d - maxima[maxima.Count - 1], Is.EqualTo(Lambda / 4).Within(0.003), "first maximum");
    }

    // local minima (or maxima) of f on [a, b], refined by golden-section search
    private static List<double> Extrema(Func<double, double> f, double a, double b, bool minima) {
        var found = new List<double>();
        const int n = 2000;
        double s = minima ? 1 : -1;
        double h = (b - a) / n;
        for (int i = 1; i < n; i++) {
            double x = a + i * h;
            if (s * f(x) < s * f(x - h) && s * f(x) <= s * f(x + h)) {
                double lo = x - h, hi = x + h;
                for (int k = 0; k < 60; k++) {
                    double m1 = hi - 0.618 * (hi - lo), m2 = lo + 0.618 * (hi - lo);
                    if (s * f(m1) < s * f(m2)) hi = m2; else lo = m1;
                }
                found.Add(0.5 * (lo + hi));
            }
        }
        return found;
    }


    // ---- the Lecher line ----

    [Test]
    public void LecherNodesAreHalfAWavelengthApart() {
        var line = new LecherLine { Shorted = true, BarPosition = 2 * Lambda };
        List<double> nodes = Extrema(s => line.Voltage(s).Magnitude, 0.05, line.Length - 1e-6, true);
        Assert.That(nodes.Count, Is.GreaterThanOrEqualTo(3));
        for (int i = 1; i < nodes.Count; i++) {
            Assert.That(nodes[i] - nodes[i - 1], Is.EqualTo(Lambda / 2).Within(0.001), "spacing");
        }
        // c = λ f from the measured spacing
        double c = 2 * (nodes[nodes.Count - 1] - nodes[0]) / (nodes.Count - 1) * line.Frequency;
        Assert.That(c / Radio.C, Is.EqualTo(1).Within(2e-3));

        // at the short: voltage node, current maximum
        double vMax = line.MaxVoltage(), z0 = line.Impedance;
        Assert.That(line.Voltage(line.Length).Magnitude, Is.LessThan(1e-12 * vMax));
        Assert.That(line.Current(line.Length).Magnitude * z0 / vMax, Is.GreaterThan(0.95));
        // open: the opposite
        line.Shorted = false;
        vMax = line.MaxVoltage();
        Assert.That(line.Current(line.Length).Magnitude, Is.LessThan(1e-12 * vMax / z0));
        Assert.That(line.Voltage(line.Length).Magnitude / vMax, Is.GreaterThan(0.95));
        Assert.That(line.Voltage(line.Length - Lambda / 4).Magnitude / vMax, Is.LessThan(0.1), "a node λ/4 before the open end");
    }

    [Test]
    public void LecherResonatesWhenTheBarIsAWholeNumberOfHalfWavesAway() {
        var line = new LecherLine { Shorted = true };
        List<double> peaks = Extrema(s => { line.BarPosition = s; return line.BarLampPower; }, 0.2, 1.5, false);
        Assert.That(peaks.Count, Is.EqualTo(4), "λ/2, λ, 3λ/2, 2λ");
        for (int i = 0; i < peaks.Count; i++) {
            Assert.That(peaks[i], Is.EqualTo((i + 1) * Lambda / 2).Within(0.002), $"resonance {i + 1}");
        }
        // the calibration: rated power at ℓ = λ, dark between resonances
        line.BarPosition = Lambda;
        Assert.That(line.BarLampPower, Is.EqualTo(line.BarLamp.RatedPower).Within(1e-9));
        line.BarPosition = 0.75 * Lambda;
        Assert.That(line.BarLampPower, Is.LessThan(0.05 * line.BarLamp.RatedPower));
    }

    [Test]
    public void FilamentWarmsToItsRating() {
        var lamp = new Filament();
        Assert.That(lamp.EquilibriumKelvin(lamp.RatedPower), Is.EqualTo(lamp.RatedKelvin).Within(1e-9));
        Assert.That(lamp.EquilibriumKelvin(0), Is.EqualTo(lamp.RoomKelvin).Within(1e-9));
        for (int i = 0; i < 100; i++) lamp.Step(0.01, lamp.RatedPower);
        Assert.That(lamp.Kelvin, Is.EqualTo(lamp.RatedKelvin).Within(1));
    }
}
