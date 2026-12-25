using System.Text.Json;
using System.Text.RegularExpressions;

internal static class PromptHook
{
    public static void Run()
    {
        try
        {
            using var json = JsonDocument.Parse(Console.OpenStandardInput());
            var root = json.RootElement;
            if (root.GetProperty("hook_event_name").GetString() != "UserPromptSubmit") return;
            var prompt = root.GetProperty("prompt").GetString();
            if (prompt is null || !Regex.IsMatch(prompt,
                @"(?i)\b(Inventor|iLogic|iProperties|ClientGraphics|ReferenceKeyManager|ComponentOccurrence|DrawingDocument|PartDocument|AssemblyDocument)\b|\.(iam|ipt|idw)\b"))
                return;
            using var catalog = new Catalog();
            var additionalContext = Procedure.Instructions + "\nRelevant Inventor guidance:\n" +
                Consultation.Brief(catalog,prompt);
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                hookSpecificOutput = new { hookEventName="UserPromptSubmit", additionalContext }
            }));
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            // Ignore malformed or unsupported hook payloads without echoing prompt text.
        }
    }
}
