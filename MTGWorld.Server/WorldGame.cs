using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>A saved game in the list of them.</summary>
public sealed record PlayerSummary(int Id, int Color, int Seed, int Coins, int Cards, int Worth, DateTime Played);

/// <summary>
/// A game as it is opened: everything the player has. <see cref="Extras"/> are the cards that came with the deck, for a new
/// game only, and <see cref="Duel"/> the one they were in the middle of when they left.
/// </summary>
public sealed record PlayerView(int Id, int Color, int Seed, int Coins, int Worth, int? DeckId, IReadOnlyList<StockCard> Cards, IReadOnlyList<DeckView> Decks, IReadOnlyList<string> Extras = null, DuelView Duel = null);

public sealed record DeckView(int Id, string Name, string Notes, DateTime Modified, IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Sideboard, IReadOnlyList<string> Problems);

/// <summary>A shop as the player finds it. <see cref="Needs"/> is what their cards must come to before it shows them its case, when they don't.</summary>
public sealed record ShopView(int Id, int Grade, string Kind, IReadOnlyList<ShopCard> Cards, int MinutesLeft, int? Needs);

public sealed record ShopCard(string Name, int Count, int Price);

/// <summary>What was found, or nothing where it was found before; and what the player has now.</summary>
public sealed record FoundView(string Card, int Coins, PlayerView Player);

public sealed record TradeView(PlayerView Player, ShopView Shop);

/// <summary>The rules of having cards: beginning, finding, buying, selling and building decks of them.</summary>
public sealed class WorldGame(WorldStore store, Market market, CardPool pool)
{
    readonly Random _chance = Random.Shared;

    WorldPlayer Need(int id) => store.Player(id) ?? throw new RefusedException("There is no such game.");

    public IReadOnlyList<PlayerSummary> Players() => store.Players().Select(x =>
    {
        var cards = store.Cards(x.PlayerId);
        return new PlayerSummary(x.PlayerId, x.Color, x.Seed, x.Coins, cards.Sum(c => c.Count), market.Worth(cards), DateTime.SpecifyKind(x.Played, DateTimeKind.Utc));
    }).ToList();

    public PlayerView Begin(int color, int seed)
    {
        if (color is < 0 or > 4)
            throw new RefusedException("There is no such color.");
        var extras = market.Draw(_chance, Starters.Extras);
        return View(store.Begin(color, seed, Starters.Coins, Starters.Names[color], Starters.Deck(color), extras)) with { Extras = extras };
    }

    public PlayerView Open(int id)
    {
        store.Touch(id);
        return View(Need(id));
    }

    PlayerView View(WorldPlayer x)
    {
        var cards = store.Cards(x.PlayerId);
        return new(x.PlayerId, x.Color, x.Seed, x.Coins, market.Worth(cards), x.DeckId, cards, Decks(x.PlayerId, cards));
    }

    public IReadOnlyList<DeckView> Decks(int id) => Decks(id, store.Cards(id));

    IReadOnlyList<DeckView> Decks(int id, IReadOnlyList<StockCard> cards)
    {
        var owned = cards.ToDictionary(x => x.Name, x => x.Count);
        return store.Decks(id).Select(x => new DeckView(x.DeckId, x.Name, x.Notes, x.Modified, x.Main, x.Sideboard, Problems(x.Main, x.Sideboard, owned))).ToList();
    }

    /// <summary>What keeps a deck from being played: what would anywhere, and cards the player hasn't got.</summary>
    IReadOnlyList<string> Problems(IReadOnlyList<DeckEntry> main, IReadOnlyList<DeckEntry> side, Dictionary<string, int> owned) =>
    [
        .. pool.Problems(main, side),
        .. main.Concat(side).GroupBy(x => x.Name).Where(x => !Starters.IsFree(x.Key) && x.Sum(e => e.Count) > owned.GetValueOrDefault(x.Key))
            .Select(x => $"{x.Key}: {x.Sum(e => e.Count)} in the deck, and you have {owned.GetValueOrDefault(x.Key)}"),
    ];

    public object Save(int id, int? deck, DeckBody body)
    {
        Need(id);
        var name = body.Name?.Trim() is { Length: > 0 } given ? given[..Math.Min(given.Length, 200)] : "Untitled deck";
        var saved = store.Save(id, deck, name, body.Notes ?? "", body.Main ?? [], body.Sideboard ?? []);
        return Decks(id).First(x => x.Id == saved);
    }

    public FoundView Find(int id, Found found)
    {
        Need(id);
        var (card, coins) = market.Loot(_chance, Math.Clamp(found.Rarity, 0, 3));
        var had = !store.Find(id, found.Place is { Length: > 0 } place ? place[..Math.Min(place.Length, 64)] : null, card, coins);
        return new FoundView(had ? null : card, had ? 0 : coins, View(Need(id)));
    }

    /// <summary>
    /// The deck the player carries, as it can be played now: without the copies they no longer have, and made up to forty
    /// with the basic land it has most of. <c>Short</c> is how many lands that took. Null when they carry none.
    /// </summary>
    public (IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Sideboard, int Short, string Land)? Carried(int id)
    {
        var player = Need(id);
        if (store.Decks(id).FirstOrDefault(x => x.DeckId == player.DeckId) is not { } deck)
            return null;
        var left = store.Cards(id).ToDictionary(x => x.Name, x => Math.Min(x.Count, pool.Card(x.Name)?.Limit ?? int.MaxValue));
        List<DeckEntry> Have(IEnumerable<DeckEntry> entries)
        {
            var have = new List<DeckEntry>();
            foreach (var x in entries)
            {
                if (Starters.IsFree(x.Name)) { have.Add(x); continue; }
                var count = pool.Card(x.Name) is null ? 0 : Math.Min(x.Count, left.GetValueOrDefault(x.Name));
                if (count == 0)
                    continue;
                left[x.Name] -= count;
                have.Add(x with { Count = count });
            }
            return have;
        }
        var main = Have(deck.Main);
        var side = Have(deck.Sideboard);
        var lands = main.Where(x => Starters.IsFree(x.Name)).MaxBy(x => x.Count)?.Name ?? Starters.Basics[player.Color];
        var needs = Math.Max(0, Least - main.Sum(x => x.Count));
        if (needs > 0)
            main = [.. main.Where(x => x.Name != lands), new DeckEntry(lands, main.Where(x => x.Name == lands).Sum(x => x.Count) + needs)];
        return (main, side, needs, lands);
    }

    /// <summary>The fewest cards a duel is played with.</summary>
    public const int Least = 40;

    /// <summary>
    /// What a duel with one of the mobs is for: a card at random from the deck the player carries, and one from the mob's.
    /// Only cards the player really has can be lost.
    /// </summary>
    public (string Yours, string Theirs) Stakes(IReadOnlyList<DeckEntry> deck, Rival rival) => (Ante.Draw(_chance, deck), Ante.Draw(_chance, rival.Deck));

    public PlayerView Grant(int id)
    {
        Need(id);
        store.Grant(id, 500);
        return View(Need(id));
    }

    public ShopView Shop(int id, int shop, int grade)
    {
        Need(id);
        grade = Math.Clamp(grade, 0, Market.Grades.Length - 1);
        var kind = Market.Grades[grade];
        // The better case stays locked, but anyone may sell there.
        var needs = kind.Worth > 0 && market.Worth(store.Cards(id)) < kind.Worth ? kind.Worth : (int?)null;
        var (cards, stocked) = store.Shop(id, shop, grade, TimeSpan.FromMinutes(Market.RestockMinutes), () => market.Stock(_chance, grade));
        var left = (int)Math.Ceiling((stocked.AddMinutes(Market.RestockMinutes) - DateTime.UtcNow).TotalMinutes);
        return new ShopView(shop, grade, kind.Name, needs is null ? [.. cards.Where(x => market.Of(x.Name) is not null).Select(x => new ShopCard(x.Name, x.Count, Market.Asks(market.Of(x.Name))))] : [], Math.Max(1, left), needs);
    }

    public TradeView Buy(int id, int shop, Deal deal) => Trade(id, shop, deal, card =>
    {
        if (Shop(id, shop, store.Grade(id, shop) ?? 0).Needs is not null)
            throw new RefusedException("That case is locked.");
        Agree(deal, Market.Asks(card));
        store.Buy(id, shop, card.Name, Market.Asks(card));
    });

    public TradeView Sell(int id, int shop, Deal deal) => Trade(id, shop, deal, card =>
    {
        if (deal.Count < 1)
            throw new RefusedException("Sell how many?");
        Agree(deal, Market.Gives(card));
        store.Sell(id, shop, card.Name, deal.Count, Market.Gives(card));
    });

    TradeView Trade(int id, int shop, Deal deal, Action<CardValue> make)
    {
        Need(id);
        var grade = store.Grade(id, shop) ?? throw new RefusedException("There is no one here to trade with.");
        make(market.Of(deal.Name) ?? throw new RefusedException("No one here deals in that."));
        return new TradeView(View(Need(id)), Shop(id, shop, grade));
    }

    /// <summary>The price is the one the player saw, or there is no deal.</summary>
    static void Agree(Deal deal, int price)
    {
        if (deal.Price != price)
            throw new RefusedException("The price has changed. Have another look.");
    }
}
