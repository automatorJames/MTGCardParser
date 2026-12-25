namespace MTGWorld.Server;

/// <summary>A hat by its key in the client (art/hats.ts, world/hats/words.ts): what the hatter asks for it, and the creature or guardian who gives it up, or shop, bounty or night.</summary>
public sealed record Hat(string Key, int Price, string From);

/// <summary>A hat the player has, and how they came by it: bought, or won, with whom or where.</summary>
public sealed record OwnedHat(string Key, string How, string From, DateTime At);
public sealed record HatStock(IReadOnlyList<Hat> Hats, int MinutesLeft);
public sealed record HatDeal(string Key, int Town);

/// <summary>Hats: won from whoever wore them, and bought from the hatter, who stands in every town. Which one is worn is the client's to remember.</summary>
public sealed class Hats(WorldStore store, WorldGame game) : IWorldModule
{
    /// <summary>How likely a creature is to lose its hat with a duel; on the third time it is beaten it surely does. And so with bounties and robbers.</summary>
    public const double Chance = 0.34;
    public const int Surely = 3;

    public static readonly Hat[] All =
    [
        new("straw", 25, "shop"), new("propeller", 60, "shop"), new("feather", 45, "Llanowar Elves"), new("tam", 70, "Prodigal Sorcerer"), new("halo", 160, "Serra Angel"),
        new("wurm", 85, "Craw Wurm"), new("toadstool", 55, "Thallid"), new("balloon", 140, "Goblin Balloon Brigade"), new("topper", 130, "percival"), new("toque", 95, "brimble"),
        new("nest", 110, "oswin"), new("knit", 90, "nana"), new("windup", 120, "gormagog"), new("house", 220, "ottoline"), new("rooster", 150, "reveille"), new("wig", 175, "quorum"),
        new("crown", 400, "ossric"), new("volcano", 260, "simmer"), new("acorn", 190, "quercus"), new("nightcap", 65, "night"), new("candle", 75, "night"), new("fedora", 80, "night"),
        new("bowl", 125, "bounty"), new("cat", 300, "bounty"), new("beard", 100, "sundial"),
    ];

    /// <summary>A guardian's hat is a trophy, and never sold; and nobody sells a beard.</summary>
    public static bool Trophy(Hat x) => x.From.All(char.IsLower) && x.From is not ("shop" or "night" or "bounty");

    public string Key => "hats";

    public string Tables => """
        if object_id('WorldHat') is null create table WorldHat (
            PlayerId int not null constraint FK_WorldHat_Player references WorldPlayer on delete cascade, Hat varchar(20) not null,
            How varchar(20) not null, [From] nvarchar(100) null, At datetime2 not null, constraint PK_WorldHat primary key (PlayerId, Hat))
        """;

    public void Map(RouteGroupBuilder world)
    {
        world.MapGet("/players/{id:int}/hats/{town:int}", (int id, int town) => Stock(id, town, DateTime.UtcNow));
        world.MapPost("/players/{id:int}/hats", (int id, HatDeal deal) => Buy(id, deal));
        world.MapPost("/players/{id:int}/hats/grown", (int id) => Grow(id));
    }

    public object View(int player) => new { owned = Owned(player) };

    public IReadOnlyList<OwnedHat> Owned(int player) =>
        [.. store.Together(w => w.Query<OwnedHat>("select Hat [Key], How, [From], At from WorldHat where PlayerId = @player order by At, Hat", new { player })).Select(x => x with { At = DateTime.SpecifyKind(x.At, DateTimeKind.Utc) })];

    /// <summary>What the hatter of a town has out just now: the two everybody ought to own, and four others, which change with the shops'.</summary>
    public static HatStock Stock(int player, int town, DateTime now)
    {
        var minute = (long)(now - DateTime.UnixEpoch).TotalMinutes;
        var chance = new Random(HashCode(player, town, minute / Market.RestockMinutes));
        var others = All.Where(x => x.From != "shop" && !Trophy(x)).ToArray();
        chance.Shuffle(others);
        return new([.. All.Where(x => x.From == "shop"), .. others.Take(4).OrderBy(x => x.Price)], (int)(Market.RestockMinutes - minute % Market.RestockMinutes));
    }

    static int HashCode(int player, int town, long shift) => unchecked((int)(player * 7919 + town * 104729 + shift * 15485863));

    public PlayerView Buy(int player, HatDeal deal)
    {
        var hat = Stock(player, deal.Town, DateTime.UtcNow).Hats.FirstOrDefault(x => x.Key == deal.Key) ?? throw new RefusedException("That one has just been sold. It went to a very tall man.");
        store.Together(w =>
        {
            if (!Give(w, player, hat, "bought", "the hatter"))
                throw new RefusedException("You have that one. One is enough. You only have the one head.");
            w.Coins(player, -hat.Price);
        });
        return game.Now(player);
    }

    /// <summary>What becomes of whoever hurries the sun along too often in one day.</summary>
    public PlayerView Grow(int player)
    {
        store.Together(w => Give(w, player, All.First(x => x.From == "sundial"), "grown", "leaning on a sundial"));
        return game.Now(player);
    }

    /// <summary>False if they have it.</summary>
    static bool Give(Work w, int player, Hat hat, string how, string from)
    {
        if (w.Execute("insert WorldHat (PlayerId, Hat, How, [From], At) select @player, @Key, @how, @from, sysutcdatetime() where not exists (select 1 from WorldHat with (updlock, holdlock) where PlayerId = @player and Hat = @Key)", new { player, hat.Key, how, from }) == 0)
            return false;
        w.Deed(player, "hat", hat.Key, 1, new { how, from });
        return true;
    }

    public void On(Deed deed) => On(deed, Random.Shared);

    /// <summary>
    /// Whoever is beaten may leave a hat behind: a creature by a deed "duel" with its card for a subject, a guardian by "duel" or "guardian" with
    /// its key, which it surely does; and one in so many bounties (a deed "bounty") and robbers beaten ("robber") ends with one of theirs.
    /// </summary>
    public void On(Deed deed, Random chance)
    {
        if (deed.Kind is not ("duel" or "guardian" or "bounty" or "robber") || deed.Get<bool?>("won") is not (null or true) || (deed.Kind == "duel" && deed.Get<bool?>("won") is null))
            return;
        var from = deed.Kind switch { "bounty" => "bounty", "robber" => "night", _ => deed.Subject };
        var hats = All.Where(x => x.From == from && x.From != "shop").ToList();
        if (hats.Count == 0)
            return;
        store.Together(w =>
        {
            var had = w.Query<string>("select Hat from WorldHat where PlayerId = @Player", new { deed.Player });
            var left = hats.Where(x => !had.Contains(x.Key)).ToList();
            if (left.Count == 0)
                return;
            var hat = left[chance.Next(left.Count)];
            var times = w.Scalar<int>("select count(*) from WorldDeed where PlayerId = @Player and Kind = @Kind and (@one = 0 or Subject = @Subject) and isnull(json_value(Detail, '$.won'), 'true') = 'true'", new { deed.Player, deed.Kind, deed.Subject, one = hats.Count == 1 });
            if (Trophy(hat) || (hats.Count == 1 && times >= Surely) || chance.NextDouble() < Chance)
                Give(w, deed.Player, hat, "won", deed.Get<string>("foe") ?? deed.Subject);
        });
    }
}

/// <summary>Whom the player has beaten often enough that a small one of the kind would follow them about.</summary>
public sealed class Company(Ledger ledger) : IWorldModule
{
    public const int Wins = 3;
    public string Key => "company";
    public object View(int player) => new { needs = Wins, kinds = ledger.Duels(player).Where(x => x.Won > 0).OrderByDescending(x => x.Won).Select(x => new { x.Creature, x.Won }) };
}
