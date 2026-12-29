using System.Security.Claims;

namespace MTGWorld.Server;

/// <summary>
/// Who is asking. <see cref="Email"/> is whom Cloudflare Access let in, in small letters, and null for whoever sits at this computer: the games
/// they begin are theirs by it (WorldPlayer.Owner), and nobody else's are to be seen. <see cref="Gate"/> says who it is, for every request.
/// </summary>
public sealed record Visitor(string Email)
{
    /// <summary>Whoever sits at this computer, or has signed in from elsewhere as its owner (<see cref="AccessSettings.Owner"/>).</summary>
    public static readonly Visitor Here = new((string)null);

    const string AtHome = "here", ByMail = "mail:";

    /// <summary>As the request and the duel hub's connection carry it.</summary>
    public ClaimsPrincipal Principal => new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Email is null ? AtHome : ByMail + Email)], "Overworld"));

    /// <summary>Who that is. One who never came through the gate is nobody, and gets nothing.</summary>
    public static Visitor Of(ClaimsPrincipal user) => user?.FindFirst(ClaimTypes.NameIdentifier)?.Value switch
    {
        AtHome => Here,
        { } x when x.StartsWith(ByMail, StringComparison.Ordinal) && x.Length > ByMail.Length => new(x[ByMail.Length..]),
        _ => throw new InvalidOperationException("Nobody has said who is asking."),
    };

    public static Visitor Of(HttpContext http) => Of(http.User);
}
