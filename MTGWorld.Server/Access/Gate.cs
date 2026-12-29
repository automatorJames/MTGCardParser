using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace MTGWorld.Server;

/// <summary>Playing from elsewhere: the port that cloudflared connects to, by which whatever comes from outside is known. 0 for none.</summary>
public sealed class AccessSettings
{
    public int Port { get; set; }
}

/// <summary>
/// Every request passes here first, and leaves with a <see cref="Visitor"/> or not at all. The server has two ports, both open to this computer
/// only: its own, which asks for nothing, and the one cloudflared connects to, where one signs in (<see cref="SignIn"/>). By which port it came is
/// the whole test, as cloudflared too connects from this computer.
/// </summary>
public sealed class Gate(RequestDelegate next, IOptions<AccessSettings> settings, SignIn signIn)
{
    /// <summary>What of the pictures' folder is for the page. There is more in it: the catalogs, and everything they were made from.</summary>
    static readonly HashSet<string> Pictures = new(StringComparer.OrdinalIgnoreCase) { "art", "pixel", "scans", "symbols", "setsymbols", "tokens", "symbols.json", "tokens.json" };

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
        if (path == SignIn.In || path == SignIn.Out)
        {
            await signIn.Answer(http);
            return;
        }
        // What the page to sign in at shows.
        if (path == "/favicon.svg" || path.StartsWithSegments("/title"))
        {
            await next(http);
            return;
        }
        if (signIn.Who(http) is not { } who)
        {
            if (HttpMethods.IsGet(http.Request.Method) && http.Request.Headers.Accept.ToString().Contains("text/html"))
                http.Response.Redirect(SignIn.In);
            else
                await Refuse(http, StatusCodes.Status401Unauthorized, "You aren\u2019t signed in. Load the page again.");
            return;
        }
        if (http.Request.Path.StartsWithSegments("/assets", out var picture) && !Pictures.Contains(picture.Value.Trim('/').Split('/')[0]))
        {
            http.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        http.User = who.Principal;
        await next(http);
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

/// <summary>An account to be made: with <see cref="Own"/> it is for this computer's owner themselves.</summary>
public sealed record NewUser(string Name, bool Own = false);
public sealed record UserChange(bool Enabled);

public static class AccessServices
{
    /// <param name="folder">Where the keys are kept that the cookies are sealed with, so that one stays signed in when the server starts anew.</param>
    public static IServiceCollection AddOverworldAccess(this IServiceCollection services, IConfigurationSection settings, string folder)
    {
        services.Configure<AccessSettings>(settings);
        var keys = services.AddDataProtection().SetApplicationName("Overworld").PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(folder, "keys")));
        if (OperatingSystem.IsWindows())
            keys.ProtectKeysWithDpapi();
        services.AddSingleton<Accounts>();
        services.AddSingleton<SignIn>();
        services.AddSingleton<SeatGuard>();
        return services;
    }

    /// <summary>Who one is, and for this computer's owner the accounts.</summary>
    public static void MapAccounts(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/me", (HttpContext http) => Visitor.Of(http) is var who ? new { who.Name, Owner = who.IsOwner, Here = who.Account is null } : null);
        var users = app.MapGroup("/api/users").AddEndpointFilter(async (x, next) => Visitor.Of(x.HttpContext).IsOwner ? await next(x) : Results.NotFound());
        users.MapGet("", (Accounts accounts) => accounts.All());
        users.MapPost("", (NewUser body, Accounts accounts) => accounts.Create(body.Name, body.Own));
        users.MapPost("/{user:int}/password", (int user, Accounts accounts) => accounts.Reset(user));
        users.MapPut("/{user:int}", (int user, UserChange body, HttpContext http, Accounts accounts) => { accounts.Enable(Visitor.Of(http), user, body.Enabled); return Results.NoContent(); });
        users.MapDelete("/{user:int}", (int user, HttpContext http, Accounts accounts) => { accounts.Delete(Visitor.Of(http), user); return Results.NoContent(); });
    }
}
