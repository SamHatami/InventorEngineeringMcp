using Microsoft.Data.Sqlite;
using ModelContextProtocol;
using System.Text.Json;
using System.Text.RegularExpressions;

internal sealed partial class ContributionStore
{
    private readonly string connectionString;
    // A snapshot uses its own store instance so other tool calls never join its transaction.
    private readonly SqliteTransaction? batch;
    private ContributionStore(string connectionString, SqliteTransaction batch)
    {
        this.connectionString = connectionString;
        this.batch = batch;
    }
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public ContributionStore()
    {
        var folder = Environment.GetEnvironmentVariable("INVENTOR_ENGINEERING_HOME") ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"InventorEngineeringMcp");
        Directory.CreateDirectory(folder);
        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(folder,"contributions.db"), DefaultTimeout = 5, Pooling = false
        }.ToString();
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS usage(id TEXT PRIMARY KEY,kind TEXT NOT NULL,year INTEGER NOT NULL,parent TEXT,bound INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS decisions(review TEXT NOT NULL,ordinal INTEGER NOT NULL,rule TEXT NOT NULL,outcome TEXT,PRIMARY KEY(review,ordinal));
            CREATE TABLE IF NOT EXISTS live(id TEXT PRIMARY KEY, payload TEXT NOT NULL, shared INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS records(
              id TEXT PRIMARY KEY, category TEXT NOT NULL, api TEXT NOT NULL, version TEXT NOT NULL,
              status TEXT NOT NULL, target TEXT, identity TEXT NOT NULL UNIQUE,
              payload TEXT NOT NULL, created TEXT NOT NULL, schema_version INTEGER NOT NULL DEFAULT 1
            );
            CREATE INDEX IF NOT EXISTS by_target ON records(target);
            CREATE TABLE IF NOT EXISTS team_receipts(
              source TEXT PRIMARY KEY, local TEXT NOT NULL REFERENCES records(id), fingerprint TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS team_local ON team_receipts(local);
            """;
        command.ExecuteNonQuery();
        AddImportedColumn(db);
    }

    // Null marks records saved before origin was tracked.
    private static void AddImportedColumn(SqliteConnection db)
    {
        using var transaction = db.BeginTransaction(deferred:false);
        using var command = db.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT count(*) FROM pragma_table_info('records') WHERE name='imported'";
        if (Convert.ToInt32(command.ExecuteScalar()) == 0)
        {
            command.CommandText = "ALTER TABLE records ADD COLUMN imported INTEGER";
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    private SqliteConnection Open()
    {
        var db = new SqliteConnection(connectionString);
        db.Open();
        return db;
    }

    internal static string Normalize(string text) => Regex.Replace(text.Trim(),@"\s+"," ").ToUpperInvariant();

    internal string Save(string category, string api, string version, string status, object data,
        string? target = null, string? runId = null, bool imported = false)
    {
        var payload = JsonSerializer.Serialize(data,Json);
        var key = JsonSerializer.Serialize(new[]{category, Normalize(api),version,target,
            runId is null ? payload : Normalize(runId)});
        using var owned = batch is null ? Open() : null;
        using var transaction = owned?.BeginTransaction();
        using var cmd = (owned ?? batch!.Connection!).CreateCommand();
        cmd.Transaction = batch ?? transaction;
        cmd.CommandText = """
            INSERT INTO records(id,category,api,version,status,target,identity,payload,created,imported)
            VALUES($id,$category,$api,$version,$status,$target,$key,$payload,$time,$imported)
            ON CONFLICT(identity) DO NOTHING;
            """;
        cmd.Parameters.AddWithValue("$id","C-"+Guid.NewGuid().ToString("N"));
        cmd.Parameters.AddWithValue("$category",category);
        cmd.Parameters.AddWithValue("$api",api);
        cmd.Parameters.AddWithValue("$version",version);
        cmd.Parameters.AddWithValue("$status",status);
        cmd.Parameters.AddWithValue("$target",(object?)target ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$key",key);
        cmd.Parameters.AddWithValue("$payload",payload);
        cmd.Parameters.AddWithValue("$time",DateTimeOffset.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$imported",imported);
        var duplicate = cmd.ExecuteNonQuery() == 0;
        cmd.CommandText = "SELECT id,payload,imported FROM records WHERE identity=$key";
        string id;
        bool? origin;
        using (var row = cmd.ExecuteReader())
        {
            row.Read();
            id = row.GetString(0);
            origin = Imported(row,2);
            if (row.GetString(1) != payload)
                throw new McpException("Run ID already has different evidence. Inspect the original record.");
        }
        transaction?.Commit();
        return JsonSerializer.Serialize(new { id,category,status,version,target,duplicate,imported=origin,review="local, unreviewed" });
    }

    private static bool? Imported(SqliteDataReader row,int column) => row.IsDBNull(column) ? null : row.GetBoolean(column);

    internal List<JsonElement> Benchmarks(string query)
    {
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT id FROM records WHERE category='benchmark' AND instr(lower(api||' '||payload),lower($q))>0 ORDER BY created DESC LIMIT 10";
        cmd.Parameters.AddWithValue("$q",query.Trim());
        using var row=cmd.ExecuteReader();
        var results=new List<JsonElement>();
        while(row.Read()) results.Add(JsonSerializer.Deserialize<JsonElement>(Read(row.GetString(0),null)));
        return results;
    }

    internal bool Exists(string id)
    {
        using var owned = batch is null ? Open() : null;
        using var cmd = (owned ?? batch!.Connection!).CreateCommand();
        cmd.Transaction = batch;
        cmd.CommandText = "SELECT 1 FROM records WHERE id=$id AND category <> 'validation'";
        cmd.Parameters.AddWithValue("$id",id);
        return cmd.ExecuteScalar() is not null;
    }

    private const string Summary = """
        SELECT r.id,r.category,r.api,r.version,r.status,r.target,r.created,
          (SELECT count(*) FROM records v WHERE v.target=r.id AND v.status='confirm'),
          (SELECT count(*) FROM records v WHERE v.target=r.id AND v.status='challenge'),
          r.imported
        FROM records r
        """;

    internal List<object> Related(string query, string[]? ids = null, int offset = 0, bool brief = true)
    {
        var words = Regex.Matches(query,@"[\p{L}\p{N}_-]{2,}")
            .Select(m=>m.Value.ToLowerInvariant()).Where(w=>w is not ("inventor" or "the" or "and" or "for" or "in" or "to" or "api"))
            .Distinct().Take(12).ToList();
        if (ids is not null) words.AddRange(ids.Select(id=>id.ToLowerInvariant()));
        if (words.Count == 0 && query.Length > 0) words.Add(query.ToLowerInvariant());
        using var db = Open();
        using var cmd = db.CreateCommand();
        var terms = new List<string>();
        foreach (var word in words)
        {
            var name = "$w" + terms.Count;
            cmd.Parameters.AddWithValue(name,word);
            terms.Add($"(instr(lower(r.api),{name})>0 OR instr(lower(r.payload),{name})>0 OR lower(coalesce(r.target,''))={name} OR lower(r.id)={name})");
        }
        var score = terms.Count == 0 ? "(1+0)" : string.Join("+",terms);
        cmd.CommandText = Summary + $" WHERE ({score})>0 ORDER BY ({score}) DESC,r.created DESC,r.id LIMIT 20 OFFSET $offset";
        cmd.Parameters.AddWithValue("$offset",offset);
        using var row = cmd.ExecuteReader();
        var results = new List<object>();
        while (row.Read())
        {
            var id = row.GetString(0);
            var category = row.GetString(1);
            var version = row.GetString(3);
            var challenges = row.GetInt64(8);
            var status = challenges > 0 ? "disputed" : row.GetString(4);
            var target = row.IsDBNull(5) ? null : row.GetString(5);
            if (brief) results.Add(new {id,category,version,status,target,imported=Imported(row,9)});
            else results.Add(new {id,category,version,status,target,api=row.GetString(2),created=row.GetString(6),
                confirmations=row.GetInt64(7),challenges,imported=Imported(row,9)});
        }
        return results;
    }

    internal string Read(string id, string? reviewed)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT id,category,api,version,status,created,payload,target,schema_version,imported
            FROM records WHERE id=$id OR target=$id ORDER BY created,id
            """;
        cmd.Parameters.AddWithValue("$id",id);
        using var row = cmd.ExecuteReader();
        var records = new List<object>();
        var disputed = false;
        while (row.Read())
        {
            disputed |= row.GetString(4) == "challenge";
            records.Add(new { id=row.GetString(0), category=row.GetString(1), api=row.GetString(2),
                version=row.GetString(3), status=row.GetString(4), created=row.GetString(5),
                evidence=JsonSerializer.Deserialize<JsonElement>(row.GetString(6)),
                target=row.IsDBNull(7) ? null : row.GetString(7), schemaVersion=row.GetInt32(8),imported=Imported(row,9)});
        }
        if (records.Count == 0 && reviewed is null) throw new McpException("Unknown contribution or reviewed ID.");
        return JsonSerializer.Serialize(new {id,reviewed,disputed,untrustedLocalEvidence=records});
    }
}
