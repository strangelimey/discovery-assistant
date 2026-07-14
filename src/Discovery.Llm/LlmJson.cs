using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;

namespace Discovery.Llm;

/// <summary>
/// JSON conventions shared by every structured-output path: one serializer
/// configuration used BOTH to derive the schema sent to the provider and to
/// deserialize what comes back, so the two can never disagree.
/// </summary>
public static class LlmJson
{
	public static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
	{
		// Required for schema export (and makes the reflection-based
		// resolution explicit rather than ambient).
		TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
	};

	private static readonly JsonSchemaExporterOptions SchemaExporterOptions = new()
	{
		TreatNullObliviousAsNonNullable = true,
		// Anthropic's structured-output contract requires every object in the
		// schema to close itself: additionalProperties=false and all
		// properties listed as required.
		TransformSchemaNode = (_, node) =>
		{
			if (node is JsonObject obj && obj["properties"] is JsonObject properties)
			{
				obj["additionalProperties"] = false;
				var required = new JsonArray();
				foreach (var property in properties)
				{
					required.Add(JsonValue.Create(property.Key));
				}
				obj["required"] = required;
			}
			return node;
		},
	};

	public static JsonNode SchemaFor<T>() =>
		SerializerOptions.GetJsonSchemaAsNode(typeof(T), SchemaExporterOptions);
}
