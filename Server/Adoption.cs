using System.ComponentModel;
using System.Text.Json;
using System.Text.RegularExpressions;
using ModelContextProtocol.Server;

internal sealed partial class ContributionStore
{
    internal string Track(string kind,int? year,string? consult=null,string? review=null)
    {
        var id=Guid.NewGuid().ToString("N");
        using var db=Open();
        using var tx=db.BeginTransaction();
        using var cmd=db.CreateCommand();
        cmd.Transaction=tx;
        cmd.Parameters.AddWithValue("$id",id);
        cmd.Parameters.AddWithValue("$kind",kind);
        cmd.Parameters.AddWithValue("$year",year??0);
        cmd.Parameters.AddWithValue("$parent",(object?)consult??DBNull.Value);
        if(consult!=null)
        {
            cmd.CommandText="SELECT 1 FROM usage WHERE id=$parent AND kind='consult' AND year IN (0,$year)";
            if(cmd.ExecuteScalar()==null) throw new ArgumentException("Unknown consultation or wrong year");
        }
        bool bound=review?.Split('\n')[0].EndsWith("Compilation errors: 0.",StringComparison.Ordinal)??false;
        cmd.Parameters.AddWithValue("$bound",bound);
        cmd.CommandText="INSERT INTO usage VALUES($id,$kind,$year,$parent,$bound)";
        cmd.ExecuteNonQuery();
        if(review!=null)
        {
            cmd.CommandText="INSERT INTO decisions(review,ordinal,rule) VALUES($id,$n,$rule)";
            var seq=cmd.Parameters.Add("$n",Microsoft.Data.Sqlite.SqliteType.Integer);
            var rule=cmd.Parameters.Add("$rule",Microsoft.Data.Sqlite.SqliteType.Text);
            int i=0;
            foreach(Match match in Regex.Matches(review,@"(?m)^L\d+ ([A-Z]\d+): ").Take(int.Parse(Regex.Match(review,@"Findings: (\d+)").Groups[1].Value)))
            {
                seq.Value=++i; rule.Value=match.Groups[1].Value;
                cmd.ExecuteNonQuery();
            }
        }
        tx.Commit();
        return id;
    }

    internal string Decide(string reviewId,int finding,string outcome)
    {
        if(outcome is not ("accepted" or "false_positive" or "deferred" or "prevented"))
            throw new ArgumentException("Unknown outcome");
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="UPDATE decisions SET outcome=$o WHERE review=$r AND ordinal=$n AND (outcome IS NULL OR outcome=$o)";
        cmd.Parameters.AddWithValue("$o",outcome);
        cmd.Parameters.AddWithValue("$r",reviewId);
        cmd.Parameters.AddWithValue("$n",finding);
        if(cmd.ExecuteNonQuery()!=1) throw new ArgumentException("Unknown finding or conflicting decision");
        return JsonSerializer.Serialize(new {reviewId,finding,outcome});
    }

    internal string ReviewHistory(string consultationId,int? year)
    {
        if(year is not (null or 2026 or 2027) || !Guid.TryParseExact(consultationId,"N",out _))
            throw new ArgumentException("Expected a consultation ID and supported year");
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.Parameters.AddWithValue("$parent",consultationId);
        cmd.Parameters.AddWithValue("$year",year??0);
        cmd.CommandText="SELECT 1 FROM usage WHERE id=$parent AND kind='consult' AND ($year=0 OR year IN (0,$year))";
        if(cmd.ExecuteScalar()==null) throw new ArgumentException("Unknown consultation or wrong year");
        cmd.CommandText="SELECT id,year,bound FROM usage WHERE parent=$parent AND kind='review' AND ($year=0 OR year=$year) ORDER BY rowid";
        using var reader=cmd.ExecuteReader();
        var rows=new List<object>();
        while(reader.Read()) rows.Add(new {reviewId=reader.GetString(0),year=reader.GetInt32(1),bound=reader.GetBoolean(2)});
        return JsonSerializer.Serialize(new {consultationId,history=rows});
    }

    internal string UsageSummary(int? year)
    {
        if(year is not (null or 2026 or 2027)) throw new ArgumentException("Unsupported year");
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.Parameters.AddWithValue("$year",year??0);
        int Count(string condition)
        {
            cmd.CommandText="SELECT COUNT(*) FROM usage WHERE ($year=0 OR year=$year) AND "+condition;
            return Convert.ToInt32(cmd.ExecuteScalar());
        }
        int consultations=Count("kind='consult'"),reviews=Count("kind='review'"),
            linked=Count("kind='review' AND parent IS NOT NULL"),bound=Count("kind='review' AND bound=1");
        cmd.CommandText="""
            SELECT rule,coalesce(outcome,'pending'),count(*) FROM decisions JOIN usage ON usage.id=review
            WHERE $year=0 OR year=$year GROUP BY rule,outcome ORDER BY rule,outcome
            """;
        using var reader=cmd.ExecuteReader();
        var rows=new List<object>();
        while(reader.Read()) rows.Add(new {rule=reader.GetString(0),outcome=reader.GetString(1),count=reader.GetInt32(2)});
        return JsonSerializer.Serialize(new {consultations,reviews,linked,bound,decisions=rows,
            limits="Local call counts only. Unobserved tasks are unknown. Decisions are self-reported, not independently verified."});
    }
}

[McpServerToolType]
internal sealed class Adoption(ContributionStore store)
{
    [McpServerTool(Name="record_review_outcome",Destructive=false,Idempotent=true,OpenWorld=false)]
    [Description("Record a confirmed human disposition for one displayed finding by reviewId and one-based finding ordinal. Use accepted, false_positive, prevented or deferred. Never infer a decision from silence.")]
    public string Record(string reviewId,int finding,string outcome)=>store.Decide(reviewId,finding,outcome);

    [McpServerTool(Name="adoption_report",ReadOnly=true,OpenWorld=false)]
    [Description("Local consultation and review counts, reviews linked to consultations, binding success and dispositions by rule. Optional target year. Supply consultationId for its local review ID history instead of totals.")]
    public string Report(int? year=null,string? consultationId=null)=>
        consultationId==null ? store.UsageSummary(year) : store.ReviewHistory(consultationId,year);
}
