using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace MakeBoldSpark.Api.Features.Museums;

/// <summary>An import that changed nothing, and why. The message is shown to the administrator.</summary>
public sealed class MuseumImportException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

/// <summary>Replaces the stored museums with the ones MuseumSpark publishes: all of them, or none.</summary>
public sealed partial class MuseumImporter(MuseumDbContext db, IHttpClientFactory clients, IConfiguration configuration, MuseumState state, TimeProvider clock, ILogger<MuseumImporter> logger)
{
    public const string HttpClientName = "museums";
    public const int MaximumBytes = 30 * 1024 * 1024;
    private const double RemovalLimit = 0.05;

    public async Task<MuseumImportResult> ImportAsync(string startedBy, bool confirmRemovals, CancellationToken ct)
    {
        if (!await state.Importing.WaitAsync(0, ct))
            throw new MuseumImportException(StatusCodes.Status409Conflict, "Another import is running. Nothing changed.");
        try
        {
            var record = new MuseumImport { StartedUtc = clock.GetUtcNow().UtcDateTime, StartedBy = startedBy };
            try
            {
                var (generatedAt, museums) = Read(await DownloadAsync(ct));
                record.SourceGeneratedAt = generatedAt;
                return await StoreAsync(record, museums, confirmRemovals, ct);
            }
            catch (MuseumImportException refused)
            {
                logger.LogWarning("Museum import refused: {Reason}", refused.Message);
                db.ChangeTracker.Clear();
                record.Failure = refused.Message;
                db.Imports.Add(record);
                await db.SaveChangesAsync(ct);
                throw;
            }
        }
        finally { state.Importing.Release(); }
    }

    private async Task<byte[]> DownloadAsync(CancellationToken ct)
    {
        try
        {
            using var response = await clients.CreateClient(HttpClientName).GetAsync(MuseumSetup.SourceUrl(configuration), ct);
            if (response.StatusCode != HttpStatusCode.OK)
                throw Invalid($"The published data answered {(int)response.StatusCode}.");
            return await response.Content.ReadAsByteArrayAsync(ct);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            logger.LogWarning(ex, "The museum data could not be downloaded");
            throw Invalid("The published data could not be downloaded, or is too large.");
        }
    }

    private static (string GeneratedAt, List<Museum> Museums) Read(byte[] json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var generatedAt = document.RootElement.GetProperty("generated_at").GetString();
            var museums = document.RootElement.GetProperty("museums").Deserialize<List<Museum?>>(MuseumJson.Options);
            if (string.IsNullOrWhiteSpace(generatedAt)) throw Invalid("The published data has no date.");
            if (museums is not { Count: > 0 }) throw Invalid("The published data has no museums.");

            var ids = new HashSet<string>();
            foreach (var museum in museums)
            {
                if (museum is null) throw Invalid("The published data has an empty museum.");
                if (museum.MuseumId is not { Length: <= 200 } || !MuseumId().IsMatch(museum.MuseumId)) throw Invalid($"\"{museum.MuseumId}\" is not a museum ID.");
                if (!ids.Add(museum.MuseumId)) throw Invalid($"{museum.MuseumId} appears twice.");
                if (Problem(museum) is { } problem) throw Invalid($"{museum.MuseumId} has {problem}.");
                Clean(museum);
            }
            return (generatedAt, museums.ConvertAll(museum => museum!));
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            // JsonException names the path and the expected type, not the content.
            throw Invalid($"The published data has an unexpected format. {(ex as JsonException)?.Message}".TrimEnd());
        }
    }

    private static string? Problem(Museum museum)
    {
        if (new[] { museum.MuseumName, museum.Country, museum.StateProvince, museum.City, museum.MuseumType }.Any(string.IsNullOrWhiteSpace))
            return "no name, place or type";
        if (museum.Reputation is < 0 or > 3) return "a reputation outside 0 to 3";
        if (museum.CollectionTier is < 0 or > 3) return "a collection rating outside 0 to 3";
        if (museum.Status is not (null or "active" or "seasonal" or "closed" or "unknown")) return "an unknown status";
        return null;
    }

    private static void Clean(Museum museum)
    {
        // The data has links such as "javascript:void(0);", which must not reach a page that shows them.
        museum.Website = WebAddress(museum.Website);
        museum.TicketsUrl = WebAddress(museum.TicketsUrl);
        museum.OpenHoursUrl = WebAddress(museum.OpenHoursUrl);
        museum.AccessibilityUrl = WebAddress(museum.AccessibilityUrl);
        if (museum.AlternateNames is { Count: 0 }) museum.AlternateNames = null;
        if (museum.ContentHighlights is { Count: 0 }) museum.ContentHighlights = null;
        museum.SearchText = Searchable($"{museum.MuseumName}\n{museum.City}");

        static string? WebAddress(string? address) =>
            Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? address : null;
    }

    private async Task<MuseumImportResult> StoreAsync(MuseumImport record, List<Museum> museums, bool confirmRemovals, CancellationToken ct)
    {
        var stored = await db.Museums.ToDictionaryAsync(m => m.MuseumId, ct);
        var before = stored.Count;
        foreach (var museum in museums)
        {
            if (!stored.Remove(museum.MuseumId, out var current))
            {
                db.Museums.Add(museum);
                record.Added++;
            }
            else if (Same(current, museum)) record.Unchanged++;
            else
            {
                db.Entry(current).CurrentValues.SetValues(museum);
                record.Updated++;
            }
        }

        record.Removed = stored.Count;
        if (record.Removed > before * RemovalLimit && !confirmRemovals)
        {
            var removed = record.Removed;
            (record.Added, record.Updated, record.Unchanged, record.Removed) = (0, 0, 0, 0);
            throw new MuseumImportException(StatusCodes.Status409Conflict,
                $"This would remove {removed} of {before} museums. Nothing changed. Repeat with confirm_removals=true to allow it.");
        }

        db.Museums.RemoveRange(stored.Values);
        db.Imports.Add(record);
        await db.SaveChangesAsync(ct); // one transaction
        logger.LogInformation("Museum import: {Added} added, {Updated} updated, {Unchanged} unchanged, {Removed} removed",
            record.Added, record.Updated, record.Unchanged, record.Removed);
        return new(record.SourceGeneratedAt!, record.Added, record.Updated, record.Unchanged, record.Removed, museums.Count);

        static bool Same(Museum a, Museum b) => a.SearchText == b.SearchText
            && JsonSerializer.Serialize(a, MuseumJson.Options) == JsonSerializer.Serialize(b, MuseumJson.Options);
    }

    /// <summary>Lower case without accents, so "cafe" finds "Café".</summary>
    public static string Searchable(string text) => new([.. text.Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).Select(char.ToLowerInvariant)]);

    private static MuseumImportException Invalid(string message) => new(StatusCodes.Status502BadGateway, message + " Nothing changed.");

    [GeneratedRegex("^[a-z0-9-]+\\z")]
    private static partial Regex MuseumId();
}
