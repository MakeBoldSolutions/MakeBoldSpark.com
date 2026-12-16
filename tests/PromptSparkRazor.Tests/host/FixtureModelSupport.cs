global using System.Globalization;
global using System.Reflection;
global using System.Text.Json.Serialization;

using PromptSpark.Domain.Models;

// Namespace-only support for imports not needed by these templates.
namespace PromptSpark.Domain.Models.OpenAI { }

namespace MakeBoldSpark.Core.Models
{
    // ApplicationStatus.cs is linked from production. These dependencies are not exported.
    public sealed class BuildVersion
    {
        public int MajorVersion { get; set; }
        public int MinorVersion { get; set; }
        public int Build { get; set; }
        public int Revision { get; set; }
        public DateTime BuildDate { get; set; }
        public override string ToString() => $"{MajorVersion}.{MinorVersion}.{Build}.{Revision}";
    }

    public enum ServiceStatus { Online }
}

namespace PromptSpark.Domain.Models
{
    public static class RazorFixtureExtensions
    {
        public static string Truncate(this string? value, int length)
        {
            value ??= string.Empty;
            return value.Length <= length ? value : value[..length] + "…";
        }

        public static string ContentToString(this DefinitionResponseDto response) =>
            System.Net.WebUtility.HtmlEncode(response.SystemResponse);
    }
}