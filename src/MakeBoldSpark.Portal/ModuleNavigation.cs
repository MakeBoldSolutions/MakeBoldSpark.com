namespace WebSpark.Portal;

/// <summary>Reads navigation shipped with the Razor module instead of assuming a host source tree.</summary>
public static class ModuleNavigation
{
    public static string Read(string? area = null)
    {
        var name = string.IsNullOrWhiteSpace(area) ? "WebSpark.Portal.Views.Shared.navigation.json"
            : $"WebSpark.Portal.Areas.{area}.Views.Shared.navigation.json";
        using var stream = typeof(ModuleNavigation).Assembly.GetManifestResourceStream(name);
        if (stream is null) return string.IsNullOrWhiteSpace(area) ? "{}" : Read();
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
