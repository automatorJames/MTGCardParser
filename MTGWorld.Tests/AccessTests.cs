using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Logs;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>Playing from elsewhere: who is let in at which port, and that nobody gets at another's games or duels.</summary>
[Collection(WithCards.Name)]
public sealed class AccessTests(Cards cards) : IAsyncLifetime
{
    const string Team = "tavern", Audience = "the-game", Ann = "ann@example.com", Bob = "bob@example.com", Host = "host@example.com";

    readonly List<int> _begun = [];
    readonly RSA _rsa = RSA.Create(2048), _forged = RSA.Create(2048);
    readonly HttpClient _http = new();
    WebApplication _app;
    int _here, _outside, _asked;
    IConfigurationRoot _settings;

    /// <summary>The gate and the game's own addresses on two real ports, as the program has them, with keys of the test's own for Cloudflare's.</summary>
    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.WebHost.ConfigureKestrel(x => { x.Listen(IPAddress.Loopback, 0); x.Listen(IPAddress.Loopback, 0); });
        _settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string> { ["Access:Team"] = Team, ["Access:Audience"] = Audience, ["Access:Owner"] = " Host@Example.com" }).Build();
        builder.Services.AddOverworldAccess(_settings.GetSection("Access"), _ => { Interlocked.Increment(ref _asked); return Task.FromResult(Certs()); });
        builder.Services.AddSingleton(cards.Store);
        _app = builder.Build();
        _app.UseMiddleware<Gate>();
        _app.Use(async (http, next) =>
        {
            try { await next(); }
            catch (RefusedException ex) { http.Response.StatusCode = 409; await http.Response.WriteAsync(ex.Message); }
        });
        var world = _app.MapGroup("/api/world").OnlyTheirOwn(cards.Store);
        foreach (var module in cards.Services.GetRequiredService<Modules>().All)
            module.Map(world);
        world.MapGet("/players/{id:int}", (int id) => cards.Game.Open(id).Id);
        world.MapDelete("/players/{id:int}", (int id) => cards.Store.End(id));
        _app.MapGet("/who", (HttpContext http) => Visitor.Of(http).Email ?? "here");
        _app.MapGet("/assets/{**rest}", (string rest) => rest);
        await _app.StartAsync();
        var ports = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>().Addresses.Select(x => new Uri(x).Port).ToList();
        (_here, _outside) = (ports[0], ports[1]);
        Set("Port", _outside.ToString());
    }

    void Set(string key, string value)
    {
        _settings["Access:" + key] = value;
        _settings.Reload();
    }

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        foreach (var id in _begun)
            cards.Store.End(id);
        _http.Dispose();
    }

    int Begin(Visitor who)
    {
        var x = cards.Game.Begin(4, 7, who);
        _begun.Add(x.Id);
        return x.Id;
    }

    string Certs()
    {
        var key = _rsa.ExportParameters(false);
        return JsonSerializer.Serialize(new { keys = new[] { new { kid = "one", kty = "RSA", alg = "RS256", use = "sig", e = Base64UrlEncoder.Encode(key.Exponent), n = Base64UrlEncoder.Encode(key.Modulus) } } });
    }

    string Token(string email, string audience = Audience, string team = Team, RSA rsa = null, int minutes = 60, string kid = "one") => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = $"https://{team}.cloudflareaccess.com", Audience = audience, IssuedAt = DateTime.UtcNow.AddHours(-3), NotBefore = DateTime.UtcNow.AddHours(-3), Expires = DateTime.UtcNow.AddMinutes(minutes),
        Claims = email is null ? [] : new Dictionary<string, object> { ["email"] = email },
        SigningCredentials = new SigningCredentials(new RsaSecurityKey(rsa ?? _rsa) { KeyId = kid }, SecurityAlgorithms.RsaSha256),
    });

    async Task<(HttpStatusCode Status, string Text)> Ask(int port, string path, string token = null, HttpMethod method = null, params (string Name, string Value)[] headers)
    {
        using var ask = new HttpRequestMessage(method ?? HttpMethod.Get, $"http://127.0.0.1:{port}{path}");
        if (token is not null)
            ask.Headers.Add("Cf-Access-Jwt-Assertion", token);
        foreach (var (name, value) in headers)
            ask.Headers.TryAddWithoutValidation(name, value);
        using var answer = await _http.SendAsync(ask);
        return (answer.StatusCode, await answer.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task This_computer_needs_no_token_but_nothing_that_came_from_elsewhere_passes_for_it()
    {
        Assert.Equal((HttpStatusCode.OK, "here"), await Ask(_here, "/who"));
        Assert.Equal(HttpStatusCode.BadRequest, (await Ask(_here, "/who", headers: ("Host", "game.example.com"))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Ask(_here, "/who", headers: ("Cf-Connecting-Ip", "203.0.113.9"))).Status);
        // A token is no use there either: it says nothing that anyone listens to.
        Assert.Equal("here", (await Ask(_here, "/who", Token(Ann))).Text);
    }

    [Fact]
    public async Task From_outside_only_a_token_of_Cloudflares_for_this_game_will_do()
    {
        Assert.Equal((HttpStatusCode.OK, Ann), await Ask(_outside, "/who", Token("Ann@Example.com")));
        Assert.Equal((HttpStatusCode.OK, Ann), await Ask(_outside, "/who", headers: ("Cookie", $"CF_Authorization={Token(Ann)}")));
        foreach (var bad in new[] { null, "nonsense", Token(Ann, audience: "another-app"), Token(Ann, team: "another-team"), Token(Ann, rsa: _forged), Token(Ann, minutes: -30), Token(null) })
            Assert.Equal(HttpStatusCode.Unauthorized, (await Ask(_outside, "/who", bad)).Status);
        // Saying that one is at this computer, or somebody else, doesn't make it so.
        Assert.Equal(HttpStatusCode.Unauthorized, (await Ask(_outside, "/who", headers: [("Host", "localhost"), ("Cf-Access-Authenticated-User-Email", Host)])).Status);
    }

    [Fact]
    public async Task Without_its_settings_nobody_is_let_in_and_the_owner_is_at_home_wherever_they_are()
    {
        Assert.Equal("here", (await Ask(_outside, "/who", Token(Host))).Text);
        Set("Audience", "");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Ask(_outside, "/who", Token(Host))).Status);
        Assert.Equal("here", (await Ask(_here, "/who")).Text);
    }

    [Fact]
    public async Task The_keys_are_kept_and_not_asked_for_with_every_token_that_names_another()
    {
        for (var i = 0; i < 5; i++)
        {
            await Ask(_outside, "/who", Token(Ann));
            await Ask(_outside, "/who", Token(Ann, rsa: _forged, kid: $"other{i}"));
        }
        Assert.Equal(1, _asked);
    }

    [Fact]
    public async Task Another_page_can_do_nothing_in_a_visitors_name_and_only_the_pictures_are_given_out()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await Ask(_outside, "/who", Token(Ann), headers: ("Origin", "https://elsewhere.example"))).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await Ask(_outside, "/who", Token(Ann), headers: ("Origin", "null"))).Status);
        Assert.Equal(HttpStatusCode.OK, (await Ask(_outside, "/who", Token(Ann), headers: [("Host", "game.example.com"), ("Origin", "https://game.example.com")])).Status);
        foreach (var (path, there) in new[] { ("art/a.jpg", true), ("pixel/a.png", true), ("symbols.json", true), ("catalog.json", false), ("bulk/all.json", false), ("", false), ("art/../catalog.json", false), ("art/%2e%2e/catalog.json", false) })
            Assert.Equal((path, there ? HttpStatusCode.OK : HttpStatusCode.NotFound), (path, (await Ask(_outside, "/assets/" + path, Token(Ann))).Status));
        Assert.Equal(HttpStatusCode.OK, (await Ask(_here, "/assets/catalog.json")).Status);
    }

    [Fact]
    public async Task Everyone_sees_opens_and_ends_only_the_games_they_began()
    {
        var (anns, bobs, mine) = (Begin(new Visitor(Ann)), Begin(new Visitor(Bob)), Begin(null));
        async Task<List<int>> List(int port, string token) => [.. JsonDocument.Parse((await Ask(port, "/api/world/games", token)).Text).RootElement.EnumerateArray().Select(x => x.GetProperty("id").GetInt32())];
        Assert.Equal([anns], await List(_outside, Token(Ann)));
        Assert.Equal([bobs], await List(_outside, Token(Bob)));
        foreach (var list in new[] { await List(_here, null), await List(_outside, Token(Host)) })
        {
            Assert.Contains(mine, list);
            Assert.DoesNotContain(anns, list);
            Assert.DoesNotContain(bobs, list);
        }
        foreach (var other in new[] { bobs, mine })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await Ask(_outside, $"/api/world/players/{other}", Token(Ann))).Status);
            Assert.Equal(HttpStatusCode.NotFound, (await Ask(_outside, $"/api/world/players/{other}", Token(Ann), HttpMethod.Delete)).Status);
            // A module's address, which knows nothing of any of this.
            Assert.Equal(HttpStatusCode.NotFound, (await Ask(_outside, $"/api/world/players/{other}/packs", Token(Ann))).Status);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await Ask(_here, $"/api/world/players/{anns}")).Status);
        Assert.Equal((HttpStatusCode.OK, anns.ToString()), await Ask(_outside, $"/api/world/players/{anns}", Token(Ann)));
        Assert.Equal(HttpStatusCode.OK, (await Ask(_outside, $"/api/world/players/{anns}/packs", Token(Ann))).Status);
        Assert.Equal(HttpStatusCode.OK, (await Ask(_outside, $"/api/world/players/{mine}", Token(Host))).Status);
    }

    [Fact]
    public void Every_address_of_a_game_calls_it_id_as_that_is_what_is_looked_at()
    {
        var all = ((IEndpointRouteBuilder)_app).DataSources.SelectMany(x => x.Endpoints).OfType<RouteEndpoint>().Select(x => x.RoutePattern).Where(x => x.RawText.Contains("/players")).ToList();
        Assert.True(all.Count > 80, $"{all.Count}");
        Assert.All(all, x => Assert.StartsWith("/api/world/players/{id:int}", x.RawText));
    }

    sealed class Seat(Visitor who) : HubCallerContext
    {
        readonly CancellationTokenSource _gone = new();
        public override string ConnectionId => "seat";
        public override string UserIdentifier => null;
        public override ClaimsPrincipal User => who.Principal;
        public override IDictionary<object, object> Items { get; } = new Dictionary<object, object>();
        public override IFeatureCollection Features { get; } = new FeatureCollection();
        public override CancellationToken ConnectionAborted => _gone.Token;
        public override void Abort() => _gone.Cancel();
    }

    [Fact]
    public async Task At_the_duel_hub_one_has_only_ones_own_matches_and_never_the_assistant()
    {
        var player = Begin(new Visitor(Ann));
        cards.Store.Stake(player, "Juggernaut", "Forest", "Juggernaut", "match-of-anns");
        var guard = _app.Services.GetRequiredService<SeatGuard>();
        IReadOnlyList<object> got = null;
        async Task<string> Call(Seat seat, string method, params object[] args)
        {
            try
            {
                await guard.InvokeMethodAsync(new HubInvocationContext(seat, _app.Services, null, typeof(DuelHub).GetMethod(method), args), x => { got = x.HubMethodArguments; return new(true); });
                return "yes";
            }
            catch (HubException ex) { return ex.Message; }
        }
        Seat ann = new(new Visitor(Ann)), bob = new(new Visitor(Bob)), here = new(Visitor.Here);
        Assert.Equal("yes", await Call(ann, nameof(DuelHub.JoinSeat), "match-of-anns", 0));
        foreach (var other in new[] { bob, here })
            Assert.Equal("There is no such match.", await Call(other, nameof(DuelHub.JoinSeat), "match-of-anns", 0));
        Assert.Equal("There is no such match.", await Call(ann, nameof(DuelHub.JoinSeat), "no-such-match", 0));
        // The assistant would run as this computer's owner, and matches are begun by the game alone; a new method of the hub's isn't offered either until it is written down.
        foreach (var method in typeof(DuelHub).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Select(x => x.Name).Where(x => x.StartsWith("Assistant") || x == nameof(DuelHub.CreateMatch)))
            Assert.Equal("That isn\u2019t offered here.", await Call(ann, method, "match-of-anns", 0, "hello"));
        Assert.Equal("yes", await Call(ann, nameof(DuelHub.ReportBug), "match-of-anns", 0, new BugReportInput("Odd", "It hung.", "engine", null)));
        Assert.Equal($"[From a visitor, {Ann}]\nIt hung.", ((BugReportInput)got[2]).Description);
        // It is over, and nobody's any more: whoever sat there can still get up.
        cards.Store.Void(cards.Store.Playing(player).AnteId);
        Assert.Equal("yes", await Call(ann, nameof(DuelHub.LeaveSeat), "match-of-anns", 0));
        Assert.Equal("There is no such match.", await Call(new Seat(new Visitor(Ann)), nameof(DuelHub.JoinSeat), "match-of-anns", 0));
    }
}
