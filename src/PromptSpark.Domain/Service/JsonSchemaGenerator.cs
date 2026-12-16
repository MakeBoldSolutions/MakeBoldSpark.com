using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PromptSpark.Domain.Service;

public static class JsonSchemaGenerator
{
    public static string GenerateJsonSchema<T>(JsonSerializerOptions options, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return JsonSerializer.Serialize(Schema(typeof(T), new HashSet<Type>()), options);
    }

    private static object Schema(Type type, HashSet<Type> ancestors)
    {
        if (type == typeof(string)) return new { type = "string" };
        if (type == typeof(bool)) return new { type = "boolean" };
        if (type == typeof(int) || type == typeof(long)) return new { type = "integer" };
        if (type == typeof(double) || type == typeof(float) || type == typeof(decimal)) return new { type = "number" };
        if (type == typeof(object) || type.IsEnum || typeof(IDictionary).IsAssignableFrom(type) || Nullable.GetUnderlyingType(type) != null)
            throw new NotSupportedException("Unsupported structured-output type.");
        var enumerable = type.IsArray ? type.GetElementType() : type.GetInterfaces().Append(type)
            .FirstOrDefault(t => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(IEnumerable<>))?.GetGenericArguments()[0];
        if (enumerable != null) return new { type = "array", items = Schema(enumerable, ancestors) };
        if (!type.IsClass || !ancestors.Add(type)) throw new NotSupportedException("Unsupported or recursive structured-output type.");
        try
        {
            var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.GetIndexParameters().Length == 0 && p.CanRead && p.GetCustomAttribute<JsonIgnoreAttribute>() == null)
                .ToDictionary(p => p.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? p.Name,
                    p => Schema(p.PropertyType, ancestors));
            if (properties.Count == 0) throw new NotSupportedException("Structured output requires properties.");
            return new { type = "object", properties, required = properties.Keys.ToArray(), additionalProperties = false };
        }
        finally { ancestors.Remove(type); }
    }

    public static bool ValidateJsonAgainstSchema<T>(string json, JsonSerializerOptions options)
    {
        using var schema = JsonDocument.Parse(GenerateJsonSchema<T>(options));
        try { using var document = JsonDocument.Parse(json); return Validate(schema.RootElement, document.RootElement); }
        catch (JsonException) { return false; }
    }

    private static bool Validate(JsonElement schema, JsonElement value)
    {
        switch (schema.GetProperty("type").GetString())
        {
            case "string": return value.ValueKind == JsonValueKind.String;
            case "boolean": return value.ValueKind is JsonValueKind.True or JsonValueKind.False;
            case "integer": return value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _);
            case "number": return value.ValueKind == JsonValueKind.Number;
            case "array": return value.ValueKind == JsonValueKind.Array && value.EnumerateArray().All(x => Validate(schema.GetProperty("items"), x));
            case "object":
                if (value.ValueKind != JsonValueKind.Object) return false;
                var properties = schema.GetProperty("properties");
                return value.EnumerateObject().Count() == properties.EnumerateObject().Count() &&
                    properties.EnumerateObject().All(x => value.TryGetProperty(x.Name, out var actual) && Validate(x.Value, actual));
            default: return false;
        }
    }
}
