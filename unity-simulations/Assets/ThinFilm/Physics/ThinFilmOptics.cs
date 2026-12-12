using System;


// What a layer is and what is round it (thin_films_plan.md §3): the soap film in air, or the air (or water) gap
// between two thick glass plates, whose outer faces reflect incoherently.
public enum FilmKind {
    Soap,                                                                       // air | soap solution | air
    GapAir,                                                                     // glass | air | glass, in thick glass
    GapWater,                                                                   // glass | water | glass, in thick glass
}


// Refractive indices (dispersion), λ in nm.
public static class ThinFilmMedia {
    // water at 20 °C, Daimon & Masumura (2007), 182–1129 nm: n² − 1 = Σ Bᵢ λ² / (λ² − Cᵢ), λ in µm
    public static double Water(double nm) {
        double l2 = nm * nm * 1e-6;
        double n2 = 1 + 5.684027565e-1 * l2 / (l2 - 5.101829712e-3) + 1.726177391e-1 * l2 / (l2 - 1.821153936e-2)
                      + 2.086189578e-2 * l2 / (l2 - 2.620722293e-2) + 1.130748688e-1 * l2 / (l2 - 1.069792721e1);
        return Math.Sqrt(n2);
    }

    // the soap solution: water with washing-up liquid and glycerol, a little denser optically (n_D ≈ 1.338; stated)
    public const double SoapOffset = 0.005;
    public static double Soap(double nm) => Water(nm) + SoapOffset;

    // BK7 crown glass (Schott's Sellmeier coefficients), λ in µm
    public static double Bk7(double nm) {
        double l2 = nm * nm * 1e-6;
        double n2 = 1 + 1.03961212 * l2 / (l2 - 0.00600069867) + 0.231792344 * l2 / (l2 - 0.0200179144)
                      + 1.01046945 * l2 / (l2 - 103.560653);
        return Math.Sqrt(n2);
    }

    // the layer's index and the medium round it (air for the soap film, glass for the gaps)
    public static double Layer(FilmKind kind, double nm) => kind switch {
        FilmKind.Soap => Soap(nm),
        FilmKind.GapWater => Water(nm),
        _ => 1.0,
    };

    public static double Surround(FilmKind kind, double nm) => kind == FilmKind.Soap ? 1.0 : Bk7(nm);
}


// Fresnel's amplitude coefficients at one interface (real indices, no total reflection: every layer here is entered
// from air, so n sin θ = sin θ₀ ≤ 1 ≤ n). The sign convention is the usual one (the reflected s wave flips sign going
// into a denser medium), the same for every interface, so Airy's sum below takes them as they come.
public static class Fresnel {
    // cos θ in a medium of index n, for light coming from air at cos θ₀ (Snell's invariant n sin θ = sin θ₀)
    public static double CosIn(double n, double cos0) {
        double s = Math.Sqrt(Math.Max(0, 1 - cos0 * cos0)) / n;
        return Math.Sqrt(Math.Max(0, 1 - s * s));
    }

    public static double Rs(double ni, double ci, double nt, double ct) {
        double den = ni * ci + nt * ct;
        return den > 0 ? (ni * ci - nt * ct) / den : -1;
    }

    public static double Rp(double ni, double ci, double nt, double ct) {
        double den = nt * ci + ni * ct;
        return den > 0 ? (nt * ci - ni * ct) / den : 1;
    }
}


// One layer between two media by Airy's sum over all reflections, both polarisations, unpolarised average.
// The amplitude r = (r₀₁ + r₁₂ e^{iδ}) / (1 + r₀₁ r₁₂ e^{iδ}), δ = 4π n₁ d cos θ₁ / λ; for real r's
//     R = (r₀₁² + r₁₂² + 2 r₀₁ r₁₂ cos δ) / (1 + r₀₁² r₁₂² + 2 r₀₁ r₁₂ cos δ).
// The phase jump at the front of a soap film is the sign of r₀₁ (< 0: air → water) against r₁₂ (> 0): a film much
// thinner than λ has δ → 0 and r → 0, black.
public static class Airy {
    // one polarisation, from the two coefficients and the phase
    public static double R(double r01, double r12, double delta) {
        double c = 2 * r01 * r12 * Math.Cos(delta);
        return (r01 * r01 + r12 * r12 + c) / (1 + r01 * r01 * r12 * r12 + c);
    }

    // a layer of index n1, thickness d (nm), between n0 and n2, for light from air at cos θ₀: (R_s, R_p)
    public static (double s, double p) Layer(double n0, double n1, double n2, double d, double cos0, double nm) {
        double c0 = Fresnel.CosIn(n0, cos0), c1 = Fresnel.CosIn(n1, cos0), c2 = Fresnel.CosIn(n2, cos0);
        double delta = 4 * Math.PI * n1 * d * c1 / nm;
        double rs = R(Fresnel.Rs(n0, c0, n1, c1), Fresnel.Rs(n1, c1, n2, c2), delta);
        double rp = R(Fresnel.Rp(n0, c0, n1, c1), Fresnel.Rp(n1, c1, n2, c2), delta);
        return (rs, rp);
    }

    // the same averaged over δ: the two faces' reflections added in intensity (a layer far thicker than the light's
    // coherence length; the glass plates' outer faces)
    public static double Incoherent(double ra, double rb) => (ra + rb - 2 * ra * rb) / (1 - ra * rb);

    // a stack of reflectances seen from the front, lossless (T = 1 − R for each part, the same from both sides)
    public static double Stack(double front, double back) => front + (1 - front) * (1 - front) * back / (1 - front * back);
}


// The reflectance and transmittance of a film as seen: the soap film alone, or the gap with the thick glass round it
// (outer face of the upper plate, the gap coherently, outer face of the lower plate, all summed incoherently: the
// pastel of Newton's rings). Unpolarised light from air at cos θ₀; d in nm; λ in nm.
public static class ThinFilmOptics {
    public static double Reflectance(FilmKind kind, double d, double cos0, double nm) {
        double n1 = ThinFilmMedia.Layer(kind, nm), nOut = ThinFilmMedia.Surround(kind, nm);
        (double s, double p) = Airy.Layer(nOut, n1, nOut, d, cos0, nm);
        if (kind == FilmKind.Soap) return 0.5 * (s + p);
        (double fs, double fp) = OuterFace(nOut, cos0);
        double rs = Airy.Stack(fs, Airy.Stack(s, fs));
        double rp = Airy.Stack(fp, Airy.Stack(p, fp));
        return 0.5 * (rs + rp);
    }

    public static double Transmittance(FilmKind kind, double d, double cos0, double nm) => 1 - Reflectance(kind, d, cos0, nm);

    // what a film of any thickness reflects once its phase has averaged out (far thicker than the coherence length)
    // (for the soap film Airy's average in closed form; with the glass round a gap the stack is not linear in the gap's
    // reflectance, so the average over δ is taken numerically, exact for this smooth periodic function)
    public static double ReflectanceIncoherent(FilmKind kind, double cos0, double nm) {
        double n1 = ThinFilmMedia.Layer(kind, nm), nOut = ThinFilmMedia.Surround(kind, nm);
        double c0 = Fresnel.CosIn(nOut, cos0), c1 = Fresnel.CosIn(n1, cos0);
        double a = Fresnel.Rs(nOut, c0, n1, c1), b = Fresnel.Rp(nOut, c0, n1, c1);
        if (kind == FilmKind.Soap) return 0.5 * (Airy.Incoherent(a * a, a * a) + Airy.Incoherent(b * b, b * b));
        (double fs, double fp) = OuterFace(nOut, cos0);
        const int samples = 96;
        double sum = 0;
        for (int k = 0; k < samples; k++) {
            double delta = 2 * Math.PI * (k + 0.5) / samples;
            double s = Airy.R(a, -a, delta), p = Airy.R(b, -b, delta);
            sum += Airy.Stack(fs, Airy.Stack(s, fs)) + Airy.Stack(fp, Airy.Stack(p, fp));
        }
        return 0.5 * sum / samples;
    }

    // an outer face of the glass, air → glass: (R_s, R_p)
    public static (double s, double p) OuterFace(double nGlass, double cos0) {
        double cg = Fresnel.CosIn(nGlass, cos0);
        double a = Fresnel.Rs(1, cos0, nGlass, cg), b = Fresnel.Rp(1, cos0, nGlass, cg);
        return (a * a, b * b);
    }

    // the layer's phase difference between its two reflections (rad), without the jumps
    public static double Phase(FilmKind kind, double d, double cos0, double nm) {
        double n1 = ThinFilmMedia.Layer(kind, nm);
        return 4 * Math.PI * n1 * d * Fresnel.CosIn(n1, cos0) / nm;
    }

    // the optical path difference 2 n d cos θ₁ (nm)
    public static double PathDifference(FilmKind kind, double d, double cos0, double nm) {
        double n1 = ThinFilmMedia.Layer(kind, nm);
        return 2 * n1 * d * Fresnel.CosIn(n1, cos0);
    }
}
