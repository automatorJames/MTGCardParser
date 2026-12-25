using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using MTGDuel.Server.Hubs;

namespace MTGWorld.Server;

/// <summary>What a sore loser, or a sore winner, did to a copy: when it was, to which, who, what sort of mark, and whether a sleeve took it instead.</summary>
public sealed record Salt(DateTime At, string Card, int Copy, string Foe, string Mark, bool Sleeved, bool Won);

/// <summary>A mark left on a copy, and by whom.</summary>
public sealed record Scar(int Copy, string Kind, string By);

/// <summary>What the player has of one piece of swag: of sleeves how many decks' worth, of all else one.</summary>
public sealed record Owned(string Key, string Kind, int Count, DateTime Got);

/// <summary>The module's part of what the player has.</summary>
public sealed record ThingsView(IReadOnlyList<Owned> Swag, IReadOnlyCollection<string> Salty, IReadOnlyCollection<string> Sharp, IReadOnlyList<Scar> Scars, Salt Salt);

/// <summary>The Universal Judge has been: the card that wasn't, as it looked, what is to be paid, and who noticed.</summary>
public sealed record JudgeView(int Copy, string Card, string Set, string Flaw, int Wear, int Fine, string Foe);

/// <summary>What the smith can do for the player: which copies he can press flat again, how far and for how much; and which cards can be copied at the bench, at what cost, with how practiced a hand.</summary>
public sealed record BenchView(IReadOnlyList<Mend> Mends, IReadOnlyList<Copying> Copyings, int Made, int Craft);
public sealed record Mend(int Copy, string Card, string Grade, int Coins);
public sealed record Copying(string Card, int Coins);

/// <summary>What came of an hour at the bench: a card, or nothing but a smell of glue.</summary>
public sealed record ForgedView(int? Copy, string Card, int Craft, PlayerView Player);

public sealed record Buying(int Shop, string Key);
public sealed record Naming(string Key = null, string Card = null, int Copy = 0);

/// <summary>Cards as things: swag, salt, scars, fakes and the judge. The wear itself is told by <see cref="Condition"/> and kept with each copy.</summary>
public sealed class Things(WorldStore store, WorldGame game, Market market, Ledger ledger, MatchRegistry matches) : IWorldModule
{
    public string Key => "things";

    public string Tables => """
        if object_id('WorldSwag') is null create table WorldSwag (
            PlayerId int not null constraint FK_WorldSwag_Player references WorldPlayer on delete cascade, [Key] varchar(32) not null, Count int not null, Got datetime2 not null,
            constraint PK_WorldSwag primary key (PlayerId, [Key]));
        if object_id('WorldScar') is null create table WorldScar (
            ScarId int identity not null constraint PK_WorldScar primary key, PlayerId int not null constraint FK_WorldScar_Player references WorldPlayer on delete cascade,
            CopyId int not null, Kind varchar(16) not null, [By] nvarchar(100) null, At datetime2 not null, index IX_WorldScar (PlayerId, CopyId));
        if object_id('WorldWatch') is null create table WorldWatch (
            AnteId int not null constraint PK_WorldWatch primary key, PlayerId int not null constraint FK_WorldWatch_Player references WorldPlayer on delete cascade,
            CopyId int null, Verdict nvarchar(max) null, At datetime2 not null);
        """;

    public void Map(RouteGroupBuilder world)
    {
        world.MapPost("/players/{id:int}/things/buy", (int id, Buying body) => Buy(id, body.Shop, body.Key));
        world.MapPost("/players/{id:int}/things/sleeve", (int id, Naming body) => PutOn(id, body.Key));
        world.MapGet("/players/{id:int}/things/watch/{ante:int}", (int id, int ante) => Watch(id, ante, Random.Shared) is { } judged ? Results.Json(judged, WorldStore.Json) : Results.NoContent());
        world.MapGet("/players/{id:int}/things/bench", (int id) => Bench(id));
        world.MapPost("/players/{id:int}/things/mend", (int id, Naming body) => MendIt(id, body.Copy));
        world.MapPost("/players/{id:int}/things/forge", (int id, Naming body) => Forge(id, body.Card, Random.Shared));
    }

    sealed record SwagRow(string Key, int Count, DateTime Got);

    public object View(int player) => store.Together(w =>
    {
        var swag = w.Query<SwagRow>("select [Key], Count, Got from WorldSwag where PlayerId = @player and Count > 0 order by Got", new { player })
            .Where(x => Swag.Of(x.Key) is not null).Select(x => new Owned(x.Key, Swag.Of(x.Key).Kind, x.Count, DateTime.SpecifyKind(x.Got, DateTimeKind.Utc))).ToList();
        var scars = w.Query<Scar>("select s.CopyId Copy, s.Kind, s.[By] from WorldScar s join WorldCopy c on c.CopyId = s.CopyId and c.PlayerId = s.PlayerId where s.PlayerId = @player order by s.ScarId", new { player });
        var last = w.Scalar<string>("select top 1 Detail from WorldDeed where PlayerId = @player and Kind = 'salt' order by DeedId desc", new { player });
        return new ThingsView(swag, (IReadOnlyCollection<string>)Tempers.Salty, (IReadOnlyCollection<string>)Tempers.Sharp, scars, last is null ? null : JsonSerializer.Deserialize<Salt>(last, WorldStore.Json));
    });

    public void On(Deed deed)
    {
        if (deed.Kind == "duel" && deed.Get<bool?>("won") is { } won)
            Sulk(deed.Player, deed.Subject, deed.Get<string>("foe"), won, Random.Shared);
        // A set that comes out, and a draft that is won, bring something with them; a guardian gives what is theirs.
        else if (deed.Kind == "release")
            store.Together(w => Prize(w, deed.Player, Swag.Set));
        else if (deed.Kind == "draft" && deed.Get<int>("place") == 1)
            store.Together(w => Prize(w, deed.Player, Swag.Draft));
        else if (deed.Kind == "guardian" && Swag.Theirs.TryGetValue(deed.Subject ?? "", out var theirs))
            store.Together(w => { if (theirs.FirstOrDefault(x => !Has(w, deed.Player, x)) is { } key) Give(w, deed.Player, key); return true; });
    }

    // Swag

    static bool Has(Work w, int player, string key) => w.Scalar<int?>("select 1 from WorldSwag where PlayerId = @player and [Key] = @key and Count > 0", new { player, key }) is not null;

    /// <summary>Gives the player a piece of swag, as a part of whatever it is given for. The page notices, and shows it.</summary>
    public static void Give(Work w, int player, string key)
    {
        if (w.Execute("update WorldSwag set Count += 1, Got = sysutcdatetime() where PlayerId = @player and [Key] = @key", new { player, key }) == 0)
            w.Execute("insert WorldSwag (PlayerId, [Key], Count, Got) values (@player, @key, 1, sysutcdatetime())", new { player, key });
        w.Deed(player, "swag", key);
    }

    /// <summary>Gives one of what is got there (<see cref="Swag.Night"/>, <see cref="Swag.Bounty"/>...) that the player hasn't: any of it, or null once they have it all.</summary>
    public static string Prize(Work w, int player, string from, Random chance = null)
    {
        var left = Swag.All.Where(x => x.From == from && !Has(w, player, x.Key)).ToList();
        if (left.Count == 0)
            return null;
        var key = left[(chance ?? Random.Shared).Next(left.Count)].Key;
        Give(w, player, key);
        return key;
    }

    public PlayerView Buy(int player, int shop, string key)
    {
        if (store.Grade(player, shop) is null)
            throw new RefusedException("There is no one here to trade with.");
        if (Swag.Of(key) is not { From: Swag.Shop } item)
            throw new RefusedException("That isn\u2019t for sale. It can only be won.");
        store.Together(w =>
        {
            if (item.Kind != "sleeves" && Has(w, player, key))
                throw new RefusedException("You have that already.");
            w.Coins(player, -item.Price);
            w.Note(player, "swag", shop, key, 1, -item.Price);
            Give(w, player, key);
            return true;
        });
        return game.Now(player);
    }

    /// <summary>Puts the carried deck in sleeves the player has.</summary>
    public PlayerView PutOn(int player, string key)
    {
        var kind = Array.FindIndex(Condition.Sleeves, x => x.Key is not null && x.Key == key);
        if (kind < 0)
            throw new RefusedException("There are no sleeves like that.");
        var deck = game.Carried(player, true) ?? throw new RefusedException("You carry no deck to put in them.");
        store.Together(w =>
        {
            if (w.Execute("update WorldSwag set Count -= 1 where PlayerId = @player and [Key] = @key and Count > 0", new { player, key }) == 0)
                throw new RefusedException("You have none of those left.");
            WorldStore.Sleeve(w, player, [.. deck.Copies.Concat(deck.Side).Select(x => x.Id)], kind);
            return true;
        });
        return game.Now(player);
    }

    // Salt

    /// <summary>The copies the player's latest duel was played with.</summary>
    static IReadOnlyList<int> Played(Work w, int player, string rival) =>
        w.Scalar<string>("select top 1 Detail from WorldAnte where PlayerId = @player and Rival = @rival and Won is not null order by AnteId desc", new { player, rival }) is { } detail
            ? JsonSerializer.Deserialize<Staked>(detail, WorldStore.Json).Copies : [];

    /// <summary>
    /// A salty one has lost, or won, and may take it out on one of the cards played against it. A sleeve takes it, and is done for;
    /// without one the card has a mark, and is the worse for it. The first card it ever happens to is the one that will be missed least.
    /// </summary>
    public Salt Sulk(int player, string rival, string foe, bool won, Random chance)
    {
        if (!Tempers.Salty.Contains(rival ?? "") || chance.NextDouble() >= (won ? Tempers.Sore : Tempers.Smug))
            return null;
        return store.Together(w =>
        {
            var played = w.Copies(player).IntersectBy(Played(w, player, rival), x => x.Id).ToList();
            if (played.Count == 0)
                return null;
            var first = w.Scalar<int?>("select top 1 1 from WorldDeed where PlayerId = @player and Kind = 'salt'", new { player }) is null;
            var copy = first ? played.OrderBy(market.Worth).First() : played[chance.Next(played.Count)];
            var salt = new Salt(DateTime.UtcNow, copy.Name, copy.Id, foe ?? Duels.Called(rival), Tempers.Mark(Rivals.Of(rival)), copy.Sleeve > 0, won);
            if (salt.Sleeved)
                w.Execute("update WorldCopy set Sleeve = 0, SleeveLeft = 0 where PlayerId = @player and CopyId = @Id", new { player, copy.Id });
            else
            {
                w.Execute("update WorldCopy set Wear = @wear where PlayerId = @player and CopyId = @Id", new { player, copy.Id, wear = Math.Min(Condition.Ruined, copy.Wear + chance.Next(Tempers.Least, Tempers.Most + 1)) });
                w.Execute("insert WorldScar (PlayerId, CopyId, Kind, [By], At) values (@player, @Id, @Mark, @Foe, sysutcdatetime())", new { player, copy.Id, salt.Mark, salt.Foe });
            }
            w.Deed(player, "salt", copy.Name, 1, salt);
            return salt;
        });
    }

    // Fakes, and the judge

    sealed record WatchRow(int? CopyId, string Verdict);

    /// <summary>
    /// Whether the judge has come to a duel, asked by the duel's screen every few seconds. The first time it is settled whether the
    /// foe will notice a fake in the deck, which is told to nobody; and once that card has been seen on the table, he comes. The duel is the
    /// other's, the card is no more, and there is something to pay.
    /// </summary>
    public JudgeView Watch(int player, int ante, Random chance, Func<string, string, bool> shown = null)
    {
        var duel = store.Ante(player, ante);
        if (duel is null)
            return null;
        var row = store.Together(w =>
        {
            if (w.Single<WatchRow>("select CopyId, Verdict from WorldWatch with (updlock, holdlock) where AnteId = @ante", new { ante }) is { } there)
                return there;
            var suspect = duel.Won is null && Tempers.Sharp.Contains(duel.Rival) ? Suspect(w, player, ante, chance) : null;
            w.Execute("insert WorldWatch (AnteId, PlayerId, CopyId, At) values (@ante, @player, @suspect, sysutcdatetime())", new { ante, player, suspect });
            return new WatchRow(suspect, null);
        });
        if (row.Verdict is not null)
            return JsonSerializer.Deserialize<JudgeView>(row.Verdict, WorldStore.Json);
        if (row.CopyId is not { } id || duel.Won is not null || store.Copies(player).FirstOrDefault(x => x.Id == id) is not { } fake || !(shown ?? Shown)(duel.MatchId, fake.Name))
            return null;
        if (!store.Settle(player, ante, false))
            return null;
        return store.Together(w =>
        {
            // If it was what was staked it has gone to the other already, who doesn't want it either.
            w.Take(player, id, "torn");
            var price = market.Of(fake.Name)?.Price ?? 0;
            var fine = Fakes.Fine(price, w.Scalar<int>("select Coins from WorldPlayer with (updlock) where PlayerId = @player", new { player }));
            w.Coins(player, -fine);
            var judged = new JudgeView(id, fake.Name, fake.Set, fake.Flaw ?? Fakes.Make(new Random(fake.Id), 0), fake.Wear, fine, Duels.Called(duel.Rival));
            w.Execute("update WorldWatch set Verdict = @json where AnteId = @ante", new { ante, json = JsonSerializer.Serialize(judged, WorldStore.Json) });
            w.Deed(player, "judged", fake.Name, 1, new { foe = judged.Foe, fine, flaw = judged.Flaw });
            return judged;
        });
    }

    /// <summary>The fake that will be noticed, if one will: each has its own chance, by how well it is made.</summary>
    static int? Suspect(Work w, int player, int ante, Random chance)
    {
        if (w.Scalar<string>("select Detail from WorldAnte where AnteId = @ante", new { ante }) is not { } detail)
            return null;
        var played = JsonSerializer.Deserialize<Staked>(detail, WorldStore.Json).Copies;
        return w.Copies(player).Where(x => x.Fake && played.Contains(x.Id)).FirstOrDefault(x => chance.NextDouble() < Fakes.Noticed[Fakes.Craft(x.Flaw)])?.Id;
    }

    /// <summary>Whether a card of the player's of that name lies where the other can see it.</summary>
    bool Shown(string match, string card)
    {
        try
        {
            return match is not null && matches.Get(match).Snapshot(0).View is { Over: false } view
                && view.Objects.Any(x => x.Owner == view.Viewer && !x.Hidden && !x.Token && x.CardName == card && x.Zone is ("Battlefield" or "Stack" or "Graveyard"));
        }
        catch (HubException)
        {
            return false;
        }
    }

    // The smith's bench

    /// <summary>What pressing a copy flat comes to: a grade better, for a quarter more than it adds to its worth, so that nobody lives by it.</summary>
    Mend MendOf(Copy x)
    {
        var at = Array.IndexOf(Condition.Grades, Condition.Of(x.Wear));
        if (at < 2)
            return null;
        var to = Condition.Grades[at - 1];
        return new Mend(x.Id, x.Name, to.Name, Math.Max(4, (int)Math.Ceiling((market.Worth(x.Name, to.From, x.Foil) - market.Worth(x.Name, x.Wear, x.Foil)) * 1.25)));
    }

    int Made(int player) => ledger.Count(player, "forged");

    public BenchView Bench(int player)
    {
        var copies = store.Copies(player);
        var made = Made(player);
        return new([.. copies.Where(x => !x.Stored).Select(MendOf).Where(x => x is not null).OrderByDescending(x => x.Coins)],
            [.. copies.Where(x => !x.Stored && !x.Fake && market.Of(x.Name) is not null).Select(x => x.Name).Distinct().Select(x => new Copying(x, Fakes.Costs(market.Of(x).Price))).OrderByDescending(x => x.Coins).ThenBy(x => x.Card)],
            made, Fakes.Practiced(made));
    }

    public PlayerView MendIt(int player, int copy)
    {
        store.Together(w =>
        {
            var x = w.Copies(player).FirstOrDefault(c => c.Id == copy && !c.Stored) ?? throw new RefusedException("You aren\u2019t carrying that card.");
            var mend = MendOf(x) ?? throw new RefusedException("That card doesn\u2019t need pressing. It\u2019s as flat as I can make it.");
            w.Coins(player, -mend.Coins);
            w.Execute("update WorldCopy set Wear = @wear where PlayerId = @player and CopyId = @copy", new { player, copy, wear = Condition.Grades.First(g => g.Name == mend.Grade).From });
            w.Execute("delete WorldScar where PlayerId = @player and CopyId = @copy", new { player, copy });
            w.Deed(player, "mended", x.Name, 1, new { grade = mend.Grade, coins = mend.Coins, copy });
            return true;
        });
        return game.Now(player);
    }

    /// <summary>An hour at the bench with one of the player's own cards to copy from. What comes of it is as good as their hand is practiced, or it is spoiled.</summary>
    public ForgedView Forge(int player, string card, Random chance)
    {
        var from = store.Copies(player).Where(x => x.Name == card && !x.Fake && !x.Stored).OrderBy(x => x.Wear).FirstOrDefault() ?? throw new RefusedException("You need a real card to copy from. That one is a fake.");
        var craft = Fakes.Practiced(Made(player));
        var id = store.Together<int?>(w =>
        {
            w.Coins(player, -Fakes.Costs(market.Of(card)?.Price ?? 0));
            var spoiled = chance.NextDouble() < Fakes.Spoiled[craft];
            w.Deed(player, "forged", card, 1, new { spoiled, craft });
            return spoiled ? null : w.Gain(player, new NewCopy(card, "forged", null, from.Set, Wear: chance.Next(0, 5), Fake: true, Flaw: Fakes.Make(chance, craft)));
        });
        return new(id, card, craft, game.Now(player));
    }
}
