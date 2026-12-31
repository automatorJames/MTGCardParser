namespace MTGWorld.Server;

/// <summary>A piece of equipment that is the player's: how they came by it (starter, bought, won, found, bounty), from whom or where, and in which slot it is worn, if it is.</summary>
public sealed record OwnedGear(string Key, string How, string From, DateTime At, int? Slot);

/// <summary>What a vendor has out just now, by its key, and for how long.</summary>
public sealed record GearStock(IReadOnlyList<string> Wares, int MinutesLeft);
public sealed record GearDeal(string Key, int Town);
/// <summary>What is to be worn, by key, one for each slot; null for an empty one.</summary>
public sealed record GearWorn(IReadOnlyList<string> Slots);

/// <summary>
/// Equipment: what the player has, what they wear of it, and all the ways to come by more. A vendor stands in every town; and whoever wins duels, opens
/// chests, does bounties and beats guardians finds some now and then. What it does is done where it matters: Duels.cs, Pay.cs, the shops, the dungeons.
/// </summary>
public sealed class GearModule(WorldStore store, WorldGame game) : IWorldModule
{
    /// <summary>How likely there is a piece of it, by what was done: a duel won, a turnkey beaten, the great chest of a dungeon, a chest or a hiding place, a lair's hoard, what a torn map leads to, a bounty, a robber caught. The great chest of a castle has one for sure, and so has every guardian.</summary>
    public const double Duel = 0.04, Turnkey = 0.12, Dungeon = 0.4, Chest = 0.04, Hoard = 0.25, Dug = 0.2, Bounty = 0.1, Robber = 0.12;

    /// <summary>How many the vendor of a town has out at a time.</summary>
    public const int Wares = 4;

    /// <summary>The tiers by chance, in hundredths, from the first: on the road, in a deep place, and with a guardian. The fourth takes some sets to turn up on the road or with a vendor.</summary>
    static readonly int[] Road = [42, 42, 15, 1], Deep = [12, 45, 36, 7], Grand = [0, 0, 70, 30], Cart = [32, 44, 21, 3];
    const int WondersFrom = 3;

    public string Key => "gear";

    public string Tables => """
        if object_id('WorldGear') is null create table WorldGear (
            PlayerId int not null constraint FK_WorldGear_Player references WorldPlayer on delete cascade, [Key] varchar(40) not null,
            How varchar(20) not null, [From] nvarchar(100) null, At datetime2 not null, Slot tinyint null, constraint PK_WorldGear primary key (PlayerId, [Key]))
        """;

    public void Map(RouteGroupBuilder world)
    {
        world.MapGet("/players/{id:int}/gear/{town:int}", (int id, int town) => Stock(id, town));
        world.MapPost("/players/{id:int}/gear/buy", (int id, GearDeal deal) => Buy(id, deal));
        world.MapPost("/players/{id:int}/gear/sell", (int id, GearDeal deal) => Sell(id, deal));
        world.MapPost("/players/{id:int}/gear/wear", (int id, GearWorn worn) => Wear(id, worn));
    }

    public object View(int player) => new { owned = Owned(player) };

    /// <summary>Everything they have, in the order they came by it. A game that never had any gets what its color begins with, and wears it.</summary>
    public IReadOnlyList<OwnedGear> Owned(int player)
    {
        var all = store.Together(w =>
        {
            if (w.Scalar<int>("select count(*) from WorldDeed where PlayerId = @player and Kind = 'gear'", new { player }) == 0 && w.Scalar<int?>("select Color from WorldPlayer with (updlock) where PlayerId = @player", new { player }) is { } color
                && Gear.All.FirstOrDefault(x => x.Start == color) is { } first)
                Give(w, player, first, "starter", null);
            return w.Query<OwnedGear>("select [Key], How, [From], At, convert(int, Slot) Slot from WorldGear where PlayerId = @player order by At, [Key]", new { player });
        });
        return [.. all.Where(x => Gear.Of(x.Key) is not null).Select(x => x with { At = DateTime.SpecifyKind(x.At, DateTimeKind.Utc) })];
    }

    static HashSet<string> Has(Work w, int player) => [.. w.Query<string>("select [Key] from WorldGear with (updlock, holdlock) where PlayerId = @player", new { player })];

    /// <summary>False if they have it. The first of all goes on at once; what comes after, the player puts on.</summary>
    public static bool Give(Work w, int player, Gear x, string how, string from)
    {
        if (w.Execute("""
            insert WorldGear (PlayerId, [Key], How, [From], At, Slot) select @player, @Key, @how, @from, sysutcdatetime(), @slot
            where not exists (select 1 from WorldGear with (updlock, holdlock) where PlayerId = @player and [Key] = @Key)
            """, new { player, x.Key, how, from = from is { Length: > 100 } ? from[..100] : from, slot = how == "starter" ? 0 : (int?)null }) == 0)
            return false;
        w.Deed(player, "gear", x.Key, 1, new { how, from, name = x.Name, tier = x.Tier });
        return true;
    }

    static int Hash(int player, int town, long shift) => unchecked((int)(player * 7919 + town * 104729 + shift * 15485863 + 5));

    /// <summary>One of those by its tier; of the next lower, or else any, where there is none of that.</summary>
    static Gear Draw(Random chance, int[] odds, IReadOnlyList<Gear> from, bool wonders)
    {
        if (from.Count == 0)
            return null;
        var roll = chance.Next(odds.Sum());
        var tier = Enumerable.Range(1, 4).First(t => (roll -= odds[t - 1]) < 0);
        if (tier == 4 && !wonders)
            tier = 3;
        for (; tier > 0; tier--)
            if (from.Where(x => x.Tier == tier).ToList() is { Count: > 0 } some)
                return some[chance.Next(some.Count)];
        return from[chance.Next(from.Count)];
    }

    /// <summary>What the vendor of a town has out, which changes with the shops'. What the player has already may be among it.</summary>
    public static IReadOnlyList<Gear> Stock(int player, int town, int released, DateTime now)
    {
        var chance = new Random(Hash(player, town, (long)(now - DateTime.UnixEpoch).TotalMinutes / Market.RestockMinutes));
        chance.Next();
        List<Gear> wares = [];
        while (wares.Count < Wares)
            wares.Add(Draw(chance, Cart, [.. Gear.All.Where(x => !wares.Contains(x))], released >= WondersFrom));
        return [.. wares.OrderBy(x => x.Price)];
    }

    public GearStock Stock(int player, int town)
    {
        var now = DateTime.UtcNow;
        return new([.. Stock(player, town, store.Released(player), now).Select(x => x.Key)], (int)(Market.RestockMinutes - (long)(now - DateTime.UnixEpoch).TotalMinutes % Market.RestockMinutes));
    }

    public PlayerView Buy(int player, GearDeal deal)
    {
        var x = Stock(player, deal.Town, store.Released(player), DateTime.UtcNow).FirstOrDefault(x => x.Key == deal.Key) ?? throw new RefusedException("That one is gone. I\u2019ll have other things soon.");
        store.Together(w =>
        {
            if (!Give(w, player, x, "bought", "the equipment vendor"))
                throw new RefusedException("You have that already.");
            w.Coins(player, -x.Price);
            w.Note(player, "gear", null, x.Name, 1, -x.Price);
        });
        return game.Now(player);
    }

    public PlayerView Sell(int player, GearDeal deal)
    {
        var x = Gear.Of(deal.Key) ?? throw new RefusedException("There is no such thing.");
        store.Together(w =>
        {
            Free(w, player);
            if (w.Execute("delete WorldGear where PlayerId = @player and [Key] = @Key", new { player, x.Key }) == 0)
                throw new RefusedException("You haven\u2019t got that.");
            w.Coins(player, x.Fetches);
            w.Note(player, "gear", null, x.Name, 1, x.Fetches);
            DungeonModule.Refit(w, player);
        });
        return game.Now(player);
    }

    /// <summary>Between staking a card and the end of the duel nobody changes.</summary>
    static void Free(Work w, int player)
    {
        if (w.Scalar<int>("select count(*) from WorldAnte where PlayerId = @player and Won is null and MatchId is not null", new { player }) > 0)
            throw new RefusedException("You can\u2019t change your equipment during a duel.");
    }

    public PlayerView Wear(int player, GearWorn worn)
    {
        var slots = (worn?.Slots ?? []).Take(Gear.Slots).ToList();
        store.Together(w =>
        {
            Free(w, player);
            var has = Has(w, player);
            if (slots.Any(x => x is not null && !has.Contains(x)) || slots.Where(x => x is not null).GroupBy(x => x).Any(x => x.Count() > 1))
                throw new RefusedException("You haven\u2019t got that.");
            w.Execute("update WorldGear set Slot = null where PlayerId = @player", new { player });
            for (var slot = 0; slot < slots.Count; slot++)
                w.Execute("update WorldGear set Slot = @slot where PlayerId = @player and [Key] = @key", new { player, slot, key = slots[slot] });
            DungeonModule.Refit(w, player);
        });
        return game.Now(player);
    }

    public void With(Work w, Deed deed) => With(w, deed, Random.Shared);

    public void With(Work w, Deed deed, Random chance)
    {
        if (Odds(deed) is not { } x)
            return;
        var likely = x.Likely * (100 + Gear.On(w, deed.Player).Find) / 100;
        if (likely < 1 && chance.NextDouble() >= likely)
            return;
        var has = Has(w, deed.Player);
        // A guardian and a castle have the best there is, however early that is.
        if (Draw(chance, x.Tiers, [.. Gear.All.Where(g => !has.Contains(g.Key))], x.Likely >= 1 || w.Released(deed.Player) >= WondersFrom) is { } got)
            Give(w, deed.Player, got, x.How, x.From);
    }

    /// <summary>What a deed may bring: how likely, of which tiers, and what is said of where it came from. Null for one that brings nothing.</summary>
    public static (double Likely, int[] Tiers, string How, string From)? Odds(Deed deed)
    {
        // A draft's place is a number.
        var place = deed.Kind is "duel" or "found" ? deed.Get<string>("place") ?? "" : "";
        var inside = Dungeons.Inside(place);
        return deed.Kind switch
        {
            // A guardian has a deed of their own.
            "duel" when deed.Get<bool?>("won") == true && deed.Get<string>("kind") != Balance.Guardian && !place.StartsWith("hall/") && deed.Get<string>("kind") != Balance.Fun =>
                (inside && place.Contains("/turnkey") ? Turnkey : Duel, inside ? Deep : Road, "won", deed.Get<string>("foe") ?? deed.Subject),
            "guardian" => (1, Grand, "won", deed.Get<string>("foe")),
            "dungeon" => (deed.Get<bool>("castle") ? 1 : Dungeon, deed.Get<bool>("castle") ? Grand : Deep, "found", deed.Get<bool>("castle") ? "a castle\u2019s great chest" : "a dungeon\u2019s great chest"),
            // What is at the end of a keep, and what whoever lodges in it leaves behind.
            "hold" => (1, Grand, "found", "a keep\u2019s great chest"),
            "lodger" => (1, Grand, "won", deed.Get<string>("foe")),
            "found" when place.StartsWith("den/") => (Hoard, Deep, "found", "a dragon\u2019s hoard"),
            "found" when place.Length > 0 => (Chest, inside ? Deep : Road, "found", place.StartsWith("cache/") ? "a hiding place" : "a chest"),
            "dug" => (Dug, Deep, "found", "a hole in the ground, by a torn map"),
            "bounty" => (Bounty, Road, "bounty", deed.Get<string>("giver")),
            "robber" => (Robber, Road, "won", deed.Subject),
            _ => null,
        };
    }
}
