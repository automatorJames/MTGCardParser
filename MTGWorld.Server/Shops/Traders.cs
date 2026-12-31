using System.Text.Json;
using System.Text.RegularExpressions;
using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

/// <summary>
/// What somebody is like to trade with. Of the worth of their own cards they want between so many and so many hundredths back, each their own number for good;
/// Opens is what they ask for to begin with, and Patience how many offers they turn down before they have had enough for the day.
/// </summary>
public sealed record Nature(string Key, int Least, int Most, int Opens, int Patience);

/// <summary>Somebody with a binder: what they are like, what they want for a card of theirs in hundredths of its worth, and which cards they are after.</summary>
public sealed record TradeMind(Nature Nature, int Share, Taste Taste);

/// <summary>A card in their binder.</summary>
public sealed record TradeCard(int Id, string Name, string Set, bool Foil, int Wear);
public sealed record TradeCardView(int Id, string Name, string Set, bool Foil, int Wear, string Grade, int Worth);

/// <summary>Cards of theirs, by their numbers in the binder, for copies of the player's.</summary>
public sealed record TradePiles(IReadOnlyList<int> Theirs, IReadOnlyList<int> Yours);
/// <summary>An offer, and what they are called, which is written on what comes of it.</summary>
public sealed record TradeOffer(IReadOnlyList<int> Theirs, IReadOnlyList<int> Yours, string Name);

/// <summary>
/// One of them as the player finds them today. Wants is what they are after, Wanted the player's copies that are of that kind; Pitch is what they would
/// suggest themselves, if there is anything; Left how many more offers they will hear, and Deals how often they and the player have ever agreed.
/// </summary>
public sealed record TraderView(string Who, string Nature, string Wants, bool Done, int Left, int Deals, IReadOnlyList<TradeCardView> Binder, IReadOnlyList<int> Wanted, TradePiles Pitch);

/// <summary>
/// What they make of an offer. Said is deal, or why not: much (they give back Drop, and would take the rest), close, short or far, and gone if that was
/// one too many. With Add, a copy of the player's, on top they would agree. Got is what the player has now, by their numbers.
/// </summary>
public sealed record TradeAnswer(PlayerView Player, TraderView Trader, string Said, int? Add = null, int? Drop = null, IReadOnlyList<int> Got = null);

/// <summary>
/// People in the card shops and the duelists' halls who have their binder with them: cards for cards, and never a coin. Who of them wants to trade
/// on a day is the client's to say (src/world/systems/traders.ts), by the id everybody has there (12/store/3); what they have, what they are after and what
/// they agree to is settled here. Some are shrewd and some easygoing, and stay so. One trade a day with each.
/// </summary>
public sealed partial class Traders(WorldStore store, WorldGame game, Market market, CardPool pool) : IWorldModule
{
    /// <summary>How many cards are in a binder; how many of them go in one trade at the most, and how many of the player's; and how many people of one place trade on one day.</summary>
    public const int Shown = 8, MostTheirs = 3, MostYours = 4, MostPlace = 2;
    /// <summary>What a card counts for with them, in hundredths of its worth, if it is what they are after, and if it isn't.</summary>
    public const int Liked = 106, Other = 94;
    /// <summary>The least and the most a card in a binder is worth, and the most in the first days, before the third set.</summary>
    public const int Trifle = 6, Dearest = 300, DearestEarly = 150;

    public static readonly IReadOnlyList<Nature> Natures = [new("shrewd", 116, 130, 155, 3), new("fair", 99, 105, 110, 4), new("loose", 84, 92, 96, 5)];

    /// <summary>What those in a shop may be after: whatever a keeper may, but for what is only a fancy.</summary>
    public static readonly IReadOnlyList<Taste> Tastes = [.. Terms.Tastes.Where(x => !x.Words.StartsWith("cards whose") && !x.Words.StartsWith("cards with") && !x.Words.StartsWith("lands"))];

    static readonly (string Letter, string Word)[] Colors = [("W", "white"), ("U", "blue"), ("B", "black"), ("R", "red"), ("G", "green")];

    [GeneratedRegex(@"^(\d{1,6})/(store|hall)/([1-9]\d?)$")]
    private static partial Regex Id();

    public string Key => "traders";

    public string Tables => """
        if object_id('WorldTrader') is null create table WorldTrader (
            PlayerId int not null constraint FK_WorldTrader_Player references WorldPlayer on delete cascade, Who varchar(32) not null, Day int not null,
            Refused int not null, Done bit not null, Deals int not null, Binder nvarchar(max) not null, constraint PK_WorldTrader primary key (PlayerId, Who));
        """;

    sealed record Row(int Day, int Refused, bool Done, int Deals, string Binder)
    {
        public IReadOnlyList<TradeCard> Held => JsonSerializer.Deserialize<IReadOnlyList<TradeCard>>(Binder, WorldStore.Json);
    }

    public void Map(RouteGroupBuilder world)
    {
        var one = world.MapGroup("/players/{id:int}/traders/{town:int}/{spot}/{nth:int}");
        one.MapGet("", (int id, int town, string spot, int nth, int day) => View(id, $"{town}/{spot}/{nth}", day));
        one.MapPost("", (int id, int town, string spot, int nth, TradeOffer body) => Offer(id, $"{town}/{spot}/{nth}", body));
    }

    /// <summary>With the calendar put at another set there are other cards in their binders, unless they have traded already that day.</summary>
    public void With(Work w, Deed deed)
    {
        if (deed.Kind == "turned")
            w.Execute("update WorldTrader set Day = -1 where PlayerId = @Player and Done = 0 and Refused = 0", new { deed.Player });
    }

    static (int Town, string Spot, int Nth) Need(string who) => Id().Match(who ?? "") is { Success: true } x && (x.Groups[2].Value == "store" || int.Parse(x.Groups[3].Value) <= 4)
        ? (int.Parse(x.Groups[1].Value), x.Groups[2].Value, int.Parse(x.Groups[3].Value)) : throw new RefusedException("There is nobody there who wants to trade.");

    /// <summary>What one of them is like, the same each time. Whoever sits in a hall is after cards for the deck they play there.</summary>
    public TradeMind Mind(int seed, string who, int released)
    {
        var (town, spot, nth) = Need(who);
        var luck = new Random(unchecked(seed * 7919 + town * 104729 + nth * 15485863 + (spot == "hall" ? 1299709 : 611953)) & int.MaxValue);
        luck.Next();
        var nature = Natures[luck.Next(100) switch { < 36 => 0, < 64 => 1, _ => 2 }];
        var (share, taste) = (luck.Next(nature.Least, nature.Most + 1), Tastes[luck.Next(Tastes.Count)]);
        return new(nature, share, spot == "hall" ? Plays(HallPlayers.In(town, nth), released) : taste);
    }

    /// <summary>What goes into a deck: cards of its colors and of no other.</summary>
    Taste Plays(Waylayer player, int released)
    {
        var plays = player.At(released).Deck.Select(x => pool.Card(x.Name)).Where(x => x is not null).SelectMany(x => x.Colors).ToHashSet();
        return new($"{string.Join(" and ", Colors.Where(x => plays.Contains(x.Letter)).Select(x => x.Word))} cards", x => x.Colors.Count > 0 && x.Colors.All(plays.Contains));
    }

    static Row Find(Work w, int player, string who) => w.Single<Row>("select Day, Refused, Done, Deals, Binder from WorldTrader with (updlock, holdlock) where PlayerId = @player and Who = @who", new { player, who });

    /// <summary>Looks into somebody's binder. On a new day there are other cards in it.</summary>
    public TraderView View(int player, string who, int day)
    {
        var (town, spot, _) = Need(who);
        var seed = (store.Player(player) ?? throw new RefusedException("There is no such game.")).Seed;
        return store.Together(w =>
        {
            var mind = Mind(seed, who, w.Released(player));
            var row = Find(w, player, who);
            if (row is null || row.Day < day)
            {
                if (w.Scalar<int>("select count(*) from WorldTrader where PlayerId = @player and Day = @day and Who like @place", new { player, day, place = $"{town}/{spot}/%" }) >= MostPlace)
                    throw new RefusedException("They don\u2019t want to trade today.");
                var binder = JsonSerializer.Serialize(Draw(Random.Shared, mind.Taste, w.Released(player), Deck(w, player)), WorldStore.Json);
                w.Execute(row is null ? "insert WorldTrader (PlayerId, Who, Day, Refused, Done, Deals, Binder) values (@player, @who, @day, 0, 0, 0, @binder)"
                    : "update WorldTrader set Day = @day, Refused = 0, Done = 0, Binder = @binder where PlayerId = @player and Who = @who", new { player, who, day, binder });
                row = Find(w, player, who);
            }
            return Show(w, player, who, mind, row);
        });
    }

    TraderView Show(Work w, int player, string who, TradeMind mind, Row row)
    {
        var held = row.Held;
        var spare = Spare(w, player);
        return new(who, mind.Nature.Key, mind.Taste.Words, row.Done, mind.Nature.Patience - row.Refused, row.Deals, [.. held.Select(x => new TradeCardView(x.Id, x.Name, x.Set, x.Foil, x.Wear, Condition.Of(x.Wear).Name, Worth(x)))],
            [.. w.Copies(player, hold: false).Where(x => !x.Stored && Likes(mind.Taste, x.Name)).Select(x => x.Id)], row.Done || row.Refused > 0 ? null : Pitch(mind, held, spare));
    }

    /// <summary>The colors the player's deck is mostly of, one or two.</summary>
    HashSet<string> Deck(Work w, int player) =>
        [.. w.Query<string>("select c.Name from WorldDeckCard c join WorldPlayer p on p.DeckId = c.DeckId where p.PlayerId = @player and c.Section = 0", new { player })
            .SelectMany(x => pool.Card(x)?.Colors ?? []).CountBy(x => x).OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Take(2).Select(x => x.Key)];

    /// <summary>
    /// What is in a binder: nothing they are after themselves. Two of the cards would go into the player's deck, if its colors are known, or
    /// there would be little to trade for.
    /// </summary>
    public IReadOnlyList<TradeCard> Draw(Random chance, Taste taste, int released, IReadOnlySet<string> deck = null)
    {
        var dearest = released < 3 ? DearestEarly : Dearest;
        var shown = new List<TradeCard>();
        for (var n = 0; n < Shown; n++)
        {
            var rarity = n is 0 or 5 or 6 ? 1 : n is 1 or 7 ? 2 : chance.Next(2);
            CardValue One(bool fits) => market.Draw(chance, rarity, released, x => x.Price >= Trifle && x.Price <= dearest && shown.All(s => s.Name != x.Name) && !Likes(taste, x.Name)
                && (!fits || pool.Card(x.Name) is { Colors.Count: > 0 } c && c.Colors.All(deck.Contains)));
            // There are none for a deck of the very color they are after themselves: then it is any other.
            if (((n < 2 && deck is { Count: > 0 } ? One(true) : null) ?? One(false)) is not { } card)
                continue;
            shown.Add(new(n, card.Name, store.Printings.Any(chance, card.Name, released), Condition.IsFoil(chance), chance.NextDouble() < Condition.UsedChance ? Condition.Worn(chance, "used") : 0));
        }
        return shown;
    }

    bool Likes(Taste taste, string name) => pool.Card(name) is { } x && taste.Likes(x);
    public int Worth(TradeCard x) => market.Worth(x.Name, x.Wear, x.Foil);
    /// <summary>What a copy of the player's counts for with somebody.</summary>
    public int Counts(Taste taste, Copy x) => market.Seems(x) * (Likes(taste, x.Name) ? Liked : Other) / 100;
    /// <summary>What must be laid down for cards of theirs.</summary>
    public static int Needs(int worth, int share) => Math.Max(1, (worth * share + 99) / 100);

    /// <summary>The copies no deck of the player's needs, which are all that anybody asks for. Of each card the best stay with the player.</summary>
    static IReadOnlyList<Copy> Spare(Work w, int player)
    {
        var used = w.Query<(string Name, int Count)>("select Name, max(Count) from (select c.Name, c.DeckId, sum(c.Count) Count from WorldDeckCard c join WorldDeck d on d.DeckId = c.DeckId where d.PlayerId = @player group by c.Name, c.DeckId) x group by Name", new { player }).ToDictionary(x => x.Name, x => x.Count);
        return [.. w.Copies(player, hold: false).Where(x => !x.Stored && !x.Fake && !Starters.IsFree(x.Name)).GroupBy(x => x.Name).SelectMany(p => p.OrderBy(x => x.Foil).ThenByDescending(x => x.Wear).ThenBy(x => x.Id).Take(Math.Max(0, p.Count() - used.GetValueOrDefault(p.Key))))];
    }

    /// <summary>
    /// What they would suggest: a card of theirs for one or two of the player's that they are after, as near as can be to what they ask for to begin with. Among
    /// several that are about right it is the dearest, and if nothing is near, they suggest nothing.
    /// </summary>
    public TradePiles Pitch(TradeMind mind, IReadOnlyList<TradeCard> binder, IReadOnlyList<Copy> spare)
    {
        var asks = Math.Max(mind.Nature.Opens, mind.Share + 1);
        var liked = spare.Where(x => Likes(mind.Taste, x.Name)).Select(x => (x.Id, x.Name, Counts: Counts(mind.Taste, x))).Where(x => x.Counts > 1).DistinctBy(x => (x.Name, x.Counts)).OrderByDescending(x => x.Counts).Take(40).ToList();
        var piles = liked.Select(x => (Ids: new[] { x.Id }, x.Counts)).Concat(liked.SelectMany((x, i) => liked.Skip(i + 1).Select(y => (Ids: new[] { x.Id, y.Id }, Counts: x.Counts + y.Counts)))).ToList();
        var fits = from card in binder let worth = Worth(card) from pile in piles
                   where pile.Counts >= Needs(worth, mind.Share)
                   let off = Math.Abs(Math.Log(pile.Counts * 100.0 / (worth * asks))) where off < 0.3
                   select (card.Id, pile.Ids, Worth: worth, Off: off);
        var all = fits.OrderBy(x => x.Off > 0.1).ThenByDescending(x => x.Off > 0.1 ? -x.Off : x.Worth).ThenBy(x => x.Ids.Length).ThenBy(x => x.Off).ThenBy(x => x.Id).ThenBy(x => x.Ids[0]);
        return all.FirstOrDefault() is { Ids: { } ids } best ? new([best.Id], ids) : null;
    }

    /// <summary>What they say to an offer that counts for so much and would have to come to so much.</summary>
    public static string Weigh(int counts, int needs) => counts >= needs ? "deal" : counts * 100 >= needs * 88 ? "close" : counts * 100 >= needs * 60 ? "short" : "far";

    public TradeAnswer Offer(int player, string who, TradeOffer offer)
    {
        Need(who);
        var seed = (store.Player(player) ?? throw new RefusedException("There is no such game.")).Seed;
        var (trader, said, add, drop, got) = store.Together<(TraderView, string, int?, int?, IReadOnlyList<int>)>(w =>
        {
            var row = Find(w, player, who) ?? throw new RefusedException("You haven\u2019t looked at this binder yet.");
            var mind = Mind(seed, who, w.Released(player));
            if (row.Done)
                throw new RefusedException("That was all the trading for today. Come back tomorrow.");
            var wanted = (offer.Theirs ?? []).Distinct().ToList();
            var held = row.Held;
            var theirs = held.IntersectBy(wanted, x => x.Id).ToList();
            if (theirs.Count == 0 || theirs.Count != wanted.Count)
                throw new RefusedException("That one isn\u2019t in the binder anymore.");
            if (theirs.Count > MostTheirs)
                throw new RefusedException("Three of my cards at the most, please.");
            if ((offer.Yours ?? []).Count == 0)
                throw new RefusedException("I trade cards for cards. What do I get for it?");
            if (offer.Yours.Distinct().Count() > MostYours)
                throw new RefusedException("Four of your cards at the most, please.");
            var given = Receipts.Offered(w, player, offer.Yours, "One of those cards is a fake. I can\u2019t take it, sorry.");
            var (counts, needs) = (given.Sum(x => Counts(mind.Taste, x)), Needs(theirs.Sum(Worth), mind.Share));
            var weighed = Weigh(counts, needs);
            if (weighed != "deal")
            {
                var gone = row.Refused + 1 >= mind.Nature.Patience;
                w.Execute("update WorldTrader set Refused += 1, Done = @gone where PlayerId = @player and Who = @who", new { player, who, gone });
                // One more card would do. Whoever is shrewd asks for a better one than that.
                var rest = given.Count >= MostYours ? [] : Spare(w, player).ExceptBy(given.Select(x => x.Id), x => x.Id).Select(x => (x.Id, Counts: Counts(mind.Taste, x))).Where(x => counts + x.Counts >= needs).OrderBy(x => x.Counts).ThenBy(x => x.Id).ToList();
                var more = mind.Nature.Key == "shrewd" ? rest.Where(x => counts + x.Counts >= needs * 115 / 100).Concat(rest) : rest;
                return (Show(w, player, who, mind, Find(w, player, who)), gone ? "gone" : weighed, gone || weighed == "far" ? null : more.Select(x => (int?)x.Id).FirstOrDefault(), null, null);
            }
            // Those who aren't shrewd don't let anybody give a card away for nothing.
            if (mind.Nature.Key != "shrewd" && given.Count > 1 && given.MinBy(x => Counts(mind.Taste, x)) is { } least && counts - Counts(mind.Taste, least) is var enough && enough >= needs && counts * 100 >= needs * 125)
                return (Show(w, player, who, mind, row), "much", null, least.Id, null);
            foreach (var x in given)
                w.Take(player, x.Id, "swapped");
            var name = offer.Name?.Trim() is { Length: > 0 } called ? called[..Math.Min(called.Length, 60)] : "somebody";
            var worth = theirs.Sum(Worth);
            var ids = new List<int>();
            foreach (var x in theirs)
            {
                var copy = w.Gain(player, new NewCopy(x.Name, "swapped", name, x.Set, x.Foil, x.Wear));
                Receipts.Pass(w, player, given, copy, market.Worth, (decimal)Worth(x) / worth);
                ids.Add(copy);
            }
            w.Deed(player, "swapped", theirs[0].Name, 1, new { who, got = theirs.Select(x => x.Name), gave = given.Select(x => x.Name) });
            w.Execute("update WorldTrader set Done = 1, Deals += 1, Binder = @binder where PlayerId = @player and Who = @who", new { player, who, binder = JsonSerializer.Serialize(held.ExceptBy(wanted, x => x.Id), WorldStore.Json) });
            return (Show(w, player, who, mind, Find(w, player, who)), "deal", null, null, ids);
        });
        return new(game.Now(player), trader, said, add, drop, got);
    }
}
