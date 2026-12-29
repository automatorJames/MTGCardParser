using System.Net;
using Microsoft.Extensions.Options;

namespace MTGWorld.Server;

/// <summary>Playing from elsewhere: the port that cloudflared connects to, by which whatever comes from outside is known. 0 for none.</summary>
public sealed class AccessSettings
{
    public int Port { get; set; }
}

/// <summary>
/// Every request passes here first, and leaves with a <see cref="Visitor"/> or not at all. The server has two ports, both open to this computer
/// only: its own, which asks for nothing, and the one cloudflared connects to, where Cloudflare Access says who it is (<see cref="Address"/>) and the
/// owner has said who may play (<see cref="Accounts"/>). By which port it came is the whole test, as cloudflared too connects from this computer.
/// What Access says is taken at its word: so there must be an Access application before the game, which keeps everybody else out.
/// </summary>
public sealed class Gate(RequestDelegate next, IOptions<AccessSettings> settings, Accounts accounts)
{
    /// <summary>What of the pictures' folder is for the page. There is more in it: the catalogs, and everything they were made from.</summary>
    static readonly HashSet<string> Pictures = new(StringComparer.OrdinalIgnoreCase) { "art", "pixel", "scans", "symbols", "setsymbols", "tokens", "symbols.json", "tokens.json" };

    /// <summary>The address somebody has shown Cloudflare Access to be theirs, which it adds to all they ask.</summary>
    public const string Address = "Cf-Access-Authenticated-User-Email";

    public async Task InvokeAsync(HttpContext http)
    {
        var path = http.Request.Path;
        if (settings.Value.Port == 0 || http.Connection.LocalPort != settings.Value.Port)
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
        // Only the visitor's own browser keeps anything: Cloudflare would give what it keeps to whoever asks, signed in or not.
        http.Response.OnStarting(() =>
        {
            if (http.Response.Headers.CacheControl.ToString() is var kept && kept.StartsWith("public", StringComparison.Ordinal))
                http.Response.Headers.CacheControl = "private" + kept["public".Length..];
            return Task.CompletedTask;
        });
        // Another page the visitor has open mustn't do anything here in their name, nor listen in on the duel hub.
        if (http.Request.Headers.Origin.ToString() is { Length: > 0 } origin && !(Uri.TryCreate(origin, UriKind.Absolute, out var from) && from.Authority.Equals(http.Request.Host.Value, StringComparison.OrdinalIgnoreCase)))
        {
            await Refuse(http, StatusCodes.Status403Forbidden, "That was asked from another page.");
            return;
        }
        var email = http.Request.Headers[Address].ToString();
        if (accounts.By(email) is not { } who)
        {
            await TurnAway(http, email);
            return;
        }
        if (path.StartsWithSegments("/assets", out var picture) && !Pictures.Contains(picture.Value.Trim('/').Split('/')[0]))
        {
            http.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        http.User = who.Principal;
        await next(http);
    }

    /// <summary>For somebody who isn't among the users: a page that says so, and with which address they came. What the game's own page asks gets a word only, upon which it loads itself again and is this one.</summary>
    static Task TurnAway(HttpContext http, string email)
    {
        if (!HttpMethods.IsGet(http.Request.Method) || !http.Request.Headers.Accept.ToString().Contains("text/html"))
            return Refuse(http, StatusCodes.Status401Unauthorized, "You aren\u2019t among the game\u2019s users. Load the page again.");
        http.Response.StatusCode = StatusCodes.Status403Forbidden;
        http.Response.ContentType = "text/html; charset=utf-8";
        http.Response.Headers.CacheControl = "no-store";
        var words = email.Length == 0 ? "<p>Cloudflare didn\u2019t say who you are. The game has to have an Access application in front of it.</p>" :
            $"<p>You are here as <b>{WebUtility.HtmlEncode(email)}</b>, and that address may not play. Ask the game\u2019s owner to add it to its users.</p><p><a href=\"/cdn-cgi/access/logout\">Come with another address</a></p>";
        return http.Response.WriteAsync($$"""
            <!doctype html>
            <html lang="en">
            <head>
              <meta charset="utf-8" /><meta name="viewport" content="width=device-width, initial-scale=1" /><title>Overworld</title>
              <style>
                body { margin: 0; min-height: 100vh; display: grid; place-items: center; font: 17px/1.5 Georgia, serif; color: #f4ead2; background: #17131f; }
                main { box-sizing: border-box; width: min(420px, calc(100vw - 32px)); padding: 22px 26px; background: #241b30; border: 1px solid #a48b5f; border-radius: 7px; }
                h1 { margin: 0 0 10px; font-weight: 400; font-size: 30px; color: #ffd98a; }
                b { font-weight: 400; color: #ffd98a; overflow-wrap: anywhere; }
                a { color: #ffd98a; }
              </style>
            </head>
            <body><main><h1>Overworld</h1>{{words}}</main></body>
            </html>
            """);
    }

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

public sealed record Allowed(bool Enabled);

public static class AccessServices
{
    public static IServiceCollection AddOverworldAccess(this IServiceCollection services, IConfigurationSection settings)
    {
        services.Configure<AccessSettings>(settings);
        services.AddSingleton<Accounts>();
        services.AddSingleton<SeatGuard>();
        return services;
    }

    /// <summary>Who one is, and for this computer's owner the accounts.</summary>
    public static void MapAccounts(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/me", (HttpContext http) => Visitor.Of(http) is var who ? new { who.Name, Owner = who.IsOwner, Here = who.Account is null } : null);
        var users = app.MapGroup("/api/users").AddEndpointFilter(async (x, next) => Visitor.Of(x.HttpContext).IsOwner ? await next(x) : Results.NotFound());
        users.MapGet("", (Accounts accounts) => accounts.All());
        users.MapPost("", (UserInput body, Accounts accounts) => accounts.Create(body));
        users.MapPut("/{user:int}", (int user, UserInput body, HttpContext http, Accounts accounts) => { accounts.Change(Visitor.Of(http), user, body); return Results.NoContent(); });
        users.MapPut("/{user:int}/enabled", (int user, Allowed body, HttpContext http, Accounts accounts) => { accounts.Enable(Visitor.Of(http), user, body.Enabled); return Results.NoContent(); });
        users.MapDelete("/{user:int}", (int user, HttpContext http, Accounts accounts) => { accounts.Delete(Visitor.Of(http), user); return Results.NoContent(); });
    }
}
