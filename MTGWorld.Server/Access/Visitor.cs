using System.Security.Claims;

namespace MTGWorld.Server;

/// <summary>
/// Who is asking, as <see cref="Gate"/> says for every request: whoever sits at this computer, who has no need of an account, or somebody
/// elsewhere who has one (<see cref="Accounts"/>), by the address Cloudflare knows them by.
/// </summary>
public sealed record Visitor(int? Account, string Name, bool IsOwner, string Email = null)
{
    /// <summary>Whoever sits at this computer.</summary>
    public static readonly Visitor Here = new(null, null, true);

    /// <summary>Whose games are theirs (WorldPlayer.UserId): this computer's owner has those that are nobody's, wherever they play.</summary>
    public int? Games => IsOwner ? null : Account;

    const string AtHome = "here", Owns = "overworld:owner";

    /// <summary>As the request and the duel hub's connection carry it.</summary>
    public ClaimsPrincipal Principal => new(new ClaimsIdentity(Account is not { } id ? [new Claim(ClaimTypes.NameIdentifier, AtHome)] :
        [new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Name, Name), new Claim(Owns, IsOwner.ToString()), new Claim(ClaimTypes.Email, Email)], "Overworld"));

    /// <summary>Who that is. One who never came through the gate is nobody, and gets nothing.</summary>
    public static Visitor Of(ClaimsPrincipal user) => user?.FindFirst(ClaimTypes.NameIdentifier)?.Value switch
    {
        AtHome => Here,
        { } x when int.TryParse(x, out var id) => new(id, user.FindFirst(ClaimTypes.Name).Value, user.FindFirst(Owns).Value == bool.TrueString, user.FindFirst(ClaimTypes.Email).Value),
        _ => throw new InvalidOperationException("Nobody has said who is asking."),
    };

    public static Visitor Of(HttpContext http) => Of(http.User);
}
