using System.Text.Json.Serialization;
namespace WebSpark.Portal.Utilities;


public class MenuItem
{
    [JsonPropertyName("role")]
    public string Role { get; set; } = string.Empty;

    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;

    [JsonPropertyName("url")]
    public string Url { get; set; } = string.Empty;

    [JsonPropertyName("icon")]
    public string Icon { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("keywords")]
    public string Keywords { get; set; } = string.Empty;
    
    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;
    
    [JsonPropertyName("ogImage")]
    public string OgImage { get; set; } = string.Empty;
    
    [JsonPropertyName("priority")]
    public decimal Priority { get; set; } = 0.5m;
    
    [JsonPropertyName("changeFreq")]
    public string ChangeFreq { get; set; } = "monthly";
    
    [JsonPropertyName("allowedCanonicalParams")]
    public List<string> AllowedCanonicalParams { get; set; } = [];
    
    [JsonPropertyName("noIndex")]
    public bool NoIndex { get; set; } = false;
    
    [JsonPropertyName("children")]
    public List<MenuItem> Children { get; set; } = [];
}

public class NavigationMenu
{
    [JsonPropertyName("menuItems")]
    public List<MenuItem> MenuItems { get; set; } = [];
}

