using System.Text.Json;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>
/// One guardian as the player finds them: <see cref="Stage"/> says which of the three things they say of their cheat is so, and
/// <see cref="Coming"/> which set will come out if they fall, if there is one left.
/// </summary>
public sealed record GuardianView(string Key, int Stage, string DeckName, SideView You, SideView Them, IReadOnlyList<string> House, int Coins, string Coming, bool Beaten);

/// <summary>One who was beaten: the set that came out for it, by its place in the order, and which cards there were to choose from, with the one chosen, if it has been.</summary>
public sealed record BeatenView(string Key, DateTime At, int? Set, int Coins, IReadOnlyList<string> Offer, string Chosen);

/// <summary>The latest set that is out, with three of its cards to show for it.</summary>
public sealed record NewsView(int Set, string Key, string Name, IReadOnlyList<string> Cards);

/// <summary>How far it is to the next set, once no guardian brings one: the stir made since the last, of so much; how many kinds of creature have been beaten; and what makes how much of a stir.</summary>
public sealed record GoalView(int Have, int Of, int Kinds, IReadOnlyList<StirView> Ways);

/// <summary>Something that makes a stir: kind, bounty, page, dungeon, rarity, set or tournament; how much; and how often it was done since Exodus came out (of kinds, ever).</summary>
public sealed record StirView(string What, int Worth, int Times);

public sealed record GuardiansPart(IReadOnlyList<BeatenView> Beaten, NewsView News, GoalView Goal);

/// <summary>Those who hold the passes and the keeps, and the sets, which come out for beating them, and after Exodus for what else one does.</summary>
public sealed class GuardianModule(WorldStore store, WorldGame game, Duels duels, Market market, Calendar calendar, Ledger ledger, CardPool pool, CardCatalog catalog, DeckCatalog decks) : IWorldModule
{
    /// <summary>After Exodus a set comes out for so much of a stir (<see cref="Stir"/>): for so many different kinds of creature beaten, if one does nothing else.</summary>
    public const int Kinds = 25;
    /// <summary>How many packs of the set that comes out there are for beating one of them.</summary>
    public const int Packs = 1;

    readonly Guardians _guardians = new(pool, catalog, decks, market, calendar);
    public Guardians Guardians => _guardians;

    public string Key => "guardians";

    public string Tables => """
        if object_id('WorldGuardian') is null create table WorldGuardian (
            PlayerId int not null constraint FK_WorldGuardian_Player references WorldPlayer on delete cascade, Guardian varchar(32) not null, At datetime2 not null,
            [Set] int null, Coins int not null, Offer nvarchar(1000) not null, Chosen nvarchar(256) null, constraint PK_WorldGuardian primary key (PlayerId, Guardian));
        """;

    public void Map(RouteGroupBuilder world)
    {
        world.MapGet("/players/{id:int}/guardians/{key}", (int id, string key) => Meet(id, key));
        world.MapPost("/players/{id:int}/guardians/{key}/duel", (int id, string key, GuardianDuel body) => Begin(id, key, body.Place));
        world.MapPost("/players/{id:int}/guardians/{key}/choose", (int id, string key, GuardianChoice body) => Choose(id, key, body.Card));
        // For the scales (tools/world/scales): everyone's deck as it is with so many sets out.
        world.MapGet("/guardians", (int released) => Guardians.All.Select(x => new { x.Key, x.Name, Deck = _guardians.Fitted(x, released).Deck, Guardians.At(x, released).Ahead }));
    }

    sealed record Row(string Guardian, DateTime At, int? Set, int Coins, string Offer, string Chosen)
    {
        public BeatenView View => new(Guardian, DateTime.SpecifyKind(At, DateTimeKind.Utc), Set, Coins, JsonSerializer.Deserialize<string[]>(Offer), Chosen);
    }

    static IReadOnlyList<Row> Beaten(Work w, int player) => w.Query<Row>("select Guardian, At, [Set], Coins, Offer, Chosen from WorldGuardian where PlayerId = @player order by At", new { player });

    /// <summary>What beating the next one brings, when so many are beaten already: 150 coins for the first and 400 for the last.</summary>
    public static int Coins(int beaten) => 150 + 250 * Math.Clamp(beaten, 0, 13) / 13;

    public GuardianView Meet(int player, string key)
    {
        var x = Guardians.Of(key);
        var (beaten, released) = store.Together(w => (Beaten(w, player), w.Released(player)));
        var with = Guardians.Challenge(x, released, null);
        var (you, them) = Balance.Sides(with, Links.Count(store, player));
        return new(key, Guardians.Stage(released), Guardians.At(x, released).DeckName, you, them, with.House ?? [], Coins(beaten.Count), released + 1 < calendar.Sets.Count ? calendar.Sets[released + 1].Name : null, beaten.Any(b => b.Guardian == key));
    }

    public DuelView Begin(int player, string key, string place)
    {
        var x = Guardians.Of(key);
        var (beaten, released) = store.Together(w => (Beaten(w, player), w.Released(player)));
        if (beaten.Any(b => b.Guardian == key))
            throw new RefusedException($"{x.Name} was beaten fair and square, and doesn\u2019t care to go through it again.");
        return duels.Begin(player, Guardians.Challenge(x, released, place), _guardians.Fitted(x, released));
    }

    /// <summary>They fall with the duel itself: a guardian who is beaten and brings nothing would hold up all the sets after.</summary>
    public void With(Work w, Deed deed)
    {
        if (deed.Kind == "duel" && deed.Get<bool?>("won") == true && Guardians.Named(deed.Subject) is { } guardian)
            Fall(w, deed.Player, guardian, deed.Get<string>("place"));
    }

    public void On(Deed deed)
    {
        if (deed.Kind == "duel" && deed.Get<bool?>("won") == true && Guardians.Named(deed.Subject) is null)
            Further(deed.Player);
        else if (deed.Kind is "prize" or "bounty" or "dungeon" || deed.Kind == "draft" && deed.Get<int?>("place") == 1)
            Further(deed.Player);
    }

    /// <summary>One of them is beaten, once and for all: the next set comes out, there are coins, and three cards of their deck to choose from.</summary>
    void Fall(Work w, int player, Guardian x, string place)
    {
        var beaten = Beaten(w, player);
        if (beaten.Any(b => b.Guardian == x.Key))
            return;
        var (released, coins) = (w.Released(player), Coins(beaten.Count));
        var offer = Offer(Random.Shared, _guardians.Fitted(x, released).Deck);
        var set = w.Release(player);
        w.Execute("insert WorldGuardian (PlayerId, Guardian, At, [Set], Coins, Offer) values (@player, @key, sysutcdatetime(), @set, @coins, @offer)", new { player, key = x.Key, set = set?.Index, coins, offer = JsonSerializer.Serialize(offer) });
        // The first of the new set off the press.
        if (set is not null)
            DraftStore.AddPacks(w, player, set.Code, Packs, "guardian");
        w.Coins(player, coins);
        w.Note(player, "guardian", null, null, 0, coins);
        w.Deed(player, "guardian", x.Key, 1, new { foe = x.Name, place, home = PassesGuardians.All.Contains(x) ? "pass" : "keep", set = set?.Index, coins });
    }

    /// <summary>Three different cards of a deck: one from the better half of it, and two others. Those beyond price are among them as seldom as they are in a shop.</summary>
    public IReadOnlyList<string> Offer(Random chance, IReadOnlyList<DeckEntry> deck)
    {
        var cards = deck.Select(x => market.Of(x.Name)).Where(x => x is { Price: > 0 } && !Starters.IsFree(x.Name)).OrderByDescending(x => x.Price).ToList();
        var usual = cards.Where(x => x.Price < Market.Precious || chance.Next(Market.Seldom) == 0).ToList();
        if (usual.Count < 3)
            usual = cards;
        var best = usual[chance.Next(Math.Max(1, usual.Count / 2))];
        return [best.Name, .. usual.Where(x => x != best).OrderBy(_ => chance.Next()).Take(2).Select(x => x.Name)];
    }

    public PlayerView Choose(int player, string key, string card)
    {
        var x = Guardians.Of(key);
        store.Together(w =>
        {
            var row = Beaten(w, player).FirstOrDefault(b => b.Guardian == key)?.View ?? throw new RefusedException($"{x.Name} isn\u2019t beaten yet.");
            if (row.Chosen is not null)
                throw new RefusedException($"You chose {row.Chosen} already.");
            if (!row.Offer.Contains(card))
                throw new RefusedException("That one isn\u2019t on offer.");
            if (w.Execute("update WorldGuardian set Chosen = @card where PlayerId = @player and Guardian = @key and Chosen is null", new { player, key, card }) == 1)
                w.Gain(player, new NewCopy(card, "won", x.Name));
            return true;
        });
        return game.Now(player);
    }

    /// <summary>How many different kinds of creature the player has beaten. Only what roams the land is a kind.</summary>
    int Beasts(int player) => ledger.Duels(player).Count(x => x.Won > 0 && Rivals.Of(x.Creature) is not null);

    /// <summary>
    /// What makes a stir, and so brings the next set nearer, whichever way one likes best to play: a kind of creature beaten for the first time,
    /// and since Exodus came out a bounty brought in, a page of the album filled (a second time round too), a dungeon or a castle cleared,
    /// all of a set's commons, uncommons or rares, a whole set, and a tournament won, which is as good as a set by itself.
    /// </summary>
    IReadOnlyList<StirView> Stir(Work w, int player, int kinds)
    {
        var since = w.Query<(string What, int Times)>($"""
            select What, count(*) from (
                select case Kind when 'bounty' then 'bounty' when 'dungeon' then 'dungeon' when 'draft' then 'tournament' else case
                    when Subject like 'set/%' or Subject like '%/all' then 'set' when Subject like 'commons/%' or Subject like 'uncommons/%' or Subject like 'rares/%' then 'rarity'
                    when Subject like 'clean/%' then null else 'page' end end What
                from WorldDeed where PlayerId = @player and (Kind in ('bounty', 'dungeon', 'prize') or Kind = 'draft' and json_value(Detail, '$.place') = '1')
                    and DeedId > (select isnull(min(DeedId), 0) from WorldDeed where PlayerId = @player and Kind = 'release' and json_value(Detail, '$.set') = '{Guardians.Exodus}')) x
            where What is not null group by What
            """, new { player }).ToDictionary(x => x.What, x => x.Times);
        StirView Of(string what, int worth) => new(what, worth, since.GetValueOrDefault(what));
        return [new("kind", 1, kinds), Of("bounty", 1), Of("page", 2), Of("dungeon", 5), Of("rarity", 8), Of("set", Kinds), Of("tournament", Kinds)];
    }

    /// <summary>All the stir there was, less what the sets that came out for it have used up.</summary>
    static int Left(Work w, int player, IEnumerable<StirView> stir) => stir.Sum(x => x.Worth * x.Times) - Kinds * w.Scalar<int>("select count(*) from WorldDeed where PlayerId = @player and Kind = 'goal'", new { player });

    /// <summary>From Exodus on there is a set for every so much of a stir. One comes out at a time, so that each has its day.</summary>
    void Further(int player)
    {
        if (store.Released(player) < Guardians.Exodus)
            return;
        var kinds = Beasts(player);
        store.Together(w =>
        {
            if (Left(w, player, Stir(w, player, kinds)) >= Kinds && w.Release(player) is { } set)
                w.Deed(player, "goal", set.Key, 1, new { kinds });
            return true;
        });
    }

    GoalView Goal(int player)
    {
        var kinds = Beasts(player);
        return store.Together(w => Stir(w, player, kinds) is var stir ? new GoalView(Math.Clamp(Left(w, player, stir), 0, Kinds), Kinds, kinds, stir) : null);
    }

    public object View(int player)
    {
        var (beaten, released) = store.Together(w => (Beaten(w, player), w.Released(player)));
        return new GuardiansPart([.. beaten.Select(x => x.View)], News(player, released), released >= Guardians.Exodus && released + 1 < calendar.Sets.Count ? Goal(player) : null);
    }

    /// <summary>A set, and three of the dozen most sought after of the cards that were new in it: the same ones for as long as the game lasts.</summary>
    NewsView News(int player, int released)
    {
        var set = calendar.Sets[Math.Clamp(released, 0, calendar.Sets.Count - 1)];
        var chance = new Random(player * 31 + set.Index);
        var cards = set.Cards.SelectMany(x => x).Where(x => calendar.FirstSet(x) == set).Select(market.Of).Where(x => x is { Price: > 0, Joke: false }).OrderByDescending(x => x.Price).ThenBy(x => x.Name, StringComparer.Ordinal).Take(12).OrderBy(_ => chance.Next()).Take(3);
        return new(set.Index, set.Key, set.Name, [.. cards.Select(x => x.Name)]);
    }
}

public sealed record GuardianDuel(string Place = null);
public sealed record GuardianChoice(string Card);
