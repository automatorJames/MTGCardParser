using System.Text.Json;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>A saved game in the list of them.</summary>
public sealed record PlayerSummary(int Id, int Color, int Seed, int Coins, int Cards, int Worth, DateTime Played);

/// <summary>
/// A game as it is opened: everything the player has. <see cref="Released"/> is the latest set that is out, by its place in the
/// order. <see cref="Parts"/> is what the modules have to say, by their keys. <see cref="State"/> is what the client keeps here, by
/// its keys, <see cref="Duel"/> the duel they were in the middle of when they left, and <see cref="Last"/> how the latest one that is over went, which
/// they may not have been there to see: all three only as a game is opened.
/// <see cref="Extras"/> are the cards that came with the deck, for a new game only. <see cref="Figure"/> is 0 for a man and 1 for a woman.
/// </summary>
public sealed record PlayerView(int Id, int Color, int Seed, int Coins, int Worth, int? DeckId, int Released, IReadOnlyList<Pile> Cards, IReadOnlyList<DeckView> Decks, Dictionary<string, object> Parts,
    IReadOnlyList<string> Extras = null, DuelView Duel = null, Dictionary<string, JsonElement> State = null, LastDuel Last = null, int Figure = 0);

/// <summary>A duel that is over: whom it was with by what the world knows them by (Actor.post there), if they are one of a kind, and the card that changed hands.</summary>
public sealed record LastDuel(int Id, string Post, bool? Won, string Card, string Foe);

/// <summary>All copies the player has of a card, the best first.</summary>
public sealed record Pile(string Name, int Count, IReadOnlyList<CopyView> Copies);

/// <summary>
/// One copy, as the client is told of it. <see cref="Worth"/> is what a shop would ask for it; it gives half. Nobody says that one is a
/// fake: its worth is a real one's, and <see cref="Flaw"/> only what is wrong with its picture, for whoever looks closely.
/// </summary>
public sealed record CopyView(int Id, string Set, bool Foil, string Flaw, int Wear, string Grade, int Worth, bool Stored, int Sleeve, int SleeveLeft, string How, string From, DateTime Got, int Played, int Won);

public sealed record DeckView(int Id, string Name, string Notes, DateTime Modified, IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Sideboard, IReadOnlyList<string> Problems);

/// <summary>A shop as the player finds it. <see cref="Needs"/> is what their cards must come to before it shows them its case, when they don't.</summary>
public sealed record ShopView(int Id, int Grade, string Kind, IReadOnlyList<ShopCard> Cards, int MinutesLeft, int? Needs, IReadOnlyList<SleeveView> Sleeves);

/// <summary>Copies on a shelf that are alike. <see cref="Id"/> is one of them, to be asked for by.</summary>
public sealed record ShopCard(int Id, string Name, int Count, int Price, string Set, bool Foil, int Wear, string Grade);

/// <summary>Sleeves for a whole deck, and how many duels they last.</summary>
public sealed record SleeveView(int Kind, string Name, int Price, int Duels);

/// <summary>What was found, or nothing where it was found before; and what the player has now.</summary>
public sealed record FoundView(string Card, int Coins, PlayerView Player, int? Copy = null);

public sealed record TradeView(PlayerView Player, ShopView Shop);

/// <summary>The rules of having cards: beginning, finding, and, in files of their own, trading them and building decks.</summary>
public sealed partial class WorldGame(WorldStore store, Market market, CardPool pool, Modules modules, Strays strays)
{
    readonly Random _chance = Random.Shared;

    WorldPlayer Need(int id) => store.Player(id) ?? throw new RefusedException("There is no such game.");

    public IReadOnlyList<PlayerSummary> Players(Visitor who) => store.Players(who).Select(x =>
    {
        PlayerSummary Of(int cards, int worth) => new(x.PlayerId, x.Color, x.Seed, x.Coins, cards, worth, DateTime.SpecifyKind(x.Played, DateTimeKind.Utc));
        if (x.Moved)
            return store.Copies(x.PlayerId) is var copies ? Of(copies.Count, market.Worth(copies)) : null;
        var cards = store.Counted(x.PlayerId);
        return Of(cards.Sum(c => c.Count), market.Worth(cards));
    }).ToList();

    /// <param name="who">Whose game it is to be: this computer's owner's, if nobody is named.</param>
    public PlayerView Begin(int color, int seed, Visitor who = null, int figure = 0)
    {
        if (color is < 0 or > 4)
            throw new RefusedException("There is no such color.");
        var deck = Starters.Deck(color);
        var extras = market.Draw(_chance, Starters.Extras, 0, Starters.Dearest);
        NewCopy Some(string name) => new(name, "starter", Set: store.Printings.Any(_chance, name, 0), Wear: Condition.Worn(_chance, "starter"));
        var cards = deck.SelectMany(x => Enumerable.Repeat(x.Name, x.Count)).Concat(extras).Where(x => !Starters.IsFree(x)).Select(Some).ToList();
        return View(store.Begin(color, seed, Starters.Coins, Starters.Names[color], deck, cards, who, figure == 1 ? 1 : 0)) with { Extras = extras, State = [] };
    }

    /// <summary>Has the player look like the other of the two.</summary>
    public PlayerView Dress(int id, int figure)
    {
        Need(id);
        store.Dress(id, figure == 1 ? 1 : 0);
        return Now(id);
    }

    /// <summary>Everything a player has, as they sit down to play.</summary>
    public PlayerView Open(int id)
    {
        store.Touch(id);
        return View(Need(id)) with { State = store.State(id), Last = Last(id) };
    }

    LastDuel Last(int id) => new Ledger(store).Latest(id, "duel", 1).FirstOrDefault() is { } x && x.Get<int?>("ante") is { } ante
        ? new(ante, Guardians.Named(x.Subject) is { } guardian ? $"guardian/{guardian.Key}" : x.Get<string>("place"), x.Get<bool?>("won"), x.Get<string>("card"), x.Get<string>("foe"))
        : null;

    PlayerView View(WorldPlayer x)
    {
        var copies = store.Copies(x.PlayerId);
        var piles = copies.GroupBy(c => c.Name).Select(c => new Pile(c.Key, c.Count(), [.. Best(c).Select(View)])).ToList();
        return new(x.PlayerId, x.Color, x.Seed, x.Coins, copies.Sum(market.Seems), x.DeckId, store.Released(x.PlayerId), piles, Decks(x.PlayerId, copies), modules.Parts(x.PlayerId), Figure: x.Figure);
    }

    CopyView View(Copy x) => new(x.Id, x.Set, x.Foil, x.Fake ? x.Flaw ?? Fakes.Make(new Random(x.Id), 0) : null, x.Wear, Condition.Of(x.Wear).Name, market.Seems(x), x.Stored, x.Sleeve, x.SleeveLeft, x.How, x.From, DateTime.SpecifyKind(x.Got, DateTimeKind.Utc), x.Played, x.Won);

    /// <summary>What the player has now, for a module to answer with after it has changed that.</summary>
    public PlayerView Now(int id) => View(Need(id));

    public FoundView Find(int id, Found found)
    {
        Need(id);
        var released = store.Released(id);
        var rarity = Math.Clamp(found.Rarity, 0, 3);
        var (card, coins) = market.Loot(_chance, rarity, released);
        // A dragon's hoard is what it is said to be; anything less leans towards what is missing in the album.
        var set = store.Printings.Any(_chance, card, released);
        if (rarity < 3 && store.Together(w => strays.Find(w, id, _chance, rarity, store.Printings)) is { } stray)
            (card, set) = (stray.Name, stray.Set);
        var place = found.Place is { Length: > 0 } there ? there[..Math.Min(there.Length, 64)] : null;
        // What the player is told of where they had it from. A place found once is a chest, or what a sleeper lay on; the rest are carried about.
        var from = found.Where?.Trim() is { Length: > 0 } where ? where : place is null ? "a courier" : place.StartsWith("den/") ? "a dragon\u2019s hoard" : "a chest";
        var copy = store.Find(id, place, new NewCopy(card, "found", from, set, Condition.IsFoil(_chance), Condition.Worn(_chance, "found")), coins);
        return new FoundView(copy is null ? null : card, copy is null ? 0 : coins, View(Need(id)), copy);
    }

    /// <summary>
    /// What a duel with one of the mobs is for: a card at random from the deck the player carries, and one from the mob's.
    /// Only cards the player really has can be lost.
    /// </summary>
    public (string Yours, string Theirs) Stakes(IReadOnlyList<DeckEntry> deck, Rival rival) => (Ante.Draw(_chance, deck), Ante.Draw(_chance, rival.Deck));

    /// <summary>The same, of the commons alone on either side where there are any.</summary>
    public (string Yours, string Theirs) SmallStakes(IReadOnlyList<DeckEntry> deck, Rival rival)
    {
        IReadOnlyList<DeckEntry> Commons(IReadOnlyList<DeckEntry> x) => x.Where(c => !Starters.IsFree(c.Name) && market.Of(c.Name) is { Rarity: 0 }).ToList() is { Count: > 0 } some ? some : x;
        return (Ante.Draw(_chance, Commons(deck)), Ante.Draw(_chance, Commons(rival.Deck)));
    }

    /// <summary>A card of a deck to be staked in place of that one: another, if there is one, and among the commons alone if those are what is played for.</summary>
    public string Another(IReadOnlyList<DeckEntry> deck, string instead, bool small)
    {
        IReadOnlyList<DeckEntry> others = [.. deck.Where(x => x.Name != instead)];
        if (small && others.Where(c => !Starters.IsFree(c.Name) && market.Of(c.Name) is { Rarity: 0 }).ToList() is { Count: > 0 } commons)
            others = commons;
        return others.Any(x => !Starters.IsFree(x.Name)) ? Ante.Draw(_chance, others) : instead;
    }

    /// <summary>Whether a card of the player's was staked by those: a deck without commons stakes any of its cards even so.</summary>
    public bool Small(string rival, string yours) => Young.Of(rival) is not null && market.Of(yours) is { Rarity: 0 };

    public PlayerView Grant(int id)
    {
        Need(id);
        store.Grant(id, 500);
        return View(Need(id));
    }

    /// <summary>Brings the next set out in a player's game.</summary>
    public PlayerView Release(int id)
    {
        Need(id);
        if (store.Together(w => w.Release(id)) is null)
            throw new RefusedException("Every set there is is out.");
        return View(Need(id));
    }
}
