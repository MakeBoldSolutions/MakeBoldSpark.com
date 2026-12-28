namespace MakeBoldSpark.Api.Features.Members;

/// <summary>
/// A site whose people sign in here. Everything that identifies a session comes from the name, so no two apps share a
/// cookie, policy or route (Principle VIII; ADR 0020 and ADR 0022).
/// </summary>
public sealed record MemberApp(string Name, string Origin, params string[] Methods)
{
    public static readonly MemberApp SupportSpark = new("SupportSpark", "https://support.makeboldspark.com", "GET", "POST", "PATCH", "DELETE");
    public static readonly MemberApp MuseumSpark = new("MuseumSpark", "https://museum.makeboldspark.com", "GET", "POST", "PUT", "DELETE");
    private static readonly MemberApp[] All = [SupportSpark, MuseumSpark];

    public string Slug => Name.ToLowerInvariant();
    public string MemberRoute => $"/api/members/{Slug}";
    public string AdminRoute => $"/api/admin/{Slug}";
    public string CookieName => $"__Secure-{Name}";
    public string Scheme => $"{Name}Session";
    public string Policy => $"{Name}Member";
    public string CorsPolicy => $"{Name}Site";
    public string AuthLimit => $"{Slug}-auth";
    public string MemberLimit => $"{Slug}-member";

    public bool Owns(PathString path) => path.StartsWithSegments(MemberRoute) || path.StartsWithSegments(AdminRoute);

    /// <summary>The app a request is for, or null when it is not a member app's route.</summary>
    public static MemberApp? For(PathString path) => Array.Find(All, app => app.Owns(path));
}
