using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace MTGWorld.Server;

/// <summary>
/// Playing from elsewhere, through the Cloudflare tunnel. These are this computer's own and in no repository (Service/README.md): they are read
/// again whenever they are changed. Without <see cref="Team"/> and <see cref="Audience"/> nobody is let in from outside.
/// </summary>
public sealed class AccessSettings
{
    /// <summary>The port that cloudflared connects to: whatever comes in there comes from outside. 0 for none.</summary>
    public int Port { get; set; }

    /// <summary>The team's name at Cloudflare: what stands before ".cloudflareaccess.com".</summary>
    public string Team { get; set; }

    /// <summary>The tag (AUD) of the Access application that stands before this game. A token for another application of the team's is no good here.</summary>
    public string Audience { get; set; }

    /// <summary>The address this computer's owner signs in with elsewhere: they have the games there that they have here.</summary>
    public string Owner { get; set; }

    public bool IsOpen => !string.IsNullOrWhiteSpace(Team) && !string.IsNullOrWhiteSpace(Audience);

    public string Issuer
    {
        get
        {
            var name = Team.Trim().TrimEnd('/');
            name = name.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? name["https://".Length..] : name;
            return $"https://{(name.Contains('.') ? name : name + ".cloudflareaccess.com").ToLowerInvariant()}";
        }
    }
}

/// <summary>
/// Reads the token that Cloudflare Access puts on every request it lets through, and holds it against Cloudflare's own keys: that the request came
/// by the tunnel is not enough, since the tunnel would also carry it if Access were taken away or set up wrongly.
/// </summary>
public sealed class AccessTokens(IOptionsMonitor<AccessSettings> settings, Func<string, Task<string>> fetch)
{
    /// <summary>How long the keys are good for, and how soon they are asked for again when a token names one that isn't among them.</summary>
    static readonly TimeSpan Fresh = TimeSpan.FromHours(6), Again = TimeSpan.FromMinutes(1);

    sealed record Keys(string Issuer, IList<SecurityKey> All, DateTime At);

    readonly JsonWebTokenHandler _handler = new();
    readonly SemaphoreSlim _fetching = new(1);
    volatile Keys _keys;

    /// <summary>The address of whoever the token was made out to, in small letters; or null where it isn't good.</summary>
    public async Task<string> Email(string token)
    {
        var now = settings.CurrentValue;
        if (!now.IsOpen || string.IsNullOrEmpty(token))
            return null;
        var keys = await Get(now.Issuer, Fresh);
        var read = await Read(token, now, keys);
        if (read.Exception is SecurityTokenSignatureKeyNotFoundException && await Get(now.Issuer, Again) is var newer && newer != keys)
            read = await Read(token, now, newer);
        return read.IsValid && read.Claims.TryGetValue("email", out var email) && email is string { Length: > 0 } at ? at.Trim().ToLowerInvariant() : null;
    }

    Task<TokenValidationResult> Read(string token, AccessSettings now, Keys keys) => _handler.ValidateTokenAsync(token, new TokenValidationParameters
    {
        ValidIssuer = now.Issuer,
        ValidAudience = now.Audience.Trim(),
        IssuerSigningKeys = keys.All,
        ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
        ClockSkew = TimeSpan.FromMinutes(1),
    });

    async Task<Keys> Get(string issuer, TimeSpan old)
    {
        bool Good(Keys x) => x is not null && x.Issuer == issuer && DateTime.UtcNow - x.At < old;
        if (_keys is var there && Good(there))
            return there;
        await _fetching.WaitAsync();
        try
        {
            if (Good(_keys))
                return _keys;
            return _keys = new Keys(issuer, new JsonWebKeySet(await fetch($"{issuer}/cdn-cgi/access/certs")).GetSigningKeys(), DateTime.UtcNow);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && _keys is { } last && last.Issuer == issuer)
        {
            // Cloudflare can't be asked just now: the keys change every few weeks, so those from before will do.
            return last;
        }
        finally
        {
            _fetching.Release();
        }
    }
}
