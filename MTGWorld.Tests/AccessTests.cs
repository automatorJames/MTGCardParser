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
    readonly string _run = Guid.NewGuid().ToString("N")[..8];
    WebApplication _app;
    int _here, _outside;
    Accounts _accounts;
    /// <summary>Somebody with an account, by the address they come with.</summary>
    sealed record Person(int Id, string Name, string Email);
    Person _ann, _bob;

    /// <summary>The gate and the game's own addresses on two real ports, as the program has them, and two people with accounts.</summary>
    public async Task InitializeAsync()
    {
        (_app, _here, _outside) = await Serve();
        _accounts = _app.Services.GetRequiredService<Accounts>();
        (_ann, _bob) = (Add("ann"), Add("bob"));
    }

    async Task<(WebApplication, int, int)> Serve()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(x => { x.Listen(IPAddress.Loopback, 0); x.Listen(IPAddress.Loopback, 0); });
        builder.Services.AddOverworldAccess(builder.Configuration.GetSection("Access"));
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
        foreach (var x in _accounts.All().Where(x => x.Name.Contains(_run)))
            _accounts.Delete(Visitor.Here, x.Id);
        await _app.DisposeAsync();
        _http.Dispose();
    }

    int Begin(Visitor who)
    {
        var x = cards.Game.Begin(4, 7, who);
        _begun.Add(x.Id);
        return x.Id;
    }

    Person Add(string name, bool own = false)
    {
        var (called, email) = ($"zz-{name} {_run}", $"{name}.{_run}@example.com");
        return new(_accounts.Create(new(email, called, own)), called, email);
    }

    Visitor As(Person x) => _accounts.By(x.Email);

    async Task<(HttpStatusCode Status, string Text)> Ask(int port, string path, string email = null, HttpMethod method = null, params (string Name, string Value)[] headers)
    {
        using var ask = new HttpRequestMessage(method ?? HttpMethod.Get, $"http://127.0.0.1:{port}{path}");
        if (email is not null)
            ask.Headers.Add(Gate.Address, email);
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
    public async Task From_outside_one_is_whoever_cloudflare_says()
    {
        foreach (var path in new[] { "/", "/who", "/api/me", "/api/users", "/api/world/games", "/assets/art/a.jpg", "/api/build", "/favicon.svg", "/hubs/duel" })
            foreach (var email in new[] { null, "", _ann.Name, "@example.com", $"{_ann.Email}, {_bob.Email}", $"{_ann.Email},{_bob.Email}" })
                Assert.Equal((path, email, HttpStatusCode.Unauthorized), (path, email, (await Ask(_outside, path, email)).Status));
        Assert.Equal((HttpStatusCode.OK, _ann.Name), await Ask(_outside, "/who", _ann.Email));
        Assert.Equal((HttpStatusCode.OK, _ann.Name), await Ask(_outside, "/who", _ann.Email.ToUpperInvariant()));
        Assert.NotNull(_accounts.All().Single(x => x.Id == _ann.Id).LastHere);
        // Somebody who is kept out is told so on the page, and with which address they came; nothing in it is run.
        var odd = $"<b>odd.{_run}@example.com";
        _accounts.Enable(Visitor.Here, _accounts.Enter(odd).Account.Value, false);
        var (status, page) = await Ask(_outside, "/", odd, headers: ("Accept", "text/html,*/*"));
        Assert.Equal(HttpStatusCode.Forbidden, status);
        Assert.Contains($"&lt;b&gt;odd.{_run}@example.com", page);
        Assert.Contains("Access application", (await Ask(_outside, "/", headers: ("Accept", "text/html,*/*"))).Text);
        // Here it means nothing.
        Assert.Equal((HttpStatusCode.OK, "here"), await Ask(_here, "/who", _ann.Email));
    }

    [Fact]
    public async Task Whoever_cloudflare_lets_by_has_an_account_from_their_first_visit_on()
    {
        var email = $"new.{_run}@example.com";
        // The page asks for many things at once.
        var answers = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => Ask(_outside, "/who", i % 2 == 0 ? email : email.ToUpperInvariant())));
        Assert.All(answers, x => Assert.Equal((HttpStatusCode.OK, $"new.{_run}"), x));
        var user = Assert.Single(_accounts.All(), x => x.Email == email);
        Assert.Equal((false, true, 0), (user.Owner, user.Enabled, user.Games));
        Assert.Equal("[]", (await Ask(_outside, "/api/world/games", email)).Text);
        Assert.Equal(HttpStatusCode.NotFound, (await Ask(_outside, "/api/users", email)).Status);
        // Another of the same front is somebody else, and so is one that only looks the same.
        Assert.Equal((HttpStatusCode.OK, $"new.{_run} 2"), await Ask(_outside, "/who", $"new.{_run}@example.org"));
        Assert.NotEqual(_ann.Id, _accounts.Enter(_ann.Email.Replace('a', '\uff41')).Account);
        Assert.Equal(_ann.Id, _accounts.Enter(_ann.Email).Account);
        // A long one gets in as well, and whoever is kept out isn't let in as somebody new.
        Assert.NotNull(_accounts.Enter($"{_run}{new string('x', 60)}@example.com"));
        _accounts.Enable(Visitor.Here, user.Id, false);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Ask(_outside, "/who", email)).Status);
        Assert.Single(_accounts.All(), x => x.Email == email);
    }

    [Fact]
    public async Task Another_address_or_an_account_switched_off_counts_at_once()
    {
        _accounts.Change(Visitor.Here, _ann.Id, new($" New.{_ann.Email.ToUpperInvariant()} ", _ann.Name));
        Assert.Null(As(_ann));
        Assert.Equal((HttpStatusCode.OK, _ann.Name), await Ask(_outside, "/who", "new." + _ann.Email));
        var (game, anns) = (Begin(As(_bob)), Begin(_accounts.By("new." + _ann.Email)));
        _accounts.Enable(Visitor.Here, _bob.Id, false);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Ask(_outside, "/who", _bob.Email)).Status);
        Assert.NotNull(cards.Store.Player(game));
        _accounts.Enable(Visitor.Here, _bob.Id, true);
        Assert.Equal((HttpStatusCode.OK, _bob.Name), await Ask(_outside, "/who", _bob.Email));
        // Taken away, its games go too, and nobody else's do.
        _accounts.Delete(Visitor.Here, _bob.Id);
        Assert.Null(cards.Store.Player(game));
        Assert.NotNull(cards.Store.Player(anns));
        Assert.Null(As(_bob));
        // Whoever Cloudflare still lets by can begin anew.
        Assert.Equal((HttpStatusCode.OK, $"bob.{_run}"), await Ask(_outside, "/who", _bob.Email));
    }

    [Fact]
    public async Task Only_the_owner_sees_to_the_accounts()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Ask(_outside, "/api/users", _ann.Email)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await Ask(_outside, $"/api/users/{_bob.Id}", _ann.Email, HttpMethod.Delete)).Status);
        Assert.Contains(_accounts.All(), x => x.Id == _bob.Id);
        Assert.Contains("\"owner\":false", (await Ask(_outside, "/api/me", _ann.Email)).Text);
        Assert.Contains("\"here\":true", (await Ask(_here, "/api/me")).Text);
        Assert.Contains(_ann.Email, (await Ask(_here, "/api/users")).Text);
        foreach (var email in new[] { null, "", "ann", "@example.com", "ann@", "a@b@c", "a b@example.com", "a\nb@example.com", new string('a', 250) + "@b.cd", _ann.Email.ToUpperInvariant() })
            Assert.Throws<RefusedException>(() => _accounts.Create(new(email, $"zz-other {_run}")));
        foreach (var name in new[] { new string('a', 41), "a\nb", _ann.Name.ToUpperInvariant() })
            Assert.Throws<RefusedException>(() => _accounts.Create(new($"other.{_run}@example.com", name)));
        Assert.Throws<RefusedException>(() => _accounts.Change(Visitor.Here, _bob.Id, new(_ann.Email, _bob.Name)));
        // With no name it is called by the front of the address.
        var id = _accounts.Create(new($"zz-{_run}@example.com"));
        Assert.Equal($"zz-{_run}", _accounts.All().Single(x => x.Id == id).Name);
    }

    [Fact]
    public async Task The_owner_has_their_own_games_from_elsewhere_and_one_account_for_it()
    {
        // On a computer whose owner has theirs already there can't be another, and theirs isn't touched.
        if (_accounts.All().Any(x => x.Owner))
        {
            Assert.Throws<RefusedException>(() => Add("host", own: true));
            Assert.Throws<RefusedException>(() => _accounts.Change(Visitor.Here, _ann.Id, new(_ann.Email, _ann.Name, true)));
            return;
        }
        // An account that turns out to be theirs brings its games along.
        var host = Add("host");
        var (before, mine, anns) = (Begin(As(host)), Begin(null), Begin(As(_ann)));
        _accounts.Change(Visitor.Here, host.Id, new(host.Email, host.Name, true));
        Assert.Throws<RefusedException>(() => Add("other", own: true));
        var list = (await Ask(_outside, "/api/world/games", host.Email)).Text;
        Assert.Contains($"\"id\":{mine},", list);
        Assert.Contains($"\"id\":{before},", list);
        Assert.DoesNotContain($"\"id\":{anns},", list);
        Assert.Equal(HttpStatusCode.OK, (await Ask(_outside, "/api/users", host.Email)).Status);
        // From there they can't lock themselves out, and here taking the account away takes no game.
        Assert.Equal(HttpStatusCode.Conflict, (await Ask(_outside, $"/api/users/{host.Id}", host.Email, HttpMethod.Delete)).Status);
        Assert.Throws<RefusedException>(() => _accounts.Change(As(host), host.Id, new("other." + host.Email, host.Name)));
        _accounts.Change(As(host), host.Id, new(host.Email, host.Name + "!"));
        Assert.True(As(host).IsOwner);
        _accounts.Delete(Visitor.Here, host.Id);
        Assert.NotNull(cards.Store.Player(mine));
        Assert.NotNull(cards.Store.Player(before));
    }

    [Fact]
    public async Task Another_page_can_do_nothing_in_a_visitors_name_and_only_the_pictures_are_given_out()
    {
        var ann = _ann.Email;
        Assert.Equal(HttpStatusCode.Forbidden, (await Ask(_outside, "/who", ann, headers: ("Origin", "https://elsewhere.example"))).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await Ask(_outside, "/api/world/players", ann, HttpMethod.Post, ("Origin", "null"))).Status);
        Assert.Equal(HttpStatusCode.OK, (await Ask(_outside, "/who", ann, headers: [("Host", "game.example.com"), ("Origin", "https://game.example.com")])).Status);
        foreach (var (path, there) in new[] { ("art/a.jpg", true), ("pixel/a.png", true), ("symbols.json", true), ("catalog.json", false), ("bulk/all.json", false), ("", false), ("art/../catalog.json", false), ("art/%2e%2e/catalog.json", false) })
            Assert.Equal((path, there ? HttpStatusCode.OK : HttpStatusCode.NotFound), (path, (await Ask(_outside, "/assets/" + path, ann)).Status));
        Assert.Equal(HttpStatusCode.OK, (await Ask(_here, "/assets/catalog.json")).Status);
        // Cloudflare keeps what is public, and would hand it to anybody.
        using var ask = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{_outside}/assets/art/a.jpg");
        ask.Headers.Add(Gate.Address, ann);
        using var answer = await _http.SendAsync(ask);
        Assert.True(answer.Headers.CacheControl.Private && !answer.Headers.CacheControl.Public && answer.Headers.CacheControl.MaxAge > TimeSpan.FromDays(6));
    }

    [Fact]
    public async Task Everyone_sees_opens_and_ends_only_the_games_they_began()
    {
        var (anns, bobs, mine) = (Begin(As(_ann)), Begin(As(_bob)), Begin(null));
        var (ann, bob) = (_ann.Email, _bob.Email);
        async Task<List<int>> List(int port, string email) => [.. JsonDocument.Parse((await Ask(port, "/api/world/games", email)).Text).RootElement.EnumerateArray().Select(x => x.GetProperty("id").GetInt32())];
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
        // Whatever the duel's page asks for is offered, but for the assistant.
        foreach (var method in typeof(DuelHub).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Where(x => !x.IsSpecialName && x.Name is not (nameof(DuelHub.CreateMatch) or nameof(DuelHub.OnDisconnectedAsync)) && !x.Name.StartsWith("Assistant")))
            Assert.Equal((method.Name, "yes"), (method.Name, await Call(ann, method.Name, ["match-of-anns", .. new object[method.GetParameters().Length - 1]])));
        // It is over, and nobody's any more: whoever sat there can still get up.
        cards.Store.Void(cards.Store.Playing(player).AnteId);
        Assert.Equal("yes", await Call(ann, nameof(DuelHub.LeaveSeat), "match-of-anns", 0));
        Assert.Equal("There is no such match.", await Call(new Seat(annHerself), nameof(DuelHub.JoinSeat), "match-of-anns", 0));
        // The connection of somebody who may no longer play is cut off with the next thing they do.
        _accounts.Enable(Visitor.Here, _ann.Id, false);
        Assert.Equal("You can\u2019t play here any more.", await Call(ann, nameof(DuelHub.LeaveSeat), "match-of-anns", 0));
        Assert.True(ann.ConnectionAborted.IsCancellationRequested);
    }
}
