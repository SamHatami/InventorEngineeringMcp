using Microsoft.Data.Sqlite;
using System.Text.RegularExpressions;

// A process-local, read-only snapshot for clients. The versioned Markdown is authoritative.
internal sealed class Catalog : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly object gate = new();

    public Catalog()
    {
        connection.Open();
        using var create = connection.CreateCommand();
        create.CommandText = "CREATE TABLE items(id TEXT PRIMARY KEY, category TEXT, body TEXT)";
        create.ExecuteNonQuery();
        Load("best-practices.md", "rule", @"^\| ([A-Z]\d+) ·|^\*\*(P1) ·");
        Load("native-evidence.md", "observation", @"^\| (E\d+) \|");
        Load("diagnostics.md","rule",@"^\| (R\d+) ·");
        Load("api-practices.md","rule",@"^\| (A\d+) ·");
        Load("mechanical.md", "fixture", @"^\| (M\d+) \|");
    }

    private void Load(string file, string category, string pattern)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "knowledge", file);
        foreach (var line in File.ReadLines(path))
        {
            var match = Regex.Match(line, pattern);
            if (!match.Success) continue;
            var id = match.Groups.Cast<Group>().Skip(1).First(g => g.Success).Value;
            using var insert = connection.CreateCommand();
            insert.CommandText = "INSERT INTO items VALUES ($id, $category, $body)";
            insert.Parameters.AddWithValue("$id", id);
            insert.Parameters.AddWithValue("$category", category);
            insert.Parameters.AddWithValue("$body", line.Trim('|',' '));
            insert.ExecuteNonQuery();
        }
    }

    public bool Contains(string id)
    {
        lock (gate)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT 1 FROM items WHERE id=$id";
            cmd.Parameters.AddWithValue("$id",id);
            return cmd.ExecuteScalar() is not null;
        }
    }

    public string Search(string query)
    {
        query = query.Trim();
        if (query.Length > 256) throw new ArgumentException("Query exceeds 256 characters.");
        lock (gate)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT category, body FROM items
                WHERE CASE WHEN EXISTS(SELECT 1 FROM items WHERE id=upper($q))
                     THEN id=upper($q) ELSE instr(lower(body),lower($q))>0 END
                ORDER BY category,id
                """;
            cmd.Parameters.AddWithValue("$q", query);
            using var rows = cmd.ExecuteReader();
            List<string> hits = [];
            while (rows.Read())
            {
                var prefix = rows.GetString(0) == "observation"
                    ? "Observed in isolated Inventor 2026.4 and 2027.2 fixtures only. " : "";
                hits.Add(prefix + rows.GetString(1));
            }
            return hits.Count == 0 ? "No matching entries." : string.Join("\n\n", hits);
        }
    }

    public void Dispose() => connection.Dispose();
}
