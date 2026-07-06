using System.Security.Cryptography;
using System.Text;
using AgentAcademy.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AgentAcademy.Api.Endpoints;

/// <summary>
/// Single-owner authentication. There is no registration: a visitor is an anonymous
/// profile (ProfileHttp). Supplying the owner password (from the Owner:Password config /
/// OWNER__PASSWORD env var — never committed) promotes the current profile to owner,
/// which unlocks admin reload and unmetered AI usage.
/// </summary>
public static class AuthEndpoints
{
    public record OwnerLoginRequest(string Password);

    public static void MapAuth(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/auth/me", async (HttpContext ctx, AppDbContext db) =>
        {
            var profileId = await ProfileHttp.GetOrCreateProfileAsync(ctx, db);
            var isOwner = await db.Profiles.Where(p => p.Id == profileId).Select(p => p.IsOwner).FirstOrDefaultAsync();
            var configured = !string.IsNullOrEmpty(OwnerPassword(ctx));
            return Results.Ok(new { isOwner, ownerLoginAvailable = configured });
        });

        app.MapPost("/api/auth/owner", async (OwnerLoginRequest req, HttpContext ctx, AppDbContext db) =>
        {
            var expected = OwnerPassword(ctx);
            if (string.IsNullOrEmpty(expected))
                return Results.Problem("Owner login is not configured on this server.", statusCode: StatusCodes.Status503ServiceUnavailable);

            var given = req.Password ?? "";
            if (!FixedTimeEquals(given, expected))
                return Results.Problem("Incorrect owner password.", statusCode: StatusCodes.Status401Unauthorized);

            var profileId = await ProfileHttp.GetOrCreateProfileAsync(ctx, db);
            var profile = await db.Profiles.FindAsync(profileId);
            if (profile is not null)
            {
                profile.IsOwner = true;
                await db.SaveChangesAsync();
            }
            return Results.Ok(new { isOwner = true });
        });

        app.MapPost("/api/auth/logout", async (HttpContext ctx, AppDbContext db) =>
        {
            var profileId = await ProfileHttp.GetOrCreateProfileAsync(ctx, db);
            var profile = await db.Profiles.FindAsync(profileId);
            if (profile is { IsOwner: true })
            {
                profile.IsOwner = false;
                await db.SaveChangesAsync();
            }
            return Results.Ok(new { isOwner = false });
        });
    }

    private static string? OwnerPassword(HttpContext ctx) =>
        ctx.RequestServices.GetRequiredService<IConfiguration>()["Owner:Password"];

    /// <summary>Constant-time comparison so login timing doesn't leak the password length/prefix.</summary>
    private static bool FixedTimeEquals(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
}
