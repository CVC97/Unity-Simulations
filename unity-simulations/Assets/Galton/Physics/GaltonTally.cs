using System;
using System.Collections.Generic;


// The statistics of what has landed (galton_plan.md §3): counts per bin, N, the measured mean and standard deviation of
// the bin number k, and what the binomial distribution expects. For the sample tab also the samples' means.
public sealed class GaltonTally {
    public readonly int Rows;
    public readonly double P;
    public readonly int[] Counts;
    public int N { get; private set; }
    private double sum, sumSquares;

    public GaltonTally(int rows, double p) {
        Rows = rows;
        P = p;
        Counts = new int[rows + 1];
    }

    public void Add(int k) {
        Counts[k]++;
        N++;
        sum += k;
        sumSquares += (double)k * k;
    }

    public void Clear() {
        Array.Clear(Counts, 0, Counts.Length);
        N = 0;
        sum = sumSquares = 0;
    }

    public double Mean => N > 0 ? sum / N : double.NaN;
    // the sample standard deviation (N − 1)
    public double StandardDeviation => N > 1 ? Math.Sqrt(Math.Max(0, (sumSquares - sum * sum / N) / (N - 1))) : double.NaN;
    public double StandardError => N > 1 ? StandardDeviation / Math.Sqrt(N) : double.NaN;

    public double ExpectedMean => Rows * P;
    public double ExpectedSd => Math.Sqrt(Rows * P * (1 - P));
    public double ExpectedStandardError(int n) => n > 0 ? ExpectedSd / Math.Sqrt(n) : double.NaN;
    public double ExpectedCount(int k, int total) => total * GaltonBoard.BinomialProbability(Rows, k, P);
    // the scatter of a bin's count about its expectation: √(N p_k (1 − p_k))
    public double ExpectedScatter(int k, int total) {
        double pk = GaltonBoard.BinomialProbability(Rows, k, P);
        return Math.Sqrt(total * pk * (1 - pk));
    }

    // the normal approximation's density per bin (for the dashed curve): N / (σ √2π) · exp(−(k − np)² / 2σ²)
    public double NormalCount(double k, int total) {
        double s = ExpectedSd;
        if (s <= 0) return 0;
        double z = (k - ExpectedMean) / s;
        return total / (s * Math.Sqrt(2 * Math.PI)) * Math.Exp(-0.5 * z * z);
    }
}


// The samples' means (Stichprobe): each sample of N balls gives one mean; their scatter is σ/√N.
public sealed class GaltonSamples {
    public readonly List<double> Means = new List<double>();
    private double sum, sumSquares;

    public void Add(double mean) {
        Means.Add(mean);
        sum += mean;
        sumSquares += mean * mean;
    }

    public int Count => Means.Count;
    public double Mean => Count > 0 ? sum / Count : double.NaN;
    public double StandardDeviation => Count > 1 ? Math.Sqrt(Math.Max(0, (sumSquares - sum * sum / Count) / (Count - 1))) : double.NaN;
}
