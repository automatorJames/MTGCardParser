using Microsoft.Extensions.Options;

namespace MTGWorld.Server;

/// <summary>
/// Every request passes here first, and leaves with a <see cref="Visitor"/> or not at all. The server has two ports, both open to this computer
/// only: its own, which asks for nothing, and the one cloudflared connects to, where only those are let in whom Cloudflare Access has let in
/// (<see cref="AccessTokens"/>). By which port it came is the whole test, as cloudflared too connects from this computer.
/// </summary>
public sealed class Gate(RequestDelegate next, IOptionsMonitor<AccessSettings> settings, AccessTokens tokens, ILogger<Gate> log)
{
    /// <summary>What of the pictures' folder is for the page. There is more in it: the catalogs, and everything they were made from.</summary>
    static readonly HashSet<string> Pictures = new(StringComparer.OrdinalIgnoreCase) { "art", "pixel", "scans", "symbols", "setsymbols", "tokens", "symbols.json", "tokens.json" };

    public async Task InvokeAsync(HttpContext http)
    {
        var now = settings.CurrentValue;
        if (now.Port == 0 || http.Connection.LocalPort != now.Port)
        {
            // A tunnel that was given the wrong port, and a page elsewhere that has its own name point at this computer, are turned away.
            if (http.Request.Headers.ContainsKey("Cf-Connecting-Ip") || http.Request.Headers.ContainsKey("Cf-Ray") || http.Request.Host.Host.ToLowerInvariant() is not ("localhost" or "127.0.0.1" or "[::1]"))
            {
                await Refuse(http, StatusCodes.Status400BadRequest, "This address is for the computer the game runs on.");
                return;
            }
            http.User = Visitor.Here.Principal;
            await next(http);
            return;
        }

        http.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        http.Response.Headers["X-Content-Type-Options"] = "nosniff";
        http.Response.Headers["Referrer-Policy"] = "same-origin";
        http.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
        if (!now.IsOpen)
        {
            await Refuse(http, StatusCodes.Status503ServiceUnavailable, "The game isn\u2019t open to visitors yet.");
            return;
        }
        string email;
        try
        {
            email = await tokens.Email(Token(http.Request));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or ArgumentException)
        {
            log.LogWarning("Cloudflare\u2019s keys can\u2019t be had: {Reason}", ex.Message);
            await Refuse(http, StatusCodes.Status503ServiceUnavailable, "The game can\u2019t tell who you are just now. Try again in a minute.");
            return;
        }
        if (email is null)
        {
            await Refuse(http, StatusCodes.Status401Unauthorized, "You aren\u2019t signed in. Load the page again.");
            return;
        }
        // Another page the visitor has open mustn't do anything here in their name, nor listen in on the duel hub.
        if (http.Request.Headers.Origin.ToString() is { Length: > 0 } origin && !(Uri.TryCreate(origin, UriKind.Absolute, out var from) && from.Authority.Equals(http.Request.Host.Value, StringComparison.OrdinalIgnoreCase)))
        {
            await Refuse(http, StatusCodes.Status403Forbidden, "That was asked from another page.");
            return;
        }
        if (http.Request.Path.StartsWithSegments("/assets", out var picture) && !Pictures.Contains(picture.Value.Trim('/').Split('/')[0]))
        {
            http.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        http.User = (email.Equals(now.Owner?.Trim(), StringComparison.OrdinalIgnoreCase) ? Visitor.Here : new Visitor(email)).Principal;
        await next(http);
    }

    /// <summary>Access puts it in a header of its own; the cookie is the same token, for where the header was left out.</summary>
    static string Token(HttpRequest request) =>
        request.Headers["Cf-Access-Jwt-Assertion"].ToString() is { Length: > 0 } token ? token : request.Cookies["CF_Authorization"];

    static Task Refuse(HttpContext http, int status, string words)
    {
        http.Response.StatusCode = status;
        http.Response.Headers.CacheControl = "no-store";
        return http.Response.WriteAsJsonAsync(new { error = words });
    }
}

public static class Guards
{
    /// <summary>
    /// Nothing under here is anybody's but their own: whatever is asked of a game, by the "id" in its address, is asked by whoever began it, or there
    /// is no such game. A module's addresses are under this too, and it needs to do nothing for it but call the game "id".
    /// </summary>
    public static RouteGroupBuilder OnlyTheirOwn(this RouteGroupBuilder world, WorldStore store)
    {
        world.AddEndpointFilter(async (x, next) =>
            x.HttpContext.Request.RouteValues.TryGetValue("id", out var id) && !(int.TryParse(id?.ToString(), out var player) && store.Owns(Visitor.Of(x.HttpContext), player))
                ? Results.Json(new { error = "There is no such game." }, statusCode: StatusCodes.Status404NotFound)
                : await next(x));
        return world;
    }
}

public static class AccessServices
{
    public static IServiceCollection AddOverworldAccess(this IServiceCollection services, IConfigurationSection settings, Func<string, Task<string>> fetch = null)
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        services.Configure<AccessSettings>(settings);
        services.AddSingleton(x => new AccessTokens(x.GetRequiredService<IOptionsMonitor<AccessSettings>>(), fetch ?? http.GetStringAsync));
        services.AddSingleton<SeatGuard>();
        return services;
    }
}
