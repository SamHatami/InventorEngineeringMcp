using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Server;

[McpServerToolType]
internal sealed class TimingTools(ContributionStore store)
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

    [McpServerTool(Name="performance_evidence",ReadOnly=true,OpenWorld=false)]
    [Description("Look up measured Inventor 2027.2 operations by keyword, with boundaries, evidence and optimization cautions. Includes matching unreviewed local benchmark references separately.")]
    public string Evidence(string query,int? size=null)
    {
        if(string.IsNullOrWhiteSpace(query) || query.Length>100) throw new ArgumentException("Supply an operation.");
        using var data=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"knowledge","measurements.json")));
        var trials=data.RootElement.GetProperty("trials").EnumerateArray().ToArray();
        if(size!=null && !trials.Any(t=>t.GetProperty("size").GetInt32()==size)) throw new ArgumentException("Choose a measured size.");
        var micro=trials.Where(t=>(size==null || t.GetProperty("size").GetInt32()==size) &&
            t.GetProperty("operation").GetString()!.Contains(query.Trim(),StringComparison.OrdinalIgnoreCase)).Select(t=>
        {
            var operation=t.GetProperty("operation").GetString()!;
            var guidance=operation switch {
                "parameter collection"=>"Reacquire the collection per lookup vs retain it during one operation. Reacquire after document changes.",
                "parameter lookup"=>"Name vs index. Use an index only when order is proven. Do not trade stable identity for a small difference.",
                "numeric units"=>"Parse numeric mm expressions vs ConvertUnits from mm to cm. Expressions and equations still require parsing.",
                "custom properties"=>"Individual named reads vs GetPropertyInfo and a map. Verify coverage and fall back for omitted fields.",
                "independent parameter updates"=>"Update each write vs one final update. Includes transaction, verification and abort. Never defer across a dependency on rebuilt geometry.",
                _=>throw new InvalidDataException()
            };
            return new {trial=t,guidance,statistics=JsonSerializer.Deserialize<JsonElement>(Compare(operation,
                t.GetProperty("baselineMs").Deserialize<double[]>()!,t.GetProperty("candidateMs").Deserialize<double[]>()!))};
        });
        var cases=new[]{
            new {operation="Batch three linked edits",boundary="Three complete launches through exit versus one session, including 8 s readiness per host, excluding queue",
                baseline="Three fresh hosts",candidate="One private batch",baselineMs=new[]{123520},candidateMs=new[]{70170},
                advice="Reuse only for independent verified copies of the same inputs. Single comparison, fresh first. Do not extrapolate.",
                source="evidence/linked-validation.json"},
            new {operation="Apply three linked edits",boundary="Individual broker Apply through verified reopen only, excluding startup",
                baseline="Fresh host per edit",candidate="One private batch",baselineMs=new[]{6948,6962,6900},candidateMs=new[]{6863,6643,6680},
                advice="Little difference in Apply latency. Measure host startup separately. Three jobs each.",
                source="evidence/linked-validation.json"}
        };
        return JsonSerializer.Serialize(new {build=data.RootElement.GetProperty("build"),micro,
            microScope="C# external STA, blank IPTs, warmup pair then five alternating pairs per size in ms. Source knowledge/measurements.json. No save or geometry rebuild workload.",
            linkedFixture="Two-state support leg 1030 to 1100 mm, identical BOM and reopening checks",
            measured=cases.Where(x=>size==null && x.operation.Contains(query.Trim(),StringComparison.OrdinalIgnoreCase)).Select(x=>new {
                trial=x,statistics=JsonSerializer.Deserialize<JsonElement>(Compare(x.operation,x.baselineMs.Select(v=>(double)v).ToArray(),x.candidateMs.Select(v=>(double)v).ToArray()))}),
            untrustedLocalMatches=store.Benchmarks(query)});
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
