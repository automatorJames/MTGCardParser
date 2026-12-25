using System.Text.Json;

namespace MTGWorld.Server;

/// <summary>What a robber has got hold of: coins or a card. <see cref="Id"/> is what to ask for it back by.</summary>
public sealed record Loot(int Id, int Coins, string Card);

/// <summary>A card that was carried off for good: a pawnshop has it, for a third of what it is worth.</summary>
public sealed record Pawned(int Id, string Name, string Set, bool Foil, int Wear, string Grade, int Worth, int Price, string By);

public sealed record RobBody(string Robber, string Takes);
public sealed record SpoilsBody(string Robber, int Night);
public sealed record NightFindBody(string Kind, int Night);
public sealed record RobView(Loot Loot, PlayerView Player);
/// <summary>What was come by: coins, a card or none, and whether that card was the player's own once.</summary>
public sealed record NightView(int Coins, string Card, bool Again, PlayerView Player);
public sealed record PaidView(int Coins, PlayerView Player);

/// <summary>
/// The night's part of the server: what robbers take, what comes back, what they had on them, and what a bed costs. Robbers take coins
/// or one card, and never one the carried deck is played with, one left at an inn, or a dear one. The page tells when a robber was
/// caught or got away; what was in its hands is only known here, and nothing is lost without a word of it in the ledger (robbed, rescued,
/// robber, nightfind, slept).
/// </summary>
public sealed class NightModule(WorldStore store, WorldGame game, Market market) : IWorldModule
{
    /// <summary>What a bed costs (BED in the client's robbers/inn.ts), and what one is lighter by after being carried there.</summary>
    public const int Bed = 8, Nursing = 10;
    /// <summary>A card worth more than this no robber takes: nobody would believe them.</summary>
    public const int Dearest = 150;
    /// <summary>How often in a night there is anything to be had of each kind, however long it is.</summary>
    static readonly Dictionary<string, int> Most = new() { ["robber"] = 14, ["star"] = 5, ["odd"] = 6, ["flower"] = 14 };
    /// <summary>The robbers, and how many blows each takes (robbers/cast.ts): the harder, the more it has on it.</summary>
    static readonly Dictionary<string, int> Robbers = new() { ["underwoods"] = 3, ["hush"] = 3, ["dennis"] = 4, ["fingers"] = 5, ["lapel"] = 2, ["dimity"] = 6, ["otherMoon"] = 4, ["crumpet"] = 3, ["overdue"] = 4, ["wick"] = 1 };

    readonly Random _chance = Random.Shared;

    public string Key => "night";

    /// <summary>State: 0 is still in the robber's hands, 1 came back, 2 is gone for good, 3 was got back later.</summary>
    public string Tables => """
        if object_id('WorldTaken') is null create table WorldTaken (
            TakenId int identity not null constraint UX_WorldTaken unique, PlayerId int not null constraint FK_WorldTaken_Player references WorldPlayer on delete cascade,
            Robber varchar(32) not null, Coins int not null, Name nvarchar(256) null, Copy nvarchar(max) null, State tinyint not null, At datetime2 not null,
            constraint PK_WorldTaken primary key (PlayerId, TakenId));
        if object_id('WorldNight') is null create table WorldNight (
            PlayerId int not null constraint FK_WorldNight_Player references WorldPlayer on delete cascade, Night int not null, Kind varchar(16) not null, Count int not null,
            constraint PK_WorldNight primary key (PlayerId, Night, Kind));
        """;

    sealed record Taken(int TakenId, string Robber, int Coins, string Copy)
    {
        public Copy Card => Copy is null ? null : JsonSerializer.Deserialize<Copy>(Copy, WorldStore.Json);
    }
    const string Rows = "select TakenId, Robber, Coins, Copy from WorldTaken with (updlock) where PlayerId = @player";

    public void Map(RouteGroupBuilder world)
    {
        var night = world.MapGroup("/players/{id:int}/night");
        night.MapPost("/open", (int id) => Open(id));
        night.MapPost("/rob", (int id, RobBody body) => Rob(id, body.Robber, body.Takes));
        night.MapPost("/taken/{taken:int}/back", (int id, int taken) => new { Player = Back(id, taken) });
        night.MapPost("/taken/{taken:int}/gone", (int id, int taken) => new { Player = Gone(id, taken) });
        night.MapPost("/spoils", (int id, SpoilsBody body) => Spoils(id, body.Robber, body.Night));
        night.MapPost("/find", (int id, NightFindBody body) => Find(id, body.Kind, body.Night));
        night.MapPost("/bed", (int id) => Sleep(id));
        night.MapPost("/faint", (int id) => Faint(id));
        night.MapGet("/pawned", (int id) => AllPawned(id));
        night.MapPost("/pawned/{taken:int}/buy", (int id, int taken) => new { Player = Redeem(id, taken) });
    }

    public object View(int player) => new { bed = Bed, pawned = store.Together(w => w.Scalar<int>("select count(*) from WorldTaken where PlayerId = @player and State = 2 and Name is not null", new { player })) };

    /// <summary>A game is gone on with: whatever was in a robber's hands when it was left is back in the player's, as the robber is nowhere to be found.</summary>
    public PaidView Open(int player)
    {
        store.Together(w =>
        {
            foreach (var x in w.Query<Taken>(Rows + " and State = 0", new { player }))
                Return(w, player, x, 1);
        });
        return new(0, game.Now(player));
    }

    /// <summary>A robber's blow has told: takes coins, or one card there is no need of in the deck. Null if there is nothing to take.</summary>
    public RobView Rob(int player, string robber, string takes)
    {
        var name = Known(robber);
        // With no deck to go by, every card might be of the deck.
        var deck = takes == "coins" ? null : game.Carried(player, ragged: true);
        var kept = deck?.Copies.Concat(deck.Side).Select(x => x.Id).ToHashSet();
        var loot = store.Together(w =>
        {
            var spare = kept is null ? [] : w.Copies(player).Where(x => !x.Stored && !kept.Contains(x.Id) && !Starters.IsFree(x.Name) && market.Worth(x) <= Dearest).ToList();
            var purse = w.Scalar<int>("select Coins from WorldPlayer with (updlock) where PlayerId = @player", new { player });
            if (spare.Count > 0 && (takes == "card" || purse == 0 || _chance.Next(100) < 45))
            {
                var copy = w.Take(player, spare[_chance.Next(spare.Count)].Id, "stolen");
                return new Loot(Write(w, player, name, 0, copy), 0, copy.Name);
            }
            var coins = Math.Min(purse, Math.Clamp((int)Math.Round(purse * (0.05 + _chance.NextDouble() * 0.05)), 3, 30));
            if (coins == 0)
                return null;
            w.Coins(player, -coins);
            w.Note(player, "stolen", null, null, 0, -coins);
            return new Loot(Write(w, player, name, coins, null), coins, null);
        });
        return new(loot, game.Now(player));
    }

    static int Write(Work w, int player, string robber, int coins, Copy copy) => w.Scalar<int>(
        "insert WorldTaken (PlayerId, Robber, Coins, Name, Copy, State, At) output inserted.TakenId values (@player, @robber, @coins, @Name, @json, 0, sysutcdatetime())",
        new { player, robber, coins, copy?.Name, json = copy is null ? null : JsonSerializer.Serialize(copy, WorldStore.Json) });

    /// <summary>The robber was caught: what it had goes back, and a card is the very same one, with its wear, its sleeve and its story.</summary>
    public PlayerView Back(int player, int taken)
    {
        store.Together(w =>
        {
            if (w.Query<Taken>(Rows + " and TakenId = @taken and State = 0", new { player, taken }) is [var x])
            {
                Return(w, player, x, 1);
                w.Deed(player, "rescued", x.Card?.Name, 1, new { robber = x.Robber, coins = x.Coins });
            }
        });
        return game.Now(player);
    }

    static void Return(Work w, int player, Taken x, int state)
    {
        w.Execute("update WorldTaken set State = @state where TakenId = @TakenId", new { state, x.TakenId });
        if (x.Coins > 0)
        {
            w.Coins(player, x.Coins);
            w.Note(player, "rescued", null, null, 0, x.Coins);
        }
        if (x.Card is not { } card)
            return;
        w.Execute("""
            set identity_insert WorldCopy on;
            insert WorldCopy (CopyId, PlayerId, Name, [Set], Foil, Fake, Wear, Stored, Sleeve, SleeveLeft, Got, How, [From], Played, Won)
            values (@Id, @player, @Name, @Set, @Foil, @Fake, @Wear, @Stored, @Sleeve, @SleeveLeft, @Got, @How, @From, @Played, @Won);
            set identity_insert WorldCopy off;
            """, new { player, card.Id, card.Name, card.Set, card.Foil, card.Fake, card.Wear, card.Stored, card.Sleeve, card.SleeveLeft, card.Got, card.How, card.From, card.Played, card.Won });
        w.Note(player, "rescued", null, card.Name, 1, 0);
    }

    /// <summary>The robber got away. A card is not gone from the world: a pawnshop has it, or some other robber does.</summary>
    public PlayerView Gone(int player, int taken)
    {
        store.Together(w =>
        {
            if (w.Query<Taken>(Rows + " and TakenId = @taken and State = 0", new { player, taken }) is [var x])
            {
                w.Execute("update WorldTaken set State = 2 where TakenId = @taken", new { taken });
                w.Deed(player, "robbed", x.Card?.Name, 1, new { robber = x.Robber, coins = x.Coins });
            }
        });
        return game.Now(player);
    }

    /// <summary>Counts one more of a kind for a night, or says that there have been enough.</summary>
    static bool Another(Work w, int player, int night, string kind)
    {
        var count = w.Scalar<int?>("select Count from WorldNight with (updlock, holdlock) where PlayerId = @player and Night = @night and Kind = @kind", new { player, night, kind });
        if (count >= Most[kind])
            return false;
        w.Execute(count is null ? "insert WorldNight (PlayerId, Night, Kind, Count) values (@player, @night, @kind, 1)" : "update WorldNight set Count += 1 where PlayerId = @player and Night = @night and Kind = @kind", new { player, night, kind });
        return true;
    }

    /// <summary>A robber is beaten: coins, often a card, and if there is one of the player's own still missing, likely that.</summary>
    public NightView Spoils(int player, string robber, int night)
    {
        var (name, hearts) = (Known(robber), Robbers[robber]);
        return Give(player, night, "robber", w =>
        {
            w.Deed(player, "robber", name);
            var coins = _chance.Next(3 + hearts * 2, 6 + hearts * 5);
            return (coins, _chance.Next(100) < 30 + hearts * 6 ? Rarity(50, 34, 14) : -1);
        }, name, true);
    }

    /// <summary>Something was found that is only there at night: a fallen star has a card in it, and is worth going out of one's way for.</summary>
    public NightView Find(int player, string kind, int night)
    {
        if (kind is not ("star" or "odd" or "flower"))
            throw new RefusedException("There is no such thing to be found.");
        return Give(player, night, kind, w =>
        {
            w.Deed(player, "nightfind", kind);
            return kind switch { "star" => (_chance.Next(8, 21), Rarity(22, 46, 29)), "odd" => (_chance.Next(4, 13), _chance.Next(100) < 20 ? Rarity(60, 30, 10) : -1), _ => (_chance.Next(1, 4), -1) };
        }, kind == "star" ? "a fallen star" : "the dark", false);
    }

    int Rarity(int common, int uncommon, int rare) => _chance.Next(100) is var x && x < common ? 0 : x < common + uncommon ? 1 : x < common + uncommon + rare ? 2 : 3;

    NightView Give(int player, int night, string kind, Func<Work, (int Coins, int Rarity)> what, string from, bool own)
    {
        var (coins, card, again) = store.Together<(int, string, bool)>(w =>
        {
            if (!Another(w, player, night, kind))
                return (0, null, false);
            var (coins, rarity) = what(w);
            w.Coins(player, coins);
            w.Note(player, kind, null, null, 0, coins);
            if (own && _chance.Next(100) < 60 && w.Query<Taken>(Rows.Replace("select", "select top 1") + " and State = 2 and Name is not null order by TakenId", new { player }) is [var lost])
            {
                Return(w, player, lost with { Coins = 0 }, 3);
                w.Deed(player, "rescued", lost.Card.Name, 1, new { robber = lost.Robber, coins = 0 });
                return (coins, lost.Card.Name, true);
            }
            var released = w.Released(player);
            if (rarity < 0 || market.Draw(_chance, rarity, released) is not { } drawn)
                return (coins, null, false);
            w.Gain(player, new NewCopy(drawn.Name, "found", from, store.Printings.Any(_chance, drawn.Name, released), Condition.IsFoil(_chance), Condition.Worn(_chance, "found")), null, 0);
            return (coins, drawn.Name, false);
        });
        return new(coins, card, again, game.Now(player));
    }

    /// <summary>A night at an inn, or without the coins for it, in the stable. Returns what it cost.</summary>
    public PaidView Sleep(int player)
    {
        var paid = store.Together(w =>
        {
            var purse = w.Scalar<int>("select Coins from WorldPlayer with (updlock) where PlayerId = @player", new { player });
            var cost = purse >= Bed ? Bed : 0;
            Pay(w, player, "slept", cost);
            return cost;
        });
        return new(paid, game.Now(player));
    }

    /// <summary>Out of hearts, the player is carried to the inn, which sends a bill: a few coins, or as many as there are.</summary>
    public PaidView Faint(int player)
    {
        var paid = store.Together(w =>
        {
            var cost = Math.Min(Nursing, w.Scalar<int>("select Coins from WorldPlayer with (updlock) where PlayerId = @player", new { player }));
            Pay(w, player, "fainted", cost);
            return cost;
        });
        return new(paid, game.Now(player));
    }

    static void Pay(Work w, int player, string kind, int cost)
    {
        if (cost > 0)
        {
            w.Coins(player, -cost);
            w.Note(player, kind, null, null, 0, -cost);
        }
        w.Deed(player, kind, null, 1, new { coins = cost });
    }

    int Price(Copy x) => Math.Max(2, (market.Worth(x) + 2) / 3);

    /// <summary>What a pawnshop has of the player's own, the latest first: they ask no questions, and neither should one.</summary>
    public IReadOnlyList<Pawned> AllPawned(int player) =>
        [.. store.Together(w => w.Query<Taken>(Rows + " and State = 2 and Name is not null order by TakenId desc", new { player })).Select(x => (x, Card: x.Card))
            .Select(x => new Pawned(x.x.TakenId, x.Card.Name, x.Card.Set, x.Card.Foil, x.Card.Wear, Condition.Of(x.Card.Wear).Name, market.Worth(x.Card), Price(x.Card), x.x.Robber))];

    /// <summary>Buys one's own card back.</summary>
    public PlayerView Redeem(int player, int taken)
    {
        store.Together(w =>
        {
            if (w.Query<Taken>(Rows + " and TakenId = @taken and State = 2 and Name is not null", new { player, taken }) is not [var x])
                throw new RefusedException("Somebody has bought it already.");
            var price = Price(x.Card);
            w.Coins(player, -price);
            Return(w, player, x with { Coins = 0 }, 3);
            w.Deed(player, "bought", x.Card.Name, 1, new { coins = price, pawned = true });
        });
        return game.Now(player);
    }

    static string Known(string robber) => robber is not null && Robbers.ContainsKey(robber) ? robber : throw new RefusedException("Nobody of that name goes robbing.");
}
