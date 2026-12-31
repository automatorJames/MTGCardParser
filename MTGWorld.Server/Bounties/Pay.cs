using System.Text.Json;

namespace MTGWorld.Server;

/// <summary>A card to be picked, as it would be got.</summary>
public sealed record PickCard(string Name, string Set, bool Foil, int Wear, string Grade)
{
    public bool Foil { get; init; } = Foil && Condition.Foils;
}
/// <summary>Cards out of the deck of a creature beaten for the first time, of which the player may have one.</summary>
public sealed record PickView(int Id, string Creature, string Foe, IReadOnlyList<PickCard> Cards);
/// <summary>The last duel that was paid for: against whom, how much, whether it was the first won over that kind, and the ante won with it.</summary>
public sealed record PaidView(long Id, string Creature, string Foe, int Coins, bool First, string Card);
/// <summary><see cref="Fared"/> is what has been won, lost and drawn against each creature.</summary>
public sealed record PayView(PaidView Last, IReadOnlyList<PickView> Picks, Dictionary<string, int[]> Fared);
public sealed record PickOne(string Name);

/// <summary>
/// What a won duel pays beside the ante: coins by how strong the other was, and for the first win over a kind of creature some more, and
/// a pick of one out of three cards of its deck. It is paid as the duel is settled, in the same work; a pick waits until it is made.
/// </summary>
public sealed class PayModule(WorldStore store, WorldGame game, Market market, ICalendar calendar, Printings printings) : IWorldModule
{
    /// <summary>By strength, from 1 to 5.</summary>
    static readonly int[] Coins = [18, 28, 40, 56, 80];
    /// <summary>What a duel pays that was won over someone so strong.</summary>
    public static int For(int strength, bool first) => Coins[Math.Clamp(strength, 1, 5) - 1] + (first ? 8 + 4 * Math.Clamp(strength, 1, 5) : 0);

    /// <summary>How strong a creature of the land's is isn't taken from the page, which said so much; one known by a key has its strength from the module.</summary>
    internal static int Strength(Work w, int player, string rival, string key, int said) =>
        key is null && BountyBook.Book.Of(rival) is { } creature ? Math.Min(5, creature.Strength + (Learned.Has(rival, w.Released(player)) ? 1 : 0)) : said;

    /// <summary>How many cards one may pick from.</summary>
    public const int Choice = 3;
    /// <summary>One of them is of the so many best in the deck.</summary>
    public const int Best = 4;

    public string Key => "pay";

    public string Tables => """
        if object_id('WorldPick') is null create table WorldPick (
            PickId int identity not null constraint PK_WorldPick primary key, PlayerId int not null constraint FK_WorldPick_Player references WorldPlayer on delete cascade,
            Creature nvarchar(256) not null, Foe nvarchar(256) not null, Cards nvarchar(max) not null, At datetime2 not null, Chosen nvarchar(256) null, index IX_WorldPick_Player (PlayerId));
        """;

    public void Map(RouteGroupBuilder world) => world.MapPost("/players/{id:int}/picks/{pick:int}", (int id, int pick, PickOne body) => Pick(id, pick, body.Name));

    /// <summary>Guardians have prizes of their own, and for the cousin it is Fennel who pays (<see cref="FirstModule"/>).</summary>
    public void With(Work w, Deed deed)
    {
        if (deed.Kind != "duel" || deed.Get<bool?>("won") != true || deed.Get<string>("kind") is Balance.Guardian or Balance.Fun)
            return;
        // The deed itself is among them already.
        var first = w.Scalar<int>("select count(*) from WorldDeed where PlayerId = @Player and Kind = 'duel' and Subject = @Subject and json_value(Detail, '$.won') = 'true'", deed) == 1;
        var strength = Strength(w, deed.Player, deed.Subject, deed.Get<string>("key"), deed.Get<int>("strength"));
        var foe = deed.Get<string>("foe") ?? deed.Subject;
        var coins = For(strength, first);
        if (Gear.Works(deed.Get<string>("kind"), deed.Get<string>("place")))
            coins = coins * (100 + Gear.On(w, deed.Player).Coins) / 100;
        w.Coins(deed.Player, coins);
        w.Note(deed.Player, "pay", null, null, 0, coins);
        if (first && (Rivals.At(deed.Subject, w.Released(deed.Player)) ?? Waylayers.Of(deed.Subject)?.At(w.Released(deed.Player))) is { } rival && Offer(Random.Shared, rival, w.Released(deed.Player), deed.Get<string>("card")) is { Count: > 0 } cards)
            w.Execute("insert WorldPick (PlayerId, Creature, Foe, Cards, At) values (@Player, @Subject, @foe, @json, sysutcdatetime())", new { deed.Player, deed.Subject, foe, json = JsonSerializer.Serialize(cards, WorldStore.Json) });
        w.Deed(deed.Player, "paid", deed.Subject, coins, new { foe, strength, first, card = deed.Get<string>("card") });
    }

    /// <summary>
    /// Three different cards of a creature's deck, each as likely as there are copies of it, but the most precious only now and then, as
    /// everywhere. Only what is out is shown, unless that is hardly anything. One of the three is always among the best the deck has, or a hard
    /// win could end in three goblins nobody wants. The card it staked, which was won already, isn't offered over again.
    /// </summary>
    public IReadOnlyList<PickCard> Offer(Random chance, Rival rival, int released, string staked = null)
    {
        var deck = rival.Deck.Where(x => !Starters.IsFree(x.Name) && market.Of(x.Name) is not null).ToList();
        var bag = deck.Where(x => calendar.IsOut(x.Name, released) && x.Name != staked).ToList();
        var own = printings.SetOf(rival.Name);
        var cards = new List<PickCard>();
        var best = bag.Where(x => market.Of(x.Name).Price < Market.Precious).OrderByDescending(x => market.Of(x.Name).Strength).ThenByDescending(x => market.Of(x.Name).Price).Take(Best).ToList();
        for (var tries = 0; tries < 200 && cards.Count < Choice && bag.Count > 0; tries++)
        {
            var from = cards.Count == 0 && best.Count > 0 ? best : bag;
            var at = chance.Next(from.Sum(x => x.Count));
            var card = from.First(x => (at -= x.Count) < 0);
            if (market.Of(card.Name).Price >= Market.Precious && chance.Next(Market.Seldom) > 0)
                continue;
            bag.Remove(card);
            var wear = Condition.Worn(chance, "won");
            cards.Add(new PickCard(card.Name, printings.Of(card.Name, released, own), Condition.IsFoil(chance), wear, Condition.Of(wear).Name));
        }
        // Which of them it is, one has to see for oneself.
        return [.. cards.OrderBy(_ => chance.Next())];
    }

    sealed record Row(int PickId, string Creature, string Foe, string Cards)
    {
        public IReadOnlyList<PickCard> Read => JsonSerializer.Deserialize<IReadOnlyList<PickCard>>(Cards, WorldStore.Json);
    }

    public PlayerView Pick(int player, int pick, string name)
    {
        store.Together(w =>
        {
            var row = w.Single<Row>("select PickId, Creature, Foe, Cards from WorldPick with (updlock) where PlayerId = @player and PickId = @pick and Chosen is null", new { player, pick }) ?? throw new RefusedException("You have had your pick there.");
            var card = row.Read.FirstOrDefault(x => x.Name == name) ?? throw new RefusedException("That isn\u2019t one of the three.");
            w.Execute("update WorldPick set Chosen = @name where PickId = @pick", new { pick, name });
            w.Gain(player, new NewCopy(card.Name, "won", row.Foe, card.Set, card.Foil, card.Wear));
        });
        return game.Now(player);
    }

    sealed record Paid(long DeedId, string Subject, int Count, string Detail);

    public object View(int player) => store.Together(w =>
    {
        PaidView last = null;
        if (w.Single<Paid>("select top 1 DeedId, Subject, Count, Detail from WorldDeed where PlayerId = @player and Kind = 'paid' order by DeedId desc", new { player }) is { } paid)
        {
            var detail = JsonSerializer.Deserialize<JsonElement>(paid.Detail);
            last = new PaidView(paid.DeedId, paid.Subject, detail.GetProperty("foe").GetString(), paid.Count, detail.GetProperty("first").GetBoolean(), detail.GetProperty("card").GetString());
        }
        var picks = w.Query<Row>("select PickId, Creature, Foe, Cards from WorldPick where PlayerId = @player and Chosen is null order by PickId", new { player }).Select(x => new PickView(x.PickId, x.Creature, x.Foe, x.Read)).ToList();
        var fared = w.Query<(string Creature, int Won, int Lost, int Drawn)>("""
            select Subject, sum(iif(json_value(Detail, '$.won') = 'true', 1, 0)), sum(iif(json_value(Detail, '$.won') = 'false', 1, 0)), sum(iif(json_value(Detail, '$.won') is null, 1, 0))
            from WorldDeed where PlayerId = @player and Kind = 'duel' group by Subject
            """, new { player }).ToDictionary(x => x.Creature, x => new[] { x.Won, x.Lost, x.Drawn });
        return new PayView(last, picks, fared);
    });
}
