using System;
using System.Collections.Generic;


// A radix-2 complex FFT on separate real and imaginary arrays (no System.Numerics.Complex: plain doubles are faster in
// WebAssembly and in .NET). numpy's convention: forward Σ x_j e^{−2πi jk/n}, inverse with 1/n. Plans (twiddles and the
// bit-reversal permutation) are cached per size; sizes are powers of two.
public sealed class Fft {
    public readonly int N;
    private readonly int[] reverse;
    private readonly double[] cos, sin;                                         // e^{−2πi j/N}, j < N/2

    private static readonly Dictionary<int, Fft> plans = new Dictionary<int, Fft>();

    public static Fft Of(int n) {
        lock (plans) {
            if (!plans.TryGetValue(n, out Fft plan)) {
                plan = new Fft(n);
                plans[n] = plan;
            }
            return plan;
        }
    }

    public static bool IsPowerOfTwo(int n) => n > 0 && (n & (n - 1)) == 0;

    public static int NextPowerOfTwo(int n) {
        int p = 1;
        while (p < n) p <<= 1;
        return p;
    }

    private Fft(int n) {
        if (!IsPowerOfTwo(n)) throw new ArgumentException($"FFT size {n} is not a power of two");
        N = n;
        reverse = new int[n];
        int bits = 0;
        while ((1 << bits) < n) bits++;
        for (int i = 0; i < n; i++) {
            int r = 0;
            for (int b = 0; b < bits; b++) if ((i & (1 << b)) != 0) r |= 1 << (bits - 1 - b);
            reverse[i] = r;
        }
        cos = new double[Math.Max(1, n / 2)];
        sin = new double[Math.Max(1, n / 2)];
        for (int j = 0; j < n / 2; j++) {
            double a = -2 * Math.PI * j / n;
            cos[j] = Math.Cos(a);
            sin[j] = Math.Sin(a);
        }
    }

    // in place on re[offset … offset + N), im likewise
    public void Forward(double[] re, double[] im, int offset = 0) => Transform(re, im, offset, false);

    public void Inverse(double[] re, double[] im, int offset = 0) {
        Transform(re, im, offset, true);
        double s = 1.0 / N;
        for (int i = offset; i < offset + N; i++) {
            re[i] *= s;
            im[i] *= s;
        }
    }

    private void Transform(double[] re, double[] im, int o, bool inverse) {
        int n = N;
        for (int i = 0; i < n; i++) {
            int j = reverse[i];
            if (j > i) {
                double t = re[o + i]; re[o + i] = re[o + j]; re[o + j] = t;
                t = im[o + i]; im[o + i] = im[o + j]; im[o + j] = t;
            }
        }
        double sign = inverse ? -1 : 1;
        for (int size = 2; size <= n; size <<= 1) {
            int half = size >> 1, step = n / size;
            for (int start = 0; start < n; start += size) {
                for (int k = 0, t = 0; k < half; k++, t += step) {
                    double wr = cos[t], wi = sign * sin[t];
                    int a = o + start + k, b = a + half;
                    double xr = re[b] * wr - im[b] * wi;
                    double xi = re[b] * wi + im[b] * wr;
                    re[b] = re[a] - xr;
                    im[b] = im[a] - xi;
                    re[a] += xr;
                    im[a] += xi;
                }
            }
        }
    }

    // frequencies of the samples in cycles per unit length, numpy's fftfreq(n, d)
    public static double[] Frequencies(int n, double spacing) {
        var f = new double[n];
        for (int i = 0; i < n; i++) f[i] = (i < (n + 1) / 2 ? i : i - n) / (n * spacing);
        return f;
    }
}


// 2D transforms of an n × n row-major array, in steps: the work is cut into slices of rows or columns, and the
// enumerator yields after each, so a caller on the main thread (WebGL has no threads) can spread a transform over
// several frames.
public static class Fft2D {
    public const int RowsPerSlice = 32;

    public static IEnumerable<int> Forward(double[] re, double[] im, int n) => Transform(re, im, n, false);
    public static IEnumerable<int> Inverse(double[] re, double[] im, int n) => Transform(re, im, n, true);

    private static IEnumerable<int> Transform(double[] re, double[] im, int n, bool inverse) {
        Fft fft = Fft.Of(n);
        for (int row = 0; row < n; row++) {
            if (inverse) fft.Inverse(re, im, row * n); else fft.Forward(re, im, row * n);
            if ((row + 1) % RowsPerSlice == 0) yield return 0;
        }
        // columns: gather a few at a time into contiguous buffers (cache), transform, scatter back
        const int block = 8;
        var bre = new double[block * n];
        var bim = new double[block * n];
        for (int c0 = 0; c0 < n; c0 += block) {
            int width = Math.Min(block, n - c0);
            for (int r = 0; r < n; r++) {
                int src = r * n + c0;
                for (int c = 0; c < width; c++) {
                    bre[c * n + r] = re[src + c];
                    bim[c * n + r] = im[src + c];
                }
            }
            for (int c = 0; c < width; c++) {
                if (inverse) fft.Inverse(bre, bim, c * n); else fft.Forward(bre, bim, c * n);
            }
            for (int r = 0; r < n; r++) {
                int dst = r * n + c0;
                for (int c = 0; c < width; c++) {
                    re[dst + c] = bre[c * n + r];
                    im[dst + c] = bim[c * n + r];
                }
            }
            if ((c0 / block + 1) % (RowsPerSlice / block) == 0) yield return 0;
        }
    }

    // run a stepped transform to its end at once
    public static void Run(IEnumerable<int> steps) {
        foreach (int _ in steps) { }
    }
}
