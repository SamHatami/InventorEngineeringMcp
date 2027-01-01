using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

internal sealed record TeamPacket(string Id, string Raw, string Fingerprint, string? Parent, string Status)
{
    internal static TeamPacket Parse(string name, string raw)
    {
        if (raw.Length > 200000 || !Regex.IsMatch(name, @"\AC-[0-9a-f]{32}\.json\z"))
            throw new InvalidDataException("Invalid team file");
        using var doc = JsonDocument.Parse(raw);
        var root = doc.RootElement;
        ProfileTools.CheckKeys(root);
        var record = root.GetProperty("untrusted");
        var id = record.GetProperty("id").GetString()!;
        if (name != id + ".json") throw new InvalidDataException("Receipt and filename disagree");
        var target = record.GetProperty("target").GetString();
        var category = record.GetProperty("category").GetString();
        if (category == "validation")
        {
            if (target is null || target != record.GetProperty("api").GetString())
                throw new InvalidDataException("Invalid validation target");
        }
        else if (target is not null) throw new InvalidDataException("Unexpected target");
        if (category == "proposal") target = record.GetProperty("evidence").GetProperty("source").GetString();
        // Never allow a foreign receipt to address an arbitrary local record.
        string? parent = target?.Trim().StartsWith("C-", StringComparison.OrdinalIgnoreCase) == true ? target : null;
        var digest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(root)));
        return new(id, raw, digest, parent, record.GetProperty("status").GetString()!);
    }
}

internal sealed partial class ContributionStore
{
    internal string ResolveReceipt(string id)
    {
        if (!id.StartsWith("C-", StringComparison.Ordinal) || batch != null) return id;
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT local FROM team_receipts WHERE source=$id";
        cmd.Parameters.AddWithValue("$id",id);
        return (string?)cmd.ExecuteScalar() ?? id;
    }

    internal string? TeamSource(string local)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT source FROM team_receipts WHERE local=$id ORDER BY source LIMIT 1";
        cmd.Parameters.AddWithValue("$id",local);
        return (string?)cmd.ExecuteScalar();
    }

    // Append-only. Old clients can replay an older bundle without reverting newer evidence.
    internal int ApplyTeam(Catalog catalog, IEnumerable<TeamPacket> snapshot)
    {
        var pending = snapshot.ToDictionary(p => p.Id);
        if (pending.Count is 0 or > 2000) throw new InvalidDataException("Invalid team size");
        using var db = Open();
        using var transaction = db.BeginTransaction(deferred:false);
        using var cmd = db.CreateCommand();
        cmd.Transaction = transaction;
        var mapped = new Dictionary<string,string>();
        cmd.CommandText = "SELECT source,local,fingerprint FROM team_receipts";
        using (var row = cmd.ExecuteReader())
        {
            while (row.Read())
            {
                var id = row.GetString(0);
                if (!pending.Remove(id, out var saved)) continue;
                if (saved.Fingerprint != row.GetString(2))
                    throw new InvalidDataException("A published receipt was modified");
                mapped.Add(id, row.GetString(1));
            }
        }

        var importer = new TeamTools(new ContributionStore(connectionString, transaction), catalog);
        while (pending.Count > 0)
        {
            var ready = pending.Values.Where(p => p.Parent is null || mapped.ContainsKey(p.Parent)).ToArray();
            if (ready.Length == 0) throw new InvalidDataException("Missing or cyclic parent");
            foreach (var packet in ready)
            {
                var parent = packet.Parent is null ? null : mapped[packet.Parent];
                var receipt = JsonSerializer.Deserialize<JsonElement>(importer.Import(packet.Raw, parent));
                if (receipt.GetProperty("status").GetString() != packet.Status)
                    throw new InvalidDataException("Incorrect evidence status");
                var local = receipt.GetProperty("id").GetString()!;
                cmd.CommandText = "SELECT 1 FROM records WHERE id=$source AND id<>$local";
                cmd.Parameters.Clear();
                cmd.Parameters.AddWithValue("$source",packet.Id);
                cmd.Parameters.AddWithValue("$local",local);
                if (cmd.ExecuteScalar() is not null) throw new InvalidDataException("Local ID conflict");
                cmd.CommandText = "INSERT INTO team_receipts(source,local,fingerprint) VALUES($source,$local,$hash)";
                cmd.Parameters.AddWithValue("$hash",packet.Fingerprint);
                cmd.ExecuteNonQuery();
                mapped.Add(packet.Id, local);
                pending.Remove(packet.Id);
            }
        }
        cmd.Parameters.Clear();
        cmd.CommandText = "SELECT COUNT(*) FROM team_receipts";
        var cached = Convert.ToInt32(cmd.ExecuteScalar());
        transaction.Commit();
        return cached;
    }
}
