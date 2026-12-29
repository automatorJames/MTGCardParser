using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Logs;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>Playing from elsewhere: who is let in at which port, the accounts, and that nobody gets at another's games or duels.</summary>
[Collection(WithCards.Name)]
public sealed class AccessTests(Cards cards) : IAsyncLifetime
{
    readonly List<int> _begun = [];
    readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
    readonly string _folder = Path.Combine(Path.GetTempPath(), "mtgworld-tests", Guid.NewGuid().ToString("N")), _run = Guid.NewGuid().ToString("N")[..8];
    WebApplication _app;
    int _here, _outside;
    Accounts _accounts;
    NewPassword _ann, _bob;

    /// <summary>The gate and the game's own addresses on two real ports, as the program has them, and two people with accounts.</summary>
    public async Task InitializeAsync()
    {
        (_app, _here, _outside) = await Serve();
        _accounts = _app.Services.GetRequiredService<Accounts>();
        (_ann, _bob) = (_accounts.Create($"zz-ann {_run}"), _accounts.Create($"zz-bob {_run}"));
    }

    async Task<(WebApplication, int, int)> Serve()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(x => { x.Listen(IPAddress.Loopback, 0); x.Listen(IPAddress.Loopback, 0); });
        builder.Services.AddOverworldAccess(builder.Configuration.GetSection("Access"), _folder);
        builder.Services.AddSingleton(cards.Store);
        var app = builder.Build();
        app.UseMiddleware<Gate>();
        app.Use(async (http, next) =>
        {
            try { await next(); }
            catch (RefusedException ex) { http.Response.StatusCode = 409; await http.Response.WriteAsync(ex.Message); }
        });
        app.MapAccounts();
        var world = app.MapGroup("/api/world").OnlyTheirOwn(cards.Store);
        foreach (var module in cards.Services.GetRequiredService<Modules>().All)
            module.Map(world);
        world.MapGet("/players/{id:int}", (int id) => cards.Game.Open(id).Id);
        world.MapDelete("/players/{id:int}", (int id) => cards.Store.End(id));
        app.MapGet("/", () => "the game");
        app.MapGet("/who", (HttpContext http) => Visitor.Of(http).Name ?? "here");
        app.MapGet("/favicon.svg", () => "a picture");
        app.MapGet("/assets/{**rest}", (HttpContext http, string rest) => { http.Response.Headers.CacheControl = "public, max-age=604800"; return rest; });
        await app.StartAsync();
        var ports = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>().Addresses.Select(x => new Uri(x).Port).ToList();
        app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<AccessSettings>>().Value.Port = ports[1];
        return (app, ports[0], ports[1]);
    }

    public async Task DisposeAsync()
    {
        foreach (var id in _begun)
            cards.Store.End(id);
        foreach (var x in _accounts.All().Where(x => x.Name.EndsWith(_run)))
            _accounts.Delete(Visitor.Here, x.Id);
        await _app.DisposeAsync();
        _http.Dispose();
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, true);
    }

    int Begin(Visitor who)
    {
        var x = cards.Game.Begin(4, 7, who);
        _begun.Add(x.Id);
        return x.Id;
    }

    Visitor As(NewPassword x) => _accounts.SignIn(x.Name, x.Password);

    /// <summary>Fills in the form, and has the cookie if that was right.</summary>
    async Task<(HttpStatusCode Status, string Cookie)> SignIn(string name, string password, string from = "203.0.113.1", int? port = null)
    {
        using var ask = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{port ?? _outside}/signin") { Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["name"] = name, ["password"] = password }) };
        ask.Headers.Add("Cf-Connecting-Ip", from);
        using var answer = await _http.SendAsync(ask);
        if (!answer.Headers.TryGetValues("Set-Cookie", out var set))
            return (answer.StatusCode, null);
        var cookie = Assert.Single(set);
        Assert.All(new[] { "secure", "httponly", "samesite=lax" }, x => Assert.Contains(x, cookie, StringComparison.OrdinalIgnoreCase));
        return (answer.StatusCode, cookie.Split(';')[0]);
    }

    async Task<string> Cookie(NewPassword x) => (await SignIn(x.Name, x.Password)).Cookie;

    async Task<(HttpStatusCode Status, string Text)> Ask(int port, string path, string cookie = null, HttpMethod method = null, params (string Name, string Value)[] headers)
    {
        using var ask = new HttpRequestMessage(method ?? HttpMethod.Get, $"http://127.0.0.1:{port}{path}");
        if (cookie is not null)
            ask.Headers.Add("Cookie", cookie);
        foreach (var (name, value) in headers)
            ask.Headers.TryAddWithoutValidation(name, value);
        using var answer = await _http.SendAsync(ask);
        return (answer.StatusCode, await answer.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task This_computer_needs_no_account_but_nothing_that_came_from_elsewhere_passes_for_it()
    {
        Assert.Equal((HttpStatusCode.OK, "here"), await Ask(_here, "/who"));
        Assert.Equal(HttpStatusCode.BadRequest, (await Ask(_here, "/who", headers: ("Host", "game.example.com"))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Ask(_here, "/who", headers: ("Cf-Connecting-Ip", "203.0.113.9"))).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Ask(_outside, "/who", headers: ("Host", "localhost"))).Status);
    }

    [Fact]
    public async Task From_outside_one_signs_in_first()
    {
        Assert.Equal(HttpStatusCode.Redirect, (await Ask(_outside, "/", headers: ("Accept", "text/html,*/*"))).Status);
        Assert.Equal(HttpStatusCode.OK, (await Ask(_outside, "/signin")).Status);
        Assert.Equal(HttpStatusCode.OK, (await Ask(_outside, "/favicon.svg")).Status);
        foreach (var path in new[] { "/", "/who", "/api/me", "/api/users", "/api/world/games", "/assets/art/a.jpg", "/api/build", "/signin/", "/hubs/duel" })
            Assert.Equal((path, HttpStatusCode.Unauthorized), (path, (await Ask(_outside, path)).Status));
        var cookie = await Cookie(_ann);
        Assert.Equal((HttpStatusCode.OK, _ann.Name), await Ask(_outside, "/who", cookie));
        // The name in any letters, and as the page to sign in at has nothing more to say.
        Assert.Equal(HttpStatusCode.Redirect, (await SignIn($" {_ann.Name.ToUpperInvariant()} ", _ann.Password)).Status);
        Assert.Equal(HttpStatusCode.Redirect, (await Ask(_outside, "/signin", cookie)).Status);
        foreach (var bad in new[] { "overworld.session=", "overworld.session=nonsense", cookie[..^4] + "AAAA" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await Ask(_outside, "/who", bad)).Status);
        Assert.Equal((HttpStatusCode.Unauthorized, null), await SignIn(_ann.Name, _bob.Password));
        Assert.Equal((HttpStatusCode.Unauthorized, null), await SignIn("nobody at all", _bob.Password));
        Assert.Equal((HttpStatusCode.Unauthorized, null), await SignIn("", ""));
    }

    [Fact]
    public async Task One_stays_signed_in_when_the_server_starts_anew()
    {
        var cookie = await Cookie(_ann);
        var (again, _, outside) = await Serve();
        await using (again)
            Assert.Equal((HttpStatusCode.OK, _ann.Name), await Ask(outside, "/who", cookie));
    }

    [Fact]
    public async Task Guessing_is_stopped_for_whoever_guesses_and_for_nobody_else()
    {
        for (var i = 0; i < 10; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await SignIn(_ann.Name, $"guess {i}", "203.0.113.7")).Status);
        Assert.Equal((HttpStatusCode.TooManyRequests, null), await SignIn(_ann.Name, _ann.Password, "203.0.113.7"));
        Assert.Equal(HttpStatusCode.Redirect, (await SignIn(_ann.Name, _ann.Password, "203.0.113.8")).Status);
    }

    [Fact]
    public async Task What_is_typed_as_a_name_is_shown_again_and_not_run()
    {
        using var answer = await _http.PostAsync($"http://127.0.0.1:{_outside}/signin", new FormUrlEncodedContent(new Dictionary<string, string> { ["name"] = "\"><script>alert(1)</script>", ["password"] = "x" }));
        Assert.DoesNotContain("<script", await answer.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Another_password_or_an_account_switched_off_ends_what_was_signed_in()
    {
        var (ann, bob) = (await Cookie(_ann), await Cookie(_bob));
        var another = _accounts.Reset(_ann.Id);
        Assert.Matches("^[a-z2-9]{4}-[a-z2-9]{4}-[a-z2-9]{4}$", another.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Ask(_outside, "/who", ann)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignIn(_ann.Name, _ann.Password)).Status);
        Assert.Equal((HttpStatusCode.OK, _ann.Name), await Ask(_outside, "/who", await Cookie(another)));
        var game = Begin(As(_bob));
        _accounts.Enable(Visitor.Here, _bob.Id, false);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Ask(_outside, "/who", bob)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignIn(_bob.Name, _bob.Password)).Status);
        Assert.NotNull(cards.Store.Player(game));
        _accounts.Enable(Visitor.Here, _bob.Id, true);
        Assert.Equal((HttpStatusCode.OK, _bob.Name), await Ask(_outside, "/who", bob));
        // Taken away, its games go too, and nobody else's do.
        var anns = Begin(As(another));
        _accounts.Delete(Visitor.Here, _bob.Id);
        Assert.Null(cards.Store.Player(game));
        Assert.NotNull(cards.Store.Player(anns));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Ask(_outside, "/who", bob)).Status);
    }

    [Fact]
    public async Task Only_the_owner_sees_to_the_accounts()
    {
        var ann = await Cookie(_ann);
        Assert.Equal(HttpStatusCode.NotFound, (await Ask(_outside, "/api/users", ann)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await Ask(_outside, $"/api/users/{_bob.Id}", ann, HttpMethod.Delete)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await Ask(_outside, $"/api/users/{_bob.Id}/password", ann, HttpMethod.Post)).Status);
        Assert.Contains(_accounts.All(), x => x.Id == _bob.Id);
        Assert.Contains($"\"owner\":false", (await Ask(_outside, "/api/me", ann)).Text);
        Assert.Contains($"\"here\":true", (await Ask(_here, "/api/me")).Text);
        var list = (await Ask(_here, "/api/users")).Text;
        Assert.Contains(_ann.Name, list);
        Assert.DoesNotContain("hash", list, StringComparison.OrdinalIgnoreCase);
        foreach (var name in new[] { "", "  ", new string('a', 41), "a\nb", _ann.Name.ToUpperInvariant() })
            Assert.Throws<RefusedException>(() => _accounts.Create(name));
    }

    [Fact]
    public async Task The_owner_has_their_own_games_from_elsewhere_and_one_account_for_it()
    {
        // On a computer whose owner has theirs already there can't be another, and theirs isn't touched.
        if (_accounts.All().Any(x => x.Owner))
        {
            Assert.Throws<RefusedException>(() => _accounts.Create($"zz-host {_run}", owner: true));
            return;
        }
        var host = _accounts.Create($"zz-host {_run}", owner: true);
        Assert.Throws<RefusedException>(() => _accounts.Create($"zz-other {_run}", owner: true));
        var (cookie, mine, anns) = (await Cookie(host), Begin(null), Begin(As(_ann)));
        var list = (await Ask(_outside, "/api/world/games", cookie)).Text;
        Assert.Contains($"\"id\":{mine},", list);
        Assert.DoesNotContain($"\"id\":{anns},", list);
        Assert.Equal(HttpStatusCode.OK, (await Ask(_outside, "/api/users", cookie)).Status);
        // From there they can't lock themselves out, and here taking the account away takes no game.
        Assert.Equal(HttpStatusCode.Conflict, (await Ask(_outside, $"/api/users/{host.Id}", cookie, HttpMethod.Delete)).Status);
        _accounts.Delete(Visitor.Here, host.Id);
        Assert.NotNull(cards.Store.Player(mine));
    }

    [Fact]
    public async Task Another_page_can_do_nothing_in_a_visitors_name_and_only_the_pictures_are_given_out()
    {
        var ann = await Cookie(_ann);
        Assert.Equal(HttpStatusCode.Forbidden, (await Ask(_outside, "/who", ann, headers: ("Origin", "https://elsewhere.example"))).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await Ask(_outside, "/signout", ann, HttpMethod.Post, ("Origin", "null"))).Status);
        Assert.Equal(HttpStatusCode.OK, (await Ask(_outside, "/who", ann, headers: [("Host", "game.example.com"), ("Origin", "https://game.example.com")])).Status);
        foreach (var (path, there) in new[] { ("art/a.jpg", true), ("pixel/a.png", true), ("symbols.json", true), ("catalog.json", false), ("bulk/all.json", false), ("", false), ("art/../catalog.json", false), ("art/%2e%2e/catalog.json", false) })
            Assert.Equal((path, there ? HttpStatusCode.OK : HttpStatusCode.NotFound), (path, (await Ask(_outside, "/assets/" + path, ann)).Status));
        Assert.Equal(HttpStatusCode.OK, (await Ask(_here, "/assets/catalog.json")).Status);
        // Cloudflare keeps what is public, and would hand it to anybody.
        using var ask = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{_outside}/assets/art/a.jpg");
        ask.Headers.Add("Cookie", ann);
        using var answer = await _http.SendAsync(ask);
        Assert.True(answer.Headers.CacheControl.Private && !answer.Headers.CacheControl.Public && answer.Headers.CacheControl.MaxAge > TimeSpan.FromDays(6));
    }

    [Fact]
    public async Task Everyone_sees_opens_and_ends_only_the_games_they_began()
    {
        var (anns, bobs, mine) = (Begin(As(_ann)), Begin(As(_bob)), Begin(null));
        var (ann, bob) = (await Cookie(_ann), await Cookie(_bob));
        async Task<List<int>> List(int port, string cookie) => [.. JsonDocument.Parse((await Ask(port, "/api/world/games", cookie)).Text).RootElement.EnumerateArray().Select(x => x.GetProperty("id").GetInt32())];
        Assert.Equal([anns], await List(_outside, ann));
        Assert.Equal([bobs], await List(_outside, bob));
        var here = await List(_here, null);
        Assert.Contains(mine, here);
        Assert.DoesNotContain(anns, here);
        Assert.DoesNotContain(bobs, here);
        foreach (var other in new[] { bobs, mine })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await Ask(_outside, $"/api/world/players/{other}", ann)).Status);
            Assert.Equal(HttpStatusCode.NotFound, (await Ask(_outside, $"/api/world/players/{other}", ann, HttpMethod.Delete)).Status);
            // A module's address, which knows nothing of any of this.
            Assert.Equal(HttpStatusCode.NotFound, (await Ask(_outside, $"/api/world/players/{other}/packs", ann)).Status);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await Ask(_here, $"/api/world/players/{anns}")).Status);
        Assert.Equal((HttpStatusCode.OK, anns.ToString()), await Ask(_outside, $"/api/world/players/{anns}", ann));
        Assert.Equal(HttpStatusCode.OK, (await Ask(_outside, $"/api/world/players/{anns}/packs", ann)).Status);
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
        var (annHerself, bobHimself) = (As(_ann), As(_bob));
        var player = Begin(annHerself);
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
        Seat ann = new(annHerself), bob = new(bobHimself), here = new(Visitor.Here);
        Assert.Equal("yes", await Call(ann, nameof(DuelHub.JoinSeat), "match-of-anns", 0));
        foreach (var other in new[] { bob, here })
            Assert.Equal("There is no such match.", await Call(other, nameof(DuelHub.JoinSeat), "match-of-anns", 0));
        Assert.Equal("There is no such match.", await Call(ann, nameof(DuelHub.JoinSeat), "no-such-match", 0));
        // The assistant would run as this computer's owner, and matches are begun by the game alone; a new method of the hub's isn't offered either until it is written down.
        foreach (var method in typeof(DuelHub).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Select(x => x.Name).Where(x => x.StartsWith("Assistant") || x == nameof(DuelHub.CreateMatch)))
            Assert.Equal("That isn\u2019t offered here.", await Call(ann, method, "match-of-anns", 0, "hello"));
        Assert.Equal("yes", await Call(ann, nameof(DuelHub.ReportBug), "match-of-anns", 0, new BugReportInput("Odd", "It hung.", "engine", null)));
        Assert.Equal($"[From a visitor, {_ann.Name}]\nIt hung.", ((BugReportInput)got[2]).Description);
        // It is over, and nobody's any more: whoever sat there can still get up.
        cards.Store.Void(cards.Store.Playing(player).AnteId);
        Assert.Equal("yes", await Call(ann, nameof(DuelHub.LeaveSeat), "match-of-anns", 0));
        Assert.Equal("There is no such match.", await Call(new Seat(annHerself), nameof(DuelHub.JoinSeat), "match-of-anns", 0));
        // The connection of somebody who is signed out meanwhile is cut off with the next thing they do.
        _accounts.Reset(_ann.Id);
        Assert.Equal("You aren\u2019t signed in any more.", await Call(ann, nameof(DuelHub.LeaveSeat), "match-of-anns", 0));
        Assert.True(ann.ConnectionAborted.IsCancellationRequested);
    }
}
