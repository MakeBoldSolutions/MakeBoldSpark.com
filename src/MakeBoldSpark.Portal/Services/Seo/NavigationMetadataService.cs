using System.Text.Json;
using WebSpark.Portal.Utilities;

namespace WebSpark.Portal.Services.Seo;

public class NavigationMetadataService : INavigationMetadataService
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<NavigationMetadataService> _logger;
    private readonly object _lock = new();
    private NavigationMenu? _cached;
    private DateTime _lastLoad = DateTime.MinValue;
    private readonly TimeSpan _refreshInterval = TimeSpan.FromMinutes(30);
    private readonly HashSet<string> _loggedMisses = new(StringComparer.OrdinalIgnoreCase);

    public NavigationMetadataService(IWebHostEnvironment env, ILogger<NavigationMetadataService> logger)
    {
        _env = env;
        _logger = logger;
    }

    private void EnsureLoaded()
    {
        if (_cached != null && DateTime.UtcNow - _lastLoad < _refreshInterval) return;
        lock(_lock)
        {
            if (_cached != null && DateTime.UtcNow - _lastLoad < _refreshInterval) return;
            try
            {
                var rootFile = Path.Combine(_env.ContentRootPath, "Views", "Shared", "navigation.json");
                if (File.Exists(rootFile))
                {
                    var json = File.ReadAllText(rootFile);
                    _cached = JsonSerializer.Deserialize<NavigationMenu>(json, new JsonSerializerOptions{PropertyNameCaseInsensitive=true});
                    _lastLoad = DateTime.UtcNow;
                    _logger.LogInformation("Loaded navigation metadata from {FilePath}, found {Count} items", 
                        rootFile, _cached?.MenuItems?.Count ?? 0);
                }
                else
                {
                    _cached = JsonSerializer.Deserialize<NavigationMenu>(ModuleNavigation.Read(), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    _lastLoad = DateTime.UtcNow;
                }
            }
            catch(Exception ex)
            {
                _logger.LogError(ex, "Failed loading navigation.json for SEO metadata");
            }
        }
    }

    public (string? title, string? description, string? keywords, string? ogImage) TryMatch(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return (null, null, null, null);
        EnsureLoaded();
        if (_cached?.MenuItems == null || !_cached.MenuItems.Any())
        {
            using (_logger.BeginScope(new Dictionary<string, object> { ["Path"] = path, ["Reason"] = "EmptyCache" }))
            {
                _logger.LogWarning("SEO metadata cache miss: Navigation cache is empty for path {Path}", path);
            }
            LogCacheMiss(path, "Navigation metadata cache is empty");
            return (null, null, null, null);
        }

        // Normalize path for matching
        path = NormalizePath(path);

        // Try exact match first
        var exactMatch = FindMenuItem(_cached.MenuItems, path, exact: true);
        if (exactMatch != null)
        {
            return ExtractMetadata(exactMatch);
        }

        // Try longest prefix match
        var prefixMatch = FindMenuItem(_cached.MenuItems, path, exact: false);
        if (prefixMatch != null)
        {
            _logger.LogDebug("Found prefix match for path {Path}: {MatchUrl}", path, prefixMatch.Url);
            return ExtractMetadata(prefixMatch);
        }

        // No match found
        using (_logger.BeginScope(new Dictionary<string, object> 
        { 
            ["Path"] = path, 
            ["Reason"] = "NoMatch",
            ["CacheSize"] = _cached?.MenuItems?.Count ?? 0
        }))
        {
            _logger.LogWarning("SEO metadata cache miss: No navigation match for path {Path} (cache has {CacheSize} items)", 
                path, _cached?.MenuItems?.Count ?? 0);
        }
        LogCacheMiss(path, "No navigation metadata match found");
        return (null, null, null, null);
    }

    private MenuItem? FindMenuItem(List<MenuItem> items, string path, bool exact)
    {
        if (exact)
        {
            // Exact match search (breadth-first)
            var match = items.FirstOrDefault(m => 
                !string.IsNullOrWhiteSpace(m.Url) && 
                string.Equals(m.Url, path, StringComparison.OrdinalIgnoreCase));
            
            if (match != null) return match;

            // Search children
            foreach (var item in items)
            {
                if (item.Children != null && item.Children.Any())
                {
                    var childMatch = FindMenuItem(item.Children, path, exact: true);
                    if (childMatch != null) return childMatch;
                }
            }
        }
        else
        {
            // Longest prefix match
            var candidates = new List<MenuItem>();
            CollectPrefixMatches(items, path, candidates);
            
            return candidates
                .OrderByDescending(m => m.Url?.Length ?? 0)
                .FirstOrDefault();
        }

        return null;
    }

    private void CollectPrefixMatches(List<MenuItem> items, string path, List<MenuItem> candidates)
    {
        foreach (var item in items)
        {
            if (!string.IsNullOrWhiteSpace(item.Url) && 
                path.StartsWith(item.Url, StringComparison.OrdinalIgnoreCase))
            {
                candidates.Add(item);
            }

            if (item.Children != null && item.Children.Any())
            {
                CollectPrefixMatches(item.Children, path, candidates);
            }
        }
    }

    private (string? title, string? description, string? keywords, string? ogImage) ExtractMetadata(MenuItem item)
    {
        var title = !string.IsNullOrWhiteSpace(item.Title) ? item.Title : item.Text;
        var ogImage = !string.IsNullOrWhiteSpace(item.OgImage) ? item.OgImage : null;
        return (title, item.Description, item.Keywords, ogImage);
    }

    private string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return "/";

        path = path.Trim().ToLowerInvariant();
        
        // Ensure starts with /
        if (!path.StartsWith('/'))
            path = "/" + path;

        // Remove trailing slash (except root)
        if (path.Length > 1 && path.EndsWith('/'))
            path = path.TrimEnd('/');

        return path;
    }

    private void LogCacheMiss(string path, string reason)
    {
        // Only log each unique path once per application lifetime to avoid log spam
        lock (_lock)
        {
            if (_loggedMisses.Add(path))
            {
                _logger.LogWarning("SEO metadata cache miss for path {Path}: {Reason}", path, reason);
            }
        }
    }
    
    public (decimal priority, string changeFreq, bool noIndex, string? ogImage) GetSitemapValues(string path)
    {
        EnsureLoaded();
        if (_cached?.MenuItems == null || !_cached.MenuItems.Any())
        {
            return (0.5m, "monthly", false, null); // defaults
        }

        path = NormalizePath(path);

        // Try exact match first
        var exactMatch = FindMenuItem(_cached.MenuItems, path, exact: true);
        if (exactMatch != null)
        {
            return (exactMatch.Priority, exactMatch.ChangeFreq, exactMatch.NoIndex, exactMatch.OgImage);
        }

        // Try longest prefix match
        var prefixMatch = FindMenuItem(_cached.MenuItems, path, exact: false);
        if (prefixMatch != null)
        {
            return (prefixMatch.Priority, prefixMatch.ChangeFreq, prefixMatch.NoIndex, prefixMatch.OgImage);
        }

        // No match found - return defaults
        return (0.5m, "monthly", false, null);
    }
}
