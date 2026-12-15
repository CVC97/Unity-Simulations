using System;
using System.Globalization;


// German numbers for the screens in the scene (decimal comma; no culture tables needed on the Web).
public static class GinixFormat {
    public static string Num(double v, int digits) {
        if (double.IsNaN(v) || double.IsInfinity(v)) return "–";
        string s = v.ToString("F" + Math.Max(0, digits), CultureInfo.InvariantCulture).Replace('.', ',');
        return s.StartsWith("-") ? "−" + s.Substring(1) : s;
    }

    // three significant digits
    public static string Sig(double v, int significant = 3) {
        if (v == 0 || double.IsNaN(v) || double.IsInfinity(v)) return Num(v, 0);
        int e = (int)Math.Floor(Math.Log10(Math.Abs(v)));
        return Num(v, Math.Max(0, significant - 1 - e));
    }

    // a length in nm, µm, mm or m, three significant digits
    public static string Length(double metres) {
        double a = Math.Abs(metres);
        if (a == 0) return "0";
        if (a < 1e-6) return Sig(metres * 1e9) + " nm";
        if (a < 1e-3) return Sig(metres * 1e6) + " µm";
        if (a < 1) return Sig(metres * 1e3) + " mm";
        return Sig(metres) + " m";
    }

    // a position along the beam: mm below a metre (with more digits close to the source), m above
    public static string Position(double metres) {
        if (metres < 0.01) return Num(metres * 1e3, 3) + " mm";
        if (metres < 1) return Num(metres * 1e3, 1) + " mm";
        return Num(metres, 3) + " m";
    }

    // a dimensionless number over many decades: 0,0329 · 34,9 · 577 · 1,2 · 10⁴
    public static string Number(double v) {
        double a = Math.Abs(v);
        if (a == 0) return "0";
        if (a >= 1e4 || a < 1e-3) {
            int e = (int)Math.Floor(Math.Log10(a));
            if (Math.Round(a / Math.Pow(10, e), 1) >= 10) e++;                   // 9,99 · 10⁻⁵ is 1,0 · 10⁻⁴
            return Num(v / Math.Pow(10, e), 1) + " · 10" + Superscript(e);
        }
        return Sig(v);
    }

    public static string Percent(double share) => Num(100 * share, share < 0.1 ? 1 : 0) + " %";

    private const string Digits = "⁰¹²³⁴⁵⁶⁷⁸⁹";

    public static string Superscript(int e) {
        string s = Math.Abs(e).ToString(CultureInfo.InvariantCulture);
        var chars = new char[s.Length];
        for (int i = 0; i < s.Length; i++) chars[i] = Digits[s[i] - '0'];
        return (e < 0 ? "⁻" : "") + new string(chars);
    }
}
