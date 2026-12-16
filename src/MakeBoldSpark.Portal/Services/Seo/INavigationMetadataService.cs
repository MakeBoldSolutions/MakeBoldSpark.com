namespace WebSpark.Portal.Services.Seo;

public interface INavigationMetadataService
{
    (string? title, string? description, string? keywords, string? ogImage) TryMatch(string path);
    (decimal priority, string changeFreq, bool noIndex, string? ogImage) GetSitemapValues(string path);
}
