using System.Net;

namespace MTGDuel.Server;

/// <summary>
/// What only this computer may ask of the server. The service is open to the local network, for playing, decks and replays, but it runs as its owner: the debug assistant,
/// the playtest runs and the tools at /mcp start or steer agents with their sign-in, which no other machine may.
/// </summary>
public static class HereOnly
{
    public const string Refusal = "Only on the computer the duel server runs on.";

    /// <summary>Whether a connection comes from this computer: over loopback, or from its own address to itself.</summary>
    public static bool IsHere(IPAddress remote, IPAddress local)
    {
        static IPAddress Plain(IPAddress x) => x is { IsIPv4MappedToIPv6: true } ? x.MapToIPv4() : x;
        return remote is not null && (IPAddress.IsLoopback(Plain(remote)) || Plain(remote).Equals(Plain(local)));
    }

    public static bool IsHere(HttpContext http) => IsHere(http.Connection.RemoteIpAddress, http.Connection.LocalIpAddress);

    /// <summary>Whether a request is one of those: the tools, and anything about playtests that isn't only looking.</summary>
    public static bool Guards(string method, PathString path) =>
        path.StartsWithSegments("/mcp", StringComparison.OrdinalIgnoreCase)
        || !HttpMethods.IsGet(method) && !HttpMethods.IsHead(method)
            && (path.Value ?? "").Split('/', StringSplitOptions.RemoveEmptyEntries).Contains("playtest", StringComparer.OrdinalIgnoreCase);
}
