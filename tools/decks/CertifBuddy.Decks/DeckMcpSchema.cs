using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;

namespace CertifBuddy.Decks;

internal static class DeckMcpSchema
{
    internal static Tool MakePortable(Tool tool)
    {
        var schema = JsonNode.Parse(tool.InputSchema.GetRawText())!.AsObject();
        if (schema["properties"] is not JsonObject properties)
        {
            return tool;
        }

        var changed = false;
        foreach (var property in properties.Select(entry => entry.Value).OfType<JsonObject>())
        {
            if (property["type"] is not JsonArray types || types.Count != 2
                || !types.Any(type => type?.GetValue<string>() == "string")
                || !types.Any(type => type?.GetValue<string>() == "null")
                || property.ContainsKey("anyOf"))
            {
                continue;
            }

            property.Remove("type");
            property["anyOf"] = new JsonArray(
                new JsonObject { ["type"] = "string" },
                new JsonObject { ["type"] = "null" });
            changed = true;
        }

        return !changed ? tool : new Tool
        {
            Name = tool.Name,
            Title = tool.Title,
            Description = tool.Description,
            InputSchema = JsonSerializer.SerializeToElement(schema),
            OutputSchema = tool.OutputSchema,
            Annotations = tool.Annotations,
            Icons = tool.Icons,
            Meta = tool.Meta
        };
    }
}
