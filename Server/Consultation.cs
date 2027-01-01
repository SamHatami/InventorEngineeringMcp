using ModelContextProtocol;
using System.Text.Json;
using System.Text.RegularExpressions;

internal sealed class Consultation(Catalog catalog, ContributionStore store, TeamSync sync)
{
    private static readonly (string Pattern,string Ids)[] Topics =
    [
        ("brep|surfacebody|solid|topology|surfacebody\\.issolid","A1"),
        ("brep|face|surface|face\\.surfacetype","A2"),
        ("edge|curve|edge\\.geometrytype","A3"),
        ("proxy|occurrencepath|faceproxy\\.containingoccurrence","A4"),
        ("transientbrep|boolean|transientbrep\\.copy","A5"),
        ("transientbrep|boolean|transientbrep\\.doboolean","A6"),
        ("matrix|transform|position|matrix\\.transformby","A7"),
        ("constraint|mate|assemblyconstraints\\.addmateconstraint","A8"),
        ("constraint|insertconstraint|assemblyconstraints\\.addinsertconstraint","A9"),
        ("constraint|healthstatus|assemblyconstraint\\.healthstatus","A10"),
        ("position|transformation|componentoccurrence\\.transformation","A11"),
        ("modelstate|membereditscope|modelstates\\.membereditscope","A12"),
        ("modelstate|factorydocument|modelstate\\.factorydocument","A13"),
        ("modelstate|substitute|componentoccurrence\\.activemodelstate","A14"),
        ("sheetmetal|flatpattern|unfold|sheetmetalcomponentdefinition\\.hasflatpattern","A15"),
        ("sheetmetal|unfold|sheetmetalcomponentdefinition\\.unfold","A16"),
        ("flatpattern|bend|dxf|flatpattern\\.exitedit","A17"),
        ("dxf|dataio|dataio\\.writedatatofile","A18"),
        ("drawingview|drawingcurves|drawingview\\.referenceddocumentdescriptor","A19"),
        ("dimension|override|drawingdimension\\.modelvalueoverridden","A20"),
        ("dimension|hidevalue|drawingdimension\\.hidevalue","A21"),
        ("deferupdates|drawing|drawingsettings\\.deferupdates","A22"),
        ("interaction|escape|cancel|interactionevents\\.onterminate","A23"),
        ("graphics|overlay|graphicsnode\\.delete","A24"),
        ("event|saveas|applicationevents\\.onsavedocument","A25"),
        ("apprentice|headless|apprenticeservercomponent\\.open","A26"),
        ("apprentice|migration|apprenticeserverdocument\\.needsmigrating","A27"),
        ("referencekey|topology|referencekeymanager\\.bindkeytoobject","A28"),
        ("referencekey|keycontext|referencekeymanager\\.releasekeycontext","A29"),
        ("mass|inertia|massproperties\\.massoverridden","A30"),
        ("propertyset|iproperty|propertyset\\.internalname","A31"),
        ("descriptor|reference|documentdescriptor\\.referenceinternalnamedifferent","A32"),
        ("update2|recompute|rebuild|healthstatus", "T2 G3 T3"),
        ("save2|saveas|save|dirty|relocat|export|packag", "F2 F1 F3 T2"),
        ("drawing|idw|dwg|drawingview|annotation|dimension|pdf", "D1 D2 P5 F2"),
        ("transaction|abort|undo|rollback", "T1 T3 T2"),
        ("propert(yset|ies)|iproperty|batch|bulk", "P2 P3 P1"),
        ("perf|bench|cache|latency|speed|optim|slow", "P1 P3 P4"),
        ("thread|async|marshal|comobject|session|worker", "H1 H2 H4"),
        ("hidden|close|open|release|invisible", "H2 H3"),
        ("silent|screenupdating|setting", "H5"),
        ("parameter|unit|degree|radian|convert", "G1 G2"),
        ("mass|volume|solid|partdocument|extrude|ipt\\b", "G3 G1 M1"),
        ("assembl|occurrence|proxy|modelstate|interference|iam\\b", "G4 G5 M2"),
        ("referencekey|topology|face|edge", "G5 G3"),
        ("interaction|graphics|events|selection|overlay", "V1 V2 V3")
    ];

    private static string[] Match(Catalog catalog, string input)
    {
        var exact = input.Trim().ToUpperInvariant();
        if (exact.Length <= 6 && catalog.Contains(exact)) return [exact];
        var matches = Topics.Where(t => Regex.IsMatch(input,t.Pattern,RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            .SelectMany(t => t.Ids.Split(' ')).Distinct().ToArray();
        var ids=matches.Where(id=>id.StartsWith('A')).Take(3)
            .Concat(matches.Where(id=>!id.StartsWith('A'))).Concat(matches).Distinct().Take(6).ToArray();
        return ids.Length == 0 ? ["H1","H2","T2"] : ids;
    }

    internal static string Brief(Catalog catalog, string input) =>
        string.Join("\n",Match(catalog,input).Select(id => catalog.Search(id).Split('|')).Select(parts =>
            parts.Length > 1 ? parts[0].Trim() + " — " + parts[1].Trim() : parts[0]));

    internal string Advice(string input) =>
        "\nReviewed guidance (search_knowledge by ID for sources):\n" + Brief(catalog,input);

    public string Consult(string task, int? year)
    {
        if (string.IsNullOrWhiteSpace(task) || task.Length > 1500 || year is not (null or 2026 or 2027))
            throw new McpException("Supply a short Inventor task and optionally 2026 or 2027.");
        var ids = Match(catalog,task);
        return JsonSerializer.Serialize(new
        {
            consultationId=store.Track("consult",year),
            targetYear = year,
            guidance = ids.Select(catalog.Search),
            teamSync = sync.Summary(),
            provisional = store.Related(task,ids),
            next = Procedure.Instructions
        });
    }
}
