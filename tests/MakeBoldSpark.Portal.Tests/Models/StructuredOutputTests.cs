using System.Text.Json;
using PromptSpark.Domain.Service;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class StructuredOutputTests
{
    [TestMethod]
    public void TypedSchema_RequiresAllFieldsAndNestedArrayTypes()
    {
        using var schema = JsonDocument.Parse(JsonSchemaGenerator.GenerateJsonSchema<StructuredResult>(new()));
        var root = schema.RootElement;
        root.GetProperty("additionalProperties").GetBoolean().Should().BeFalse();
        root.GetProperty("required").GetArrayLength().Should().Be(2);
        var child = root.GetProperty("properties").GetProperty("Steps").GetProperty("items");
        child.GetProperty("type").GetString().Should().Be("object");
        child.GetProperty("required").GetArrayLength().Should().Be(2);
        child.GetProperty("additionalProperties").GetBoolean().Should().BeFalse();
        JsonSchemaGenerator.ValidateJsonAgainstSchema<StructuredResult>("""
            {"Name":"ok","Steps":[{"Text":"mix","Minutes":2}]}
            """, new()).Should().BeTrue();
    }

    [TestMethod]
    [DataRow("{\"Name\":\"ok\"}")]
    [DataRow("{\"Name\":\"ok\",\"Steps\":[{\"Text\":\"mix\",\"Minutes\":\"2\"}]}")]
    [DataRow("{\"Name\":\"ok\",\"Steps\":[{\"Text\":\"mix\",\"Minutes\":2,\"Extra\":true}]}")]
    [DataRow("{\"Name\":\"ok\",\"Steps\":null}")]
    [DataRow("invalid JSON")]
    public void InvalidTypedOutput_IsRejected(string content) =>
        JsonSchemaGenerator.ValidateJsonAgainstSchema<StructuredResult>(content, new()).Should().BeFalse();

    [TestMethod]
    public void UnsupportedSchemaType_IsRejected()
    {
        Action generate = () => JsonSchemaGenerator.GenerateJsonSchema<Dictionary<string, object>>(new());
        generate.Should().Throw<NotSupportedException>();
    }

    public sealed class StructuredResult { public string Name { get; set; } = ""; public List<Step> Steps { get; set; } = []; }
    public sealed class Step { public string Text { get; set; } = ""; public int Minutes { get; set; } }
}
