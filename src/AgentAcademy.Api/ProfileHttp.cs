using AgentAcademy.Core.Entities;
using AgentAcademy.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AgentAcademy.Api;

/// <summary>
/// Anonymous profile handling: a GUID cookie minted on first use identifies the browser.
/// No registration; progress and attempts hang off this profile.
/// </summary>
public static class ProfileHttp
{
    public const string CookieName = "aa_profile";

    public static async Task<Guid> GetOrCreateProfileAsync(HttpContext ctx, AppDbContext db)
    {
        if (ctx.Items[CookieName] is Guid cached) return cached;

        Guid id;
        if (ctx.Request.Cookies.TryGetValue(CookieName, out var raw)
            && Guid.TryParse(raw, out var parsed)
            && await db.Profiles.AnyAsync(p => p.Id == parsed))
        {
            id = parsed;
        }
        else
        {
            id = Guid.NewGuid();
            db.Profiles.Add(new Profile { Id = id, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
            ctx.Response.Cookies.Append(CookieName, id.ToString(), new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                MaxAge = TimeSpan.FromDays(365),
                Path = "/",
            });
        }

        ctx.Items[CookieName] = id;
        return id;
    }
}
