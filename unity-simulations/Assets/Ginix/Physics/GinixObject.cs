using System;


// A grey picture: Size × Size bytes, row 0 at the top, 0 = black … 255 = white. The tiger (Assets/Ginix/Textures) or
// the viewer's own picture (the page draws it letterboxed on white into a square and sends the grey values).
public sealed class GinixImage {
    public readonly int Size;
    public readonly byte[] Grey;

    public GinixImage(int size, byte[] grey) {
        if (grey == null || grey.Length != size * size) throw new ArgumentException("GinixImage: Size² bytes expected");
        Size = size;
        Grey = grey;
    }

    // a square of the given grey (tests)
    public static GinixImage Uniform(int size, byte grey) {
        var g = new byte[size * size];
        for (int i = 0; i < g.Length; i++) g[i] = grey;
        return new GinixImage(size, g);
    }

    // resampled to the largest power of two not above its size (at least 16, at most maxSize; box average), so the
    // object's pyramid halves cleanly
    public GinixImage ToPowerOfTwo(int maxSize = 1024) {
        int target = 16;
        while (target * 2 <= Math.Min(Size, maxSize)) target *= 2;
        if (target == Size) return this;
        var g = new byte[target * target];
        double scale = (double)Size / target;
        for (int y = 0; y < target; y++) {
            for (int x = 0; x < target; x++) {
                int x0 = (int)Math.Floor(x * scale), x1 = Math.Max(x0 + 1, (int)Math.Floor((x + 1) * scale));
                int y0 = (int)Math.Floor(y * scale), y1 = Math.Max(y0 + 1, (int)Math.Floor((y + 1) * scale));
                double sum = 0;
                int count = 0;
                for (int yy = y0; yy < Math.Min(y1, Size); yy++) {
                    for (int xx = x0; xx < Math.Min(x1, Size); xx++) {
                        sum += Grey[yy * Size + xx];
                        count++;
                    }
                }
                g[y * target + x] = (byte)Math.Round(count > 0 ? sum / count : 255);
            }
        }
        return new GinixImage(target, g);
    }
}


// The object: the picture as a thickness map of one material (black = the full thickness d, white = none; inverted
// on request), Width wide and centred on the beam, with the transmission o = exp(−(iδ + β) k d(x, y)). What is
// propagated is o − 1, which is zero outside the object (its finite support, plan §3). Sampled onto a grid by a
// pyramid of box averages of the complex transmission (averaging the transmission, not the thickness, as the carpet
// repo found for the lattice's edges), so a small object on a coarse grid doesn't alias.
public sealed class GinixObject {
    public readonly double Width;                                               // m
    private readonly int size;
    private readonly double[][] levelRe, levelIm;                               // o − 1 per pyramid level
    private readonly double[][] levelT;                                          // |o|² per level (the intensity behind it)
    private readonly int[] levelSize;

    public GinixObject(GinixImage image, bool invert, double thickness, double delta, double beta, double keV, double width) {
        Width = width;
        GinixImage square = Fft.IsPowerOfTwo(image.Size) ? image : image.ToPowerOfTwo();
        size = square.Size;
        double k = XRay.WaveNumber(keV);
        // a lookup per grey value
        var lre = new double[256];
        var lim = new double[256];
        var lt = new double[256];
        for (int g = 0; g < 256; g++) {
            double t = invert ? g / 255.0 : 1 - g / 255.0;
            double d = t * thickness;
            double amp = Math.Exp(-beta * k * d), phase = -delta * k * d;
            lre[g] = amp * Math.Cos(phase) - 1;
            lim[g] = amp * Math.Sin(phase);
            lt[g] = amp * amp;
        }
        int levels = 1;
        while ((size >> levels) >= 1) levels++;
        levelRe = new double[levels][];
        levelIm = new double[levels][];
        levelT = new double[levels][];
        levelSize = new int[levels];
        levelRe[0] = new double[size * size];
        levelIm[0] = new double[size * size];
        levelT[0] = new double[size * size];
        levelSize[0] = size;
        for (int i = 0; i < size * size; i++) {
            levelRe[0][i] = lre[square.Grey[i]];
            levelIm[0][i] = lim[square.Grey[i]];
            levelT[0][i] = lt[square.Grey[i]] - 1;                              // stored as |o|² − 1: zero outside
        }
        for (int l = 1; l < levels; l++) {
            int s = levelSize[l - 1] / 2;
            levelSize[l] = s;
            levelRe[l] = new double[s * s];
            levelIm[l] = new double[s * s];
            levelT[l] = new double[s * s];
            int p = levelSize[l - 1];
            for (int y = 0; y < s; y++) {
                for (int x = 0; x < s; x++) {
                    int a = 2 * y * p + 2 * x;
                    levelRe[l][y * s + x] = 0.25 * (levelRe[l - 1][a] + levelRe[l - 1][a + 1] + levelRe[l - 1][a + p] + levelRe[l - 1][a + p + 1]);
                    levelIm[l][y * s + x] = 0.25 * (levelIm[l - 1][a] + levelIm[l - 1][a + 1] + levelIm[l - 1][a + p] + levelIm[l - 1][a + p + 1]);
                    levelT[l][y * s + x] = 0.25 * (levelT[l - 1][a] + levelT[l - 1][a + 1] + levelT[l - 1][a + p] + levelT[l - 1][a + p + 1]);
                }
            }
        }
    }

    // o − 1 at grid points x_i = (i − n/2 + shift) dx (and the same for the rows, y downwards = the picture's rows),
    // bilinear on the pyramid level whose pixel matches dx; zero outside the picture. `intensity` (optional) gets
    // |o|² − 1 averaged the same way: the intensity just behind the object is the mean of |o|² over a pixel, not |mean o|²
    // (a pixel across a pure phase edge would otherwise darken)
    public void Sample(int n, double dx, double shift, double[] re, double[] im, double[] intensity = null) {
        Array.Clear(re, 0, n * n);
        Array.Clear(im, 0, n * n);
        if (intensity != null) Array.Clear(intensity, 0, n * n);
        double pixel = Width / size;
        int level = (int)Math.Round(Math.Log(Math.Max(1, dx / pixel), 2));
        level = Math.Max(0, Math.Min(levelSize.Length - 1, level));
        int s = levelSize[level];
        double[] lr = levelRe[level], li = levelIm[level], lt = levelT[level];
        double scale = s / Width;                                               // level pixels per metre
        var col = new int[n];
        var colW = new double[n];
        var colValid = new bool[n];
        for (int i = 0; i < n; i++) {
            double a = ((i - n / 2 + shift) * dx + Width / 2) * scale - 0.5;
            double a0 = Math.Floor(a);
            col[i] = (int)a0;
            colW[i] = a - a0;
            colValid[i] = a0 >= -1 && a0 < s;
        }
        for (int j = 0; j < n; j++) {
            if (!colValid[j]) continue;
            int y0 = col[j];
            double wy = colW[j];
            for (int i = 0; i < n; i++) {
                if (!colValid[i]) continue;
                int x0 = col[i];
                double wx = colW[i];
                double r = 0, m = 0, t = 0;
                for (int dy = 0; dy < 2; dy++) {
                    int y = y0 + dy;
                    if (y < 0 || y >= s) continue;
                    double wyy = dy == 0 ? 1 - wy : wy;
                    for (int dxx = 0; dxx < 2; dxx++) {
                        int x = x0 + dxx;
                        if (x < 0 || x >= s) continue;
                        double w = wyy * (dxx == 0 ? 1 - wx : wx);
                        r += w * lr[y * s + x];
                        m += w * li[y * s + x];
                        t += w * lt[y * s + x];
                    }
                }
                re[j * n + i] = r;
                im[j * n + i] = m;
                if (intensity != null) intensity[j * n + i] = t;
            }
        }
    }
}
