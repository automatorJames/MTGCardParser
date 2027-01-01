using System.Text.Json;
using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

/// <summary>A card of the player's that somebody else has now, as it was when it was theirs.</summary>
public sealed record AwayCard(int Id, string Name, string Set, bool Foil, string Flaw, int Wear, string Grade, int Worth);

/// <summary>One that got away: a creature that has won cards off the player and roams on with them. <see cref="Foe"/> is what it was called, in the middle of a sentence.</summary>
public sealed record AwayView(int Id, string Creature, string Foe, int Strength, bool Shiny, IReadOnlyList<AwayCard> Cards);

/// <summary>A torn map that hasn't been dug up: a scrap of the painting of the card that lies there.</summary>
public sealed record ScrapView(int Id, string Card);

/// <summary>Double or nothing: the creature just beaten puts up another card against the one it lost, for the first, second or third time.</summary>
public sealed record DareView(int Id, string Creature, string Foe, int Strength, string Card, int Copy, string Theirs, int Round);

/// <summary>A cat the player has met: which, by the page's own key, its name and coat, where it lives, and how often it has been petted.</summary>
public sealed record CatView(string Key, string Name, int Coat, string Place, int Times, DateTime Met);

/// <summary>The module's part of what the player has. <see cref="Shiny"/> is the number of the shiny creature that is about, if one is, and <see cref="Stones"/> are the rings that have given what they had.</summary>
public sealed record WildView(int? Shiny, IReadOnlyList<AwayView> Away, IReadOnlyList<ScrapView> Scraps, DareView Dare, IReadOnlyList<CatView> Cats, IReadOnlyList<int> Stones, int NextCat);

/// <summary>What was dug up, given by the stones, or brought by a cat: a card, or only coins.</summary>
public sealed record WonderView(string Card, int Coins, int? Copy, PlayerView Player);

public sealed record Petting(string Key, string Name, int Coat, string Place);

/// <summary>
/// Surprises on the road: shiny creatures, the ones that got away with a card, torn maps, stones that sing, double or nothing, and
/// cats. The page says where in the world each is; whether there is one, and what is won, is settled here.
/// </summary>
public sealed class WildModule(WorldStore store, WorldGame game, Market market, CardPool pool, Strays strays) : IWorldModule
{
    public string Key => "wild";

    /// <summary>By what each is met (<see cref="Meet"/>), with its number after it.</summary>
    public const string Shiny = "shiny/", Away = "away/", Dare = "dare/";

    /// <summary>How many duels on the road there are before a shiny creature turns up: for the first of them, and from then on.</summary>
    public static readonly (int Least, int Most) FirstShiny = (4, 9), NextShiny = (18, 36);
    /// <summary>The same for a torn map, in duels won and cards found; and how many one can have at once.</summary>
    public static readonly (int Least, int Most) FirstMap = (3, 5), NextMap = (7, 13);
    public const int MostMaps = 3;
    /// <summary>How many are at large with the player's cards at the most: past that the one that has had them longest passes them on to the next.</summary>
    public const int MostAway = 5;
    /// <summary>How likely one that is beaten asks for double or nothing, and one that has lost that to ask once more, up to so many times.</summary>
    public const double Dares = 0.18, Again = 0.6;
    public const int Rounds = 3;
    /// <summary>With how many cats met one of them has something for the player.</summary>
    public static readonly int[] Gifts = [2, 5, 9, 14, 20, 27, 35, 44];

    public string Tables => """
        if object_id('WorldWild') is null create table WorldWild (
            PlayerId int not null constraint PK_WorldWild primary key constraint FK_WorldWild_Player references WorldPlayer on delete cascade,
            Shiny int not null, IsOut bit not null, ShinyDue int not null, MapDue int not null);
        if object_id('WorldAway') is null create table WorldAway (
            AwayId int identity not null constraint PK_WorldAway primary key, PlayerId int not null constraint FK_WorldAway_Player references WorldPlayer on delete cascade,
            Creature nvarchar(256) not null, Foe nvarchar(100) not null, Strength int not null, Shiny bit not null, Cards nvarchar(max) not null, At datetime2 not null, index IX_WorldAway (PlayerId));
        if object_id('WorldScrap') is null create table WorldScrap (
            ScrapId int identity not null constraint PK_WorldScrap primary key, PlayerId int not null constraint FK_WorldScrap_Player references WorldPlayer on delete cascade,
            Card nvarchar(256) not null, [Set] varchar(16) not null, Wear int not null, Coins int not null, At datetime2 not null, Dug datetime2 null, index IX_WorldScrap (PlayerId));
        if object_id('WorldDare') is null create table WorldDare (
            DareId int identity not null constraint PK_WorldDare primary key, PlayerId int not null constraint FK_WorldDare_Player references WorldPlayer on delete cascade,
            Creature nvarchar(256) not null, Foe nvarchar(100) not null, Strength int not null, Card nvarchar(256) not null, CopyId int not null, Theirs nvarchar(256) not null, Round int not null, At datetime2 not null,
            constraint UX_WorldDare unique (PlayerId));
        if object_id('WorldCat') is null create table WorldCat (
            PlayerId int not null constraint FK_WorldCat_Player references WorldPlayer on delete cascade, Cat varchar(64) not null, Name nvarchar(60) not null, Coat int not null, Place nvarchar(100) not null,
            Times int not null, Met datetime2 not null, constraint PK_WorldCat primary key (PlayerId, Cat));
        """;

    public void Map(RouteGroupBuilder world)
    {
        var mine = world.MapGroup("/players/{id:int}/wild");
        mine.MapPost("/dig/{scrap:int}", (int id, int scrap) => Dig(id, scrap));
        mine.MapPost("/stones/{ring:int}", (int id, int ring) => Sung(id, ring, Random.Shared));
        mine.MapPost("/pet", (int id, Petting body) => Pet(id, body, Random.Shared));
        mine.MapPost("/dare/{dare:int}/no", (int id, int dare) => Decline(id, dare));
    }

    sealed record Row(int Shiny, bool IsOut, int ShinyDue, int MapDue);
    sealed record AwayRow(int AwayId, string Creature, string Foe, int Strength, bool Shiny, string Cards)
    {
        public List<Copy> Copies => JsonSerializer.Deserialize<List<Copy>>(Cards, WorldStore.Json);
    }

    static int Within(Random chance, (int Least, int Most) x) => chance.Next(x.Least, x.Most + 1);

    /// <summary>How long it is until the next surprise, which is settled when it is first asked.</summary>
    static Row Of(Work w, int player)
    {
        const string Sql = "select Shiny, IsOut, ShinyDue, MapDue from WorldWild with (updlock, holdlock) where PlayerId = @player";
        if (w.Single<Row>(Sql, new { player }) is { } row)
            return row;
        w.Execute("insert WorldWild (PlayerId, Shiny, IsOut, ShinyDue, MapDue) values (@player, 0, 0, @shiny, @map)", new { player, shiny = Within(Random.Shared, FirstShiny), map = Within(Random.Shared, FirstMap) });
        return w.Single<Row>(Sql, new { player });
    }

    static IReadOnlyList<AwayRow> AtLarge(Work w, int player) =>
        w.Query<AwayRow>("select AwayId, Creature, Foe, Strength, Shiny, Cards from WorldAway where PlayerId = @player order by AwayId", new { player });

    const string DareColumns = "select DareId Id, Creature, Foe, Strength, Card, CopyId Copy, Theirs, Round from WorldDare where PlayerId = @player";

    public object View(int player) => store.Together(w =>
    {
        var row = w.Single<Row>("select Shiny, IsOut, ShinyDue, MapDue from WorldWild where PlayerId = @player", new { player });
        var away = AtLarge(w, player).Select(x => new AwayView(x.AwayId, x.Creature, x.Foe, x.Strength, x.Shiny,
            [.. x.Copies.Select(c => new AwayCard(c.Id, c.Name, c.Set, c.Foil, c.Fake ? c.Flaw : null, c.Wear, Condition.Of(c.Wear).Name, market.Seems(c)))])).ToList();
        var scraps = w.Query<ScrapView>("select ScrapId Id, Card from WorldScrap where PlayerId = @player and Dug is null order by ScrapId", new { player });
        // It has to be there still to be staked.
        var dare = w.Single<DareView>(DareColumns + " and exists (select 1 from WorldCopy c where c.PlayerId = @player and c.CopyId = WorldDare.CopyId)", new { player });
        var cats = w.Query<CatView>("select Cat [Key], Name, Coat, Place, Times, Met from WorldCat where PlayerId = @player order by Met", new { player });
        var stones = w.Query<string>("select Place from WorldFound where PlayerId = @player and Place like 'stones/%'", new { player }).Select(x => int.Parse(x["stones/".Length..])).ToList();
        return new WildView(row is { IsOut: true } ? row.Shiny : null, away, scraps, dare, cats, stones, Gifts.FirstOrDefault(x => x > cats.Count));
    });

    // Whom one meets

    static int? Number(string key, string of) => key?.StartsWith(of) == true && int.TryParse(key[of.Length..], out var n) ? n : null;

    /// <summary>
    /// A shiny creature stakes its own card, as fresh as it was printed, and a foil if there are any. One that got away has the player's card to stake. And who
    /// asks for double or nothing plays for another card against the one just won.
    /// </summary>
    public Challenge Meet(int player, Challenge with)
    {
        if (Number(with.Place, Shiny) is { } shiny)
        {
            if (store.Together(w => Of(w, player)) is not { IsOut: true } row || row.Shiny != shiny || Rivals.Of(with.Rival) is not { } rival || store.Printings.SetOf(rival.Name) is { } set && set.Index > store.Released(player))
                throw new RefusedException("The shiny creature has gone.");
            // One in three has what the player wishes for.
            var wish = WishModule.Leans(market, store.Together(w => WishModule.Of(w, player)), player * 31 + shiny);
            return new Challenge(rival.Name, $"Shiny {rival.Name}", with.Strength, with.Life, Place: with.Place, Key: with.Place) { Stake = wish?.Name ?? Own(rival), StakeSet = wish?.Set };
        }
        if (Number(with.Place, Away) is { } id)
        {
            var x = store.Together(w => AtLarge(w, player)).FirstOrDefault(x => x.AwayId == id) ?? throw new RefusedException("That creature has no card of yours anymore.");
            return new Challenge(x.Creature, with.Foe, x.Strength, with.Life, Place: with.Place, Key: with.Place) { Stake = x.Copies[0].Name, StakeSet = x.Copies[0].Set };
        }
        if (Number(with.Place, Dare) is { } asked)
        {
            var (dare, copy) = store.Together(w => w.Single<DareView>(DareColumns + " and DareId = @asked", new { player, asked }) is { } d ? (d, w.Copies(player, d.Card, hold: false).FirstOrDefault(c => c.Id == d.Copy)) : default);
            if (copy is null)
                throw new RefusedException("That offer is over. The creature has gone home.");
            return new Challenge(dare.Creature, dare.Foe, dare.Strength, with.Life, Place: with.Place, Key: with.Place) { Stake = dare.Theirs, Risk = copy };
        }
        return null;
    }

    /// <summary>A creature's own card, which every one of them has in its deck; or if it is a basic land's neighbor in name only, the dearest there.</summary>
    string Own(Rival x) => x.Deck.FirstOrDefault(c => x.IsOwn(c.Name)) is { } own ? own.Name : x.Deck.Where(c => !Starters.IsFree(c.Name)).MaxBy(c => market.Of(c.Name)?.Price ?? 0).Name;



    // What comes of what one does

    public void With(Work w, Deed deed)
    {
        if (deed.Kind == "lost")
            GoesOff(w, deed);
        else if (deed.Kind == "duel")
            Dueled(w, deed, Random.Shared);
        else if (deed.Kind == "found")
            Nearer(w, deed.Player, 0, 1, Random.Shared);
    }

    static bool OnTheRoad(Deed deed) => deed.Get<string>("kind") is null or Balance.Road;

    /// <summary>Whoever won a card off the player on the road has it from then on, and roams about with it.</summary>
    static void GoesOff(Work w, Deed deed)
    {
        var (player, key, copy) = (deed.Player, deed.Get<string>("key"), deed.Get<Copy>("copy"));
        if (!OnTheRoad(deed))
            return;
        var all = AtLarge(w, player);
        if (Number(key, Away) is { } id && all.FirstOrDefault(x => x.AwayId == id) is { } same)
        {
            Keeps(w, id, [.. same.Copies, copy]);
            return;
        }
        // Somebody else's business: a bounty's, or a dungeon's.
        if (key is not null && Number(key, Shiny) is null && Number(key, Dare) is null)
            return;
        w.Execute("insert WorldAway (PlayerId, Creature, Foe, Strength, Shiny, Cards, At) values (@player, @creature, @foe, @strength, @shiny, @cards, sysutcdatetime())",
            new { player, creature = deed.Get<string>("creature"), foe = deed.Get<string>("foe"), strength = Math.Clamp(deed.Get<int>("strength"), 1, 5), shiny = Number(key, Shiny) is not null, cards = JsonSerializer.Serialize<List<Copy>>([copy], WorldStore.Json) });
        // They trade among themselves, so that nothing is ever lost, nor the map full of them.
        var old = all.Where(x => !x.Shiny).ToList();
        if (all.Count < MostAway || old.Count < 2)
            return;
        Keeps(w, old[1].AwayId, [.. old[1].Copies, .. old[0].Copies]);
        w.Execute("delete WorldAway where AwayId = @AwayId", old[0]);
    }

    static void Keeps(Work w, int id, List<Copy> copies) =>
        w.Execute("update WorldAway set Cards = @cards where AwayId = @id", new { id, cards = JsonSerializer.Serialize(copies, WorldStore.Json) });

    void Dueled(Work w, Deed deed, Random chance)
    {
        var (player, key, won, card) = (deed.Player, deed.Get<string>("key"), deed.Get<bool?>("won"), deed.Get<string>("card"));
        // Whatever was offered before this is off the table.
        var dare = w.Single<DareView>(DareColumns, new { player });
        if (dare is not null && !(won is null && Number(key, Dare) == dare.Id))
            w.Execute("delete WorldDare where PlayerId = @player", new { player });
        if (Number(key, Shiny) is not null && won is not null)
        {
            w.Execute("update WorldWild set IsOut = 0 where PlayerId = @player", new { player });
            if (won == true)
                Fresh(w, player, card);
        }
        else if (Number(key, Away) is { } id && won == true && AtLarge(w, player).FirstOrDefault(x => x.AwayId == id) is { } x)
        {
            Back(w, player, x, chance);
        }
        if (!OnTheRoad(deed))
            return;
        Nearer(w, player, 1, won == true ? 1 : 0, chance);
        if (won != true || card is null || !(key is null || Number(key, Dare) is not null))
            return;
        var round = Number(key, Dare) is not null ? (dare?.Round ?? Rounds) + 1 : 1;
        if (round <= Rounds && chance.NextDouble() < (round == 1 ? Dares : Again))
            Offer(w, player, deed, card, round, chance);
    }

    /// <summary>The copy of a card that was won just now, or null.</summary>
    static int? Won(Work w, int player, string card) => w.Scalar<int?>("select max(CopyId) from WorldCopy where PlayerId = @player and Name = @card", new { player, card });

    static void Fresh(Work w, int player, string card)
    {
        if (Won(w, player, card) is { } copy)
            w.Execute("update WorldCopy set Foil = @foil, Wear = 0 where CopyId = @copy", new { copy, foil = Condition.Foils });
    }

    /// <summary>The player has beaten the one that got away: every card it had of theirs is theirs again, with all it has been through. A shiny one's own card comes on top.</summary>
    void Back(Work w, int player, AwayRow x, Random chance)
    {
        var from = $"{x.Foe}, who had won it from you";
        var copies = x.Copies;
        for (var i = 0; i < copies.Count; i++)
        {
            var was = copies[i];
            // The one that was staked has come already.
            if ((i == 0 ? Won(w, player, was.Name) : w.Gain(player, new NewCopy(was.Name, "won", from, was.Set))) is not { } id)
                continue;
            w.Execute("update WorldCopy set [Set] = @Set, Foil = @Foil, Fake = @Fake, Flaw = @Flaw, Wear = @wear, Played = @Played, Won = @Won, [From] = @from where CopyId = @id",
                new { id, was.Set, was.Foil, was.Fake, was.Flaw, wear = Math.Min(Condition.Ruined, was.Wear + chance.Next(3)), was.Played, was.Won, from = from.Length > 100 ? from[..100] : from });
            w.Execute("update WorldScar set CopyId = @id where PlayerId = @player and CopyId = @old", new { id, player, old = was.Id });
        }
        if (x.Shiny && Rivals.Of(x.Creature) is { } rival)
            w.Gain(player, new NewCopy(Own(rival), "won", x.Foe, store.Printings.Of(Own(rival), w.Released(player), store.Printings.SetOf(rival.Name)), true));
        w.Execute("delete WorldAway where AwayId = @AwayId", x);
        w.Deed(player, "revenge", x.Creature, copies.Count, new { foe = x.Foe });
    }

    /// <summary>The next shiny creature and the next torn map come nearer by so much, and are there when it is time.</summary>
    void Nearer(Work w, int player, int shiny, int map, Random chance)
    {
        var row = Of(w, player);
        var (due, maps) = (row.ShinyDue - (row.IsOut ? 0 : shiny), row.MapDue - map);
        var (number, isOut) = (row.Shiny, row.IsOut);
        if (due <= 0 && !isOut)
            (number, isOut, due) = (number + 1, true, Within(chance, NextShiny));
        if (maps <= 0 && w.Scalar<int>("select count(*) from WorldScrap where PlayerId = @player and Dug is null", new { player }) < MostMaps)
        {
            maps = Within(chance, NextMap);
            var released = w.Released(player);
            var rarity = chance.NextDouble() switch { < 0.5 => 1, < 0.92 => 2, _ => 3 };
            var wish = WishModule.Leans(market, WishModule.Of(w, player), chance.Next());
            if ((wish is null ? market.Draw(chance, rarity, released) : market.Of(wish.Name)) is { } card)
            {
                w.Execute("insert WorldScrap (PlayerId, Card, [Set], Wear, Coins, At) values (@player, @Name, @set, @wear, @coins, sysutcdatetime())",
                    new { player, card.Name, set = wish?.Set ?? store.Printings.Any(chance, card.Name, released), wear = chance.Next(4, 34), coins = chance.Next(15, 46) });
                w.Deed(player, "scrap", card.Name);
            }
        }
        w.Execute("update WorldWild set Shiny = @number, IsOut = @isOut, ShinyDue = @due, MapDue = @maps where PlayerId = @player", new { player, number, isOut, due, maps = Math.Max(0, maps) });
    }

    /// <summary>What a beaten creature puts up for another go: the dearest of three cards drawn from its deck, or if they are all worth less, nothing.</summary>
    void Offer(Work w, int player, Deed deed, string card, int round, Random chance)
    {
        if (Rivals.At(deed.Subject, w.Released(player)) is not { } rival || Won(w, player, card) is not { } copy)
            return;
        int Price(string name) => market.Of(name)?.Price ?? 0;
        var theirs = Enumerable.Range(0, 3).Select(_ => Ante.Draw(chance, rival.Deck)).Where(x => !Starters.IsFree(x)).MaxBy(Price);
        if (theirs is null || Price(theirs) < Price(card))
            return;
        w.Execute("insert WorldDare (PlayerId, Creature, Foe, Strength, Card, CopyId, Theirs, Round, At) values (@player, @Name, @foe, @strength, @card, @copy, @theirs, @round, sysutcdatetime())",
            new { player, rival.Name, foe = Called(deed.Get<string>("foe"), rival), strength = Math.Clamp(deed.Get<int>("strength"), 1, 5), card, copy, theirs, round });
    }

    /// <summary>What it is called, without the article a duel puts there again; one with a name of its own goes by its card's.</summary>
    static string Called(string foe, Rival rival) => foe?.StartsWith("the ") == true ? foe[4..] : rival.Name;

    public PlayerView Decline(int player, int dare)
    {
        store.Together(w => w.Execute("delete WorldDare where PlayerId = @player and DareId = @dare", new { player, dare }));
        return game.Now(player);
    }

    // What one finds

    sealed record Buried(string Card, string Set, int Wear, int Coins);

    /// <summary>Digs up what a torn map leads to, once.</summary>
    public WonderView Dig(int player, int scrap)
    {
        var (card, coins, copy) = store.Together(w =>
        {
            var x = w.Single<Buried>("update WorldScrap set Dug = sysutcdatetime() output inserted.Card, inserted.[Set], inserted.Wear, inserted.Coins where PlayerId = @player and ScrapId = @scrap and Dug is null", new { player, scrap })
                ?? throw new RefusedException("You have dug here before. There is nothing left.");
            w.Coins(player, x.Coins);
            w.Note(player, "dug", null, null, 0, x.Coins);
            var id = w.Gain(player, new NewCopy(x.Card, "found", "a hole you dug yourself", x.Set, Condition.IsFoil(Random.Shared), x.Wear));
            w.Deed(player, "dug", x.Card, 1, new { coins = x.Coins });
            return (x.Card, x.Coins, id);
        });
        return new(card, coins, copy, game.Now(player));
    }

    /// <summary>A ring of stones has been answered: it has one card to give, and after that only its company.</summary>
    public WonderView Sung(int player, int ring, Random chance)
    {
        if (store.Player(player) is null || ring < 0)
            throw new RefusedException("There is no such game.");
        var card = store.Together(w => strays.Find(w, player, chance, chance.NextDouble() switch { < 0.6 => 1, < 0.94 => 2, _ => 3 }, store.Printings));
        // And what others have dropped who came to listen.
        var coins = chance.Next(4, 13);
        var copy = store.Find(player, $"stones/{ring}", new NewCopy(card.Name, "found", "a ring of singing stones", card.Set, Condition.IsFoil(chance), Condition.Worn(chance, "found") / 2), coins);
        return copy is null ? new(null, 0, null, game.Now(player)) : new(card.Name, coins, copy, game.Now(player));
    }

    /// <summary>A cat is petted. Any cat may be, as often as it will have it; and to one who has met enough of them, one brings something.</summary>
    public WonderView Pet(int player, Petting cat, Random chance)
    {
        if (cat?.Key is not { Length: > 0 and <= 64 } key || cat.Name is not { Length: > 0 and <= 60 } name || cat.Place is not { Length: <= 100 } place)
            throw new RefusedException("There is no such cat.");
        if (store.Player(player) is null)
            throw new RefusedException("There is no such game.");
        var (card, coins, copy) = store.Together(w =>
        {
            if (w.Execute("update WorldCat with (updlock, holdlock) set Times += 1 where PlayerId = @player and Cat = @key", new { player, key }) > 0)
                return (null, 0, 0);
            w.Execute("insert WorldCat (PlayerId, Cat, Name, Coat, Place, Times, Met) values (@player, @key, @name, @coat, @place, 1, sysutcdatetime())", new { player, key, name, coat = cat.Coat, place });
            w.Deed(player, "cat", key, 1, new { name, place });
            var met = w.Scalar<int>("select count(*) from WorldCat where PlayerId = @player", new { player });
            if (!Gifts.Contains(met))
                return ((string)null, 0, 0);
            // What a cat has been lying on is a card of a cat, if there is one out that the player hasn't.
            var had = w.Copies(player).Select(x => x.Name).ToHashSet();
            var cats = Cats(w.Released(player)).Where(x => !had.Contains(x)).ToList();
            if (cats.Count == 0)
            {
                var some = 10 + met * 3;
                w.Coins(player, some);
                w.Note(player, "cat", null, null, 0, some);
                return (null, some, 0);
            }
            var gift = cats[chance.Next(cats.Count)];
            var kept = chance.Next(1, 8);
            w.Coins(player, kept);
            w.Note(player, "cat", null, null, 0, kept);
            return (gift, kept, w.Gain(player, new NewCopy(gift, "found", $"under {name}, who was lying on it", store.Printings.Any(chance, gift, w.Released(player)), Condition.IsFoil(chance), chance.Next(3, 16))));
        });
        return new(card, coins, card is null ? null : copy, game.Now(player));
    }

    /// <summary>The cats among the cards that are out.</summary>
    public IReadOnlyList<string> Cats(int released) =>
        [.. pool.View().Cards.Where(x => x.TypeLine.Split(' ').Contains("Cat") && market.Of(x.Name) is { Price: > 0, Joke: false } && store.Printings.SetOf(x.Name) is { } set && set.Index <= released).Select(x => x.Name)];
}
