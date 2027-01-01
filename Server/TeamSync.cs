using Microsoft.Extensions.Hosting;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

internal sealed record SyncStatus(string State, int Packets, DateTimeOffset? LastSuccess = null, string? Tree = null);

// The installed snapshot is ready before the first tool call. Network I/O never blocks stdio.
internal sealed class TeamSync(ContributionStore store, Catalog catalog) : BackgroundService
{
    private volatile SyncStatus status = new("off", 0);
    internal SyncStatus Status => status;
    internal object Summary()
    {
        var snapshot = status;
        return new {state=snapshot.State, packets=snapshot.Packets, lastSuccess=snapshot.LastSuccess, tree=snapshot.Tree};
    }

    internal static IEnumerable<TeamPacket> Bundle()
    {
        var assembly = typeof(TeamSync).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith("team/", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            yield return TeamPacket.Parse(name[5..], reader.ReadToEnd());
        }
    }

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        var mode = Environment.GetEnvironmentVariable("INVENTOR_ENGINEERING_SYNC")?.Trim().ToLowerInvariant();
        if (mode == "off") return Task.CompletedTask;
        try
        {
            status = new("bundled", store.ApplyTeam(catalog, Bundle()));
        }
        catch (Exception)
        {
            status = new("bundleRejected", 0);
        }
        // Unrecognized settings fail closed for network access.
        return mode is null or "" or "auto" ? base.StartAsync(cancellationToken) : Task.CompletedTask;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var gh = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"GitHub CLI","gh.exe");
        if (!Path.IsPathFullyQualified(gh) || !File.Exists(gh))
        {
            if (status.State == "bundled") status = status with {State="cliMissing"};
            return;
        }
        while (!stoppingToken.IsCancellationRequested)
        {
            await RefreshAsync(ct => ReadMain(gh, ct), stoppingToken);
            await Task.Delay(TimeSpan.FromMinutes(status.State == "current" ? 30 : 5), stoppingToken);
        }
    }

    internal async Task RefreshAsync(Func<CancellationToken,Task<string>> read, CancellationToken stop)
    {
        var failure = "unavailable";
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            var json = await read(timeout.Token);
            stop.ThrowIfCancellationRequested();
            failure = "rejected";
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("errors",out _)) throw new InvalidDataException();
            var tree = root.GetProperty("data").GetProperty("repository").GetProperty("object");
            var oid = tree.GetProperty("oid").GetString();
            if (oid is null || oid.Length != 40 || !oid.All(char.IsAsciiHexDigit)) throw new InvalidDataException();
            if (status.Tree != oid)
            {
                var entries = tree.GetProperty("entries").EnumerateArray()
                    .Where(e => e.GetProperty("name").GetString()!.EndsWith(".json",StringComparison.OrdinalIgnoreCase));
                var packets = entries.Select(entry =>
                {
                    var blob = entry.GetProperty("object");
                    if (entry.GetProperty("mode").GetInt32() != 33188 || blob.GetProperty("isTruncated").GetBoolean())
                        throw new InvalidDataException();
                    return TeamPacket.Parse(entry.GetProperty("name").GetString()!,blob.GetProperty("text").GetString()!);
                });
                status = new("current", store.ApplyTeam(catalog, packets), DateTimeOffset.UtcNow, oid);
            }
            else status = status with {State="current", LastSuccess=DateTimeOffset.UtcNow};
        }
        catch (Exception) when (!stop.IsCancellationRequested)
        {
            // Diagnostics may contain credentials, paths or private text. Return a fixed state only.
            status = status with {State=failure};
        }
    }

    // Only a constant, read-only query goes out. gh handles authentication for github.com.
    private const string Query = """
        query { repository(owner:"SamHatami", name:"InventorEngineeringMcp") { object(expression:"refs/heads/main:team") { ... on Tree { oid entries { name mode object { ... on Blob { isTruncated text } } } } } } }
        """;

    private static async Task<string> ReadMain(string gh, CancellationToken ct)
    {
        var start = new ProcessStartInfo(gh)
        {
            UseShellExecute=false, CreateNoWindow=true, WorkingDirectory=AppContext.BaseDirectory,
            RedirectStandardInput=true, RedirectStandardOutput=true, RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8,
            ArgumentList={"api","graphql","--hostname","github.com","-f","query="+Query}
        };
        start.Environment["GH_PROMPT_DISABLED"]="1";
        start.Environment["GH_NO_UPDATE_NOTIFIER"]="1";
        start.Environment.Remove("GH_DEBUG");
        using var process = Process.Start(start)!;
        process.StandardInput.Close();
        try
        {
            var drain = process.StandardError.BaseStream.CopyToAsync(Stream.Null,ct);
            var response = new StringBuilder();
            var buffer = new char[16384];
            int length;
            while ((length = await process.StandardOutput.ReadAsync(buffer.AsMemory(),ct)) != 0)
            {
                if (response.Length + length > 8_000_000) throw new InvalidDataException();
                response.Append(buffer,0,length);
            }
            await process.WaitForExitAsync(ct);
            await drain;
            if (process.ExitCode != 0) throw new IOException();
            return response.ToString();
        }
        finally
        {
            if (!process.HasExited) process.Kill();
        }
    }
}
