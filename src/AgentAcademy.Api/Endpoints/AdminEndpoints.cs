using AgentAcademy.Infrastructure.Content;
using AgentAcademy.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AgentAcademy.Api.Endpoints;

/// <summary>The absolute path to the /content directory, resolved once at startup and
/// shared with the admin reload endpoint so both use one source of truth.</summary>
public sealed record ContentLocation(string Path);

/// <summary>Owner-only operational endpoints.</summary>
public static class AdminEndpoints
{
    public static void MapAdmin(this IEndpointRouteBuilder app)
    {
        // Re-sync /content from disk without restarting. Content tables are wiped and
        // re-seeded; user progress/attempts are keyed by slug and survive.
        app.MapPost("/api/admin/reload", async (HttpContext ctx, AppDbContext db, ContentLoader loader, ContentLocation location) =>
        {
            if (!await IsOwnerAsync(ctx, db))
                return Results.Problem("Owner access required.", statusCode: StatusCodes.Status403Forbidden);

            if (!Directory.Exists(location.Path))
                return Results.Problem($"Content directory not found at {location.Path}.", statusCode: StatusCodes.Status500InternalServerError);

            var result = await loader.SyncAsync(location.Path, ctx.RequestAborted);
            return Results.Ok(result);
        });
    }

    public static async Task<bool> IsOwnerAsync(HttpContext ctx, AppDbContext db)
    {
        var profileId = await ProfileHttp.GetOrCreateProfileAsync(ctx, db);
        return await db.Profiles.Where(p => p.Id == profileId).Select(p => p.IsOwner).FirstOrDefaultAsync();
    }
}
