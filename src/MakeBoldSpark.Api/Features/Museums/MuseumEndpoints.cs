using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;

namespace MakeBoldSpark.Api.Features.Museums;

public static class MuseumEndpoints
{
    private const int MaximumLimit = 200;
    private const int MaximumText = 100;

    public static void MapMuseums(this WebApplication app)
    {
        var open = app.MapGroup(MuseumSetup.PublicRoute).WithTags("Museums").AllowAnonymous()
            .RequireCors(MuseumSetup.CorsPolicy).RequireRateLimiting(MuseumSetup.RateLimit).AddEndpointFilter(WhenReady);

        open.MapGet("", async (HttpRequest request, MuseumQueries museums, CancellationToken ct,
            string? q, string? country, string? state_province, string? city, string? museum_type, string? primary_domain,
            string? reputation, string? collection_tier, string? is_scored, string? sort, string? order, string? limit, string? offset) =>
        {
            // Numbers are read here so that a wrong one is answered with the parameter's name.
            var errors = new Dictionary<string, string[]>();
            var filter = new MuseumFilter
            {
                Text = Text(nameof(q), q),
                Country = Text(nameof(country), country),
                StateProvince = Text(nameof(state_province), state_province),
                City = Text(nameof(city), city),
                MuseumType = Text(nameof(museum_type), museum_type),
                PrimaryDomain = Text(nameof(primary_domain), primary_domain),
                Reputation = Number(nameof(reputation), reputation, 0, 3),
                CollectionTier = Number(nameof(collection_tier), collection_tier, 0, 3),
                IsScored = OneOf(nameof(is_scored), is_scored, "true", "false") is { } scored ? scored == "true" : null,
                Sort = OneOf(nameof(sort), sort, MuseumQueries.Sorts) ?? MuseumQueries.Sorts[0],
                Descending = OneOf(nameof(order), order, "asc", "desc") == "desc",
                Limit = Number(nameof(limit), limit, 1, MaximumLimit) ?? 50,
                Offset = Number(nameof(offset), offset, 0, int.MaxValue) ?? 0,
            };
            return errors.Count > 0 ? Results.ValidationProblem(errors) : Cached(request, await museums.ListAsync(filter, ct));

            string? Text(string name, string? value)
            {
                if (value?.Length > MaximumText) errors[name] = [$"Use at most {MaximumText} characters."];
                return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            }
            int? Number(string name, string? value, int from, int to)
            {
                if (string.IsNullOrEmpty(value)) return null;
                if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= from && number <= to) return number;
                errors[name] = [to == int.MaxValue ? $"Use a whole number from {from}." : $"Use a whole number from {from} to {to}."];
                return null;
            }
            string? OneOf(string name, string? value, params string[] allowed)
            {
                if (string.IsNullOrEmpty(value) || allowed.Contains(value)) return string.IsNullOrEmpty(value) ? null : value;
                errors[name] = [$"Use one of: {string.Join(", ", allowed)}."];
                return null;
            }
        })
            .WithName("ListMuseums").WithSummary("Search, filter and sort museums")
            .WithDescription("Text is matched in the name and city. Museums without a value sort last in either direction.")
            .Produces<MuseumPage>().ProducesValidationProblem().Produces(429).ProducesProblem(503)
            .AddOpenApiOperationTransformer((operation, _, _) =>
            {
                Describe(operation, "q", JsonSchemaType.String, "Text in the museum name or city");
                Describe(operation, "reputation", JsonSchemaType.Integer, "0 is the highest level, 3 the lowest");
                Describe(operation, "collection_tier", JsonSchemaType.Integer, "0 is the highest level, 3 the lowest");
                Describe(operation, "is_scored", JsonSchemaType.Boolean, "Only museums with, or without, a priority score");
                Describe(operation, "sort", JsonSchemaType.String, string.Join(", ", MuseumQueries.Sorts));
                Describe(operation, "order", JsonSchemaType.String, "asc or desc");
                Describe(operation, "limit", JsonSchemaType.Integer, $"1 to {MaximumLimit}; 50 if left out");
                Describe(operation, "offset", JsonSchemaType.Integer, "How many museums to skip");
                return Task.CompletedTask;
            });

        open.MapGet("/facets", async (HttpRequest request, MuseumQueries museums, CancellationToken ct) => Cached(request, await museums.FacetsAsync(ct)))
            .WithName("GetMuseumFacets").WithSummary("Filter values with the number of museums for each")
            .Produces<MuseumFacets>().Produces(429).ProducesProblem(503);

        open.MapGet("/{museumId}", async (string museumId, HttpRequest request, MuseumQueries museums, CancellationToken ct) =>
            await museums.FindAsync(museumId, ct) is { } museum ? Cached(request, museum) : Results.NotFound())
            .WithName("GetMuseum").WithSummary("One museum")
            .Produces<Museum>().Produces(404).Produces(429).ProducesProblem(503);

        app.MapGroup(MuseumSetup.AdminRoute).WithTags("Museums Admin").RequireAuthorization("AdminOnly").AddEndpointFilter(WhenReady)
            .MapPost("/import", async (ClaimsPrincipal user, MuseumImporter importer, CancellationToken ct, [FromQuery] bool confirm_removals = false) =>
            {
                try
                {
                    return Results.Ok(await importer.ImportAsync(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown", confirm_removals, ct));
                }
                catch (MuseumImportException refused) { return Results.Problem(refused.Message, statusCode: refused.Status); }
            })
            .WithName("ImportMuseums").WithSummary("Replace the stored museums with MuseumSpark's published data")
            .WithDescription("All or nothing. The source address comes from configuration. confirm_removals allows removing more than 5% of museums.")
            .Produces<MuseumImportResult>().ProducesProblem(400).Produces(401).Produces(403).ProducesProblem(409).ProducesProblem(502).ProducesProblem(503);
    }

    private static IResult Cached<T>(HttpRequest request, T value)
    {
        request.HttpContext.Response.Headers.CacheControl = "public, max-age=300";
        return Results.Json(value, MuseumJson.Options);
    }

    private static async ValueTask<object?> WhenReady(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        context.HttpContext.RequestServices.GetRequiredService<MuseumState>().Ready
            ? await next(context)
            : Results.Problem("Museums are not available right now.", statusCode: StatusCodes.Status503ServiceUnavailable);

    private static void Describe(OpenApiOperation operation, string name, JsonSchemaType type, string description)
    {
        if (operation.Parameters?.FirstOrDefault(p => p.Name == name) is not OpenApiParameter parameter) return;
        parameter.Schema = new OpenApiSchema { Type = type };
        parameter.Description = description;
    }
}
