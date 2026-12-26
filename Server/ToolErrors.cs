using System.Text.Json;
using Microsoft.Data.Sqlite;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

// The SDK forwards only McpException text. Convert expected failures so a client can correct its call.
internal static class ToolErrors
{
    internal static McpRequestHandler<CallToolRequestParams,CallToolResult> Filter(
        McpRequestHandler<CallToolRequestParams,CallToolResult> next) => async (context,token) =>
    {
        try { return await next(context,token); }
        catch(Exception e) when(Describe(e) is { } message) { throw new McpException(message,e); }
    };

    // Other exceptions, file access included, can carry local paths. The SDK keeps those generic.
    internal static string? Describe(Exception e) => e switch
    {
        McpException => null,
        KeyNotFoundException => "A required field is missing from the supplied JSON.",
        JsonException => "Invalid JSON. " + e.Message,
        SqliteException => "Local evidence store failed. " + e.Message,
        ArgumentException or InvalidOperationException or InvalidDataException => e.Message,
        _ => null
    };
}
