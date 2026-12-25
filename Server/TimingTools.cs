using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Server;

[McpServerToolType]
internal sealed class TimingTools
{
    [McpServerTool(Name="compare_timings",ReadOnly=true,OpenWorld=false)]
    [Description("Compare two sets of elapsed milliseconds for the same operation, host, fixture and boundaries. Use separate calls for cold, warm and end-to-end runs. Returns descriptive statistics only.")]
    public string Compare(string operation, double[] baselineMs, double[] candidateMs)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        var baseline = Summary(baselineMs);
        var candidate = Summary(candidateMs);
        return JsonSerializer.Serialize(new
        {
            operation, baseline, candidate,
            medianReductionPercent = 100 * (1 - candidate.medianMs / baseline.medianMs),
            speedup = baseline.medianMs / candidate.medianMs,
            caveat = Math.Min(baseline.n,candidate.n) < 5
                ? "Small sample. Do not generalize."
                : "Nearest-rank p95. Verify comparable workloads and equivalent outputs separately."
        });
    }

    private static Sample Summary(double[] values)
    {
        if (values.Length is < 1 or > 10000 || values.Any(x=>!double.IsFinite(x) || x is < 1e-9 or > 1e15))
            throw new ArgumentException("Supply 1–10000 positive elapsed times in milliseconds.");
        var sorted = values.Order().ToArray();
        int n = sorted.Length;
        var median = (sorted[(n-1)/2] + sorted[n/2]) / 2;
        return new Sample(n,median,sorted[(int)Math.Ceiling(0.95*n)-1]);
    }

    private sealed record Sample(int n,double medianMs,double p95Ms);
}
