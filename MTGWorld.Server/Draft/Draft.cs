using System.Text.Json.Serialization;
using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>A place at the draft table: seat 0 is the player's, whose name is null.</summary>
public sealed class DraftSeat
{
    public string Name { get; set; }
    public List<PackCard> Pool { get; set; } = [];
    public List<DeckEntry> Deck { get; set; }
    /// <summary>How they liked the pack they last picked from, 0 to 3.</summary>
    public int Mood { get; set; } = 2;

    [JsonIgnore] public Townsperson Who => Drafters.Person(Name);
}

/// <summary>
/// A draft for eight and the tournament after it, as it stands. It is whole between any two picks: saved as json, and
/// gone on with from there, by the same chance as if it had never been put away.
///
/// The phases: "picking"; "building", while the player makes a deck; "playing", three rounds in which everyone plays, the
/// winners for the places above and the losers for those below; and "over".
/// </summary>
public sealed class Draft : Bracket
{
    public Draft() => Phase = "picking";

    public string Town { get; set; }
    public string Set { get; set; }
    /// <summary>Which of the packs, and which pick of it, both from 0.</summary>
    public int Round { get; set; }
    public int Pick { get; set; }
    public List<DraftSeat> Table { get; set; } = [];
    public List<IReadOnlyList<PackCard>> Hands { get; set; } = [];
    /// <summary>The packs still to be opened: by round, then seat.</summary>
    public List<List<IReadOnlyList<PackCard>>> Sealed { get; set; } = [];
    /// <summary>What it cost to sit down, and whether the prize for the place has been handed over.</summary>
    public int Fee { get; set; }
    public bool Paid { get; set; }
    /// <summary>Whether the cards are the shop's, and whether the player has chosen those they keep.</summary>
    public bool Lent { get; set; }
    public bool Kept { get; set; }
    /// <summary>How the packs for the best are shared out, of a draft whose packs were bought (<see cref="Prize.Splits"/>). Null is one from before there was a choice.</summary>
    public string Split { get; set; }
    /// <summary>A draft begun from the menu, which is in no game: it costs nothing, and there is nothing to win by it but the draft.</summary>
    public bool Practice { get; set; }
    /// <summary>Which cards of their pool the player has laid aside, by their places in it.</summary>
    public List<int> Aside { get; set; } = [];
    /// <summary>Whether the cards of a draft that was paid for have been handed over. Null is a draft from before they were kept back until the first match.</summary>
    public bool? Given { get; set; }
    /// <summary>What of the pool the player may keep who goes now: all of it, or before their first match what they took in the first round.</summary>
    [JsonIgnore] public IReadOnlyList<PackCard> Earned => Played ? Table[0].Pool : [.. Table[0].Pool.Take(First)];
    /// <summary>How many cards everyone picks in the first round.</summary>
    public int First { get; set; }

    public static Draft Begin(Mix mix, string town, int games, int seed)
    {
        var chance = new Random(seed);
        var draft = new Draft { Town = town, Set = mix.Set.Code, Games = games, Seed = seed, Given = false, First = mix.Packs[0].Sum(x => x.Size) };
        draft.Table = [new(), .. Drafters.Company(chance).Select(x => new DraftSeat { Name = x.Name })];
        draft.Sealed = [.. mix.Packs.Select(x => Enumerable.Range(0, Seats).Select(_ => (IReadOnlyList<PackCard>)[.. x.SelectMany(p => Pack.Open(p, chance))]).ToList())];
        draft.Deal();
        return draft;
    }

    void Deal()
    {
        Hands = Sealed[0];
        Sealed.RemoveAt(0);
    }

    /// <summary>Packs go to the left first, then to the right, and so on.</summary>
    [JsonIgnore] public bool Left => Round % 2 == 0;

    /// <summary>The player takes a card, and so does everyone else, and the packs go round. After the last the seven build their decks.</summary>
    public void Take(string name, Ratings ratings)
    {
        if (Phase != "picking")
            throw new RefusedException("The picking is over.");
        var at = Hands[0].ToList().FindIndex(x => x.Name == name);
        if (at < 0)
            throw new RefusedException("That card isn\u2019t in this pack.");
        for (var seat = 0; seat < Seats; seat++)
        {
            var hand = Hands[seat];
            var who = Table[seat];
            // Each pick has a chance of its own, so that a draft put away goes on as it would have.
            var index = seat == 0 ? at : Drafters.Choose(hand, who.Pool, who.Who, ratings, new Random(HashOf(Seed, Round, Pick, seat)));
            // Late in a pack nobody hopes for much.
            who.Mood = (ratings.Of(hand[index].Name).Score + 0.14 * Pick) switch { >= 6.4 => 3, >= 5 => 2, >= 3.6 => 1, _ => 0 };
            who.Pool.Add(hand[index]);
            Hands[seat] = [.. hand.Where((_, i) => i != index)];
        }
        Hands = [.. Enumerable.Range(0, Seats).Select(x => Hands[(x + (Left ? Seats - 1 : 1)) % Seats])];
        Pick++;
        if (Hands[0].Count > 0)
            return;
        (Pick, Round) = (0, Round + 1);
        if (Sealed.Count > 0)
        {
            Deal();
            return;
        }
        Hands = [];
        Round--;
        Phase = "building";
        foreach (var who in Table.Skip(1))
            who.Deck = [.. Drafters.Build([.. who.Pool.Select(x => x.Name)], ratings)];
    }

    /// <summary>What is wrong with a deck made of the player's pool and basic lands, in words; or null.</summary>
    public string Refuses(IReadOnlyList<DeckEntry> deck)
    {
        if (deck is null || deck.Any(x => x.Count < 0) || deck.Sum(x => (long)x.Count) < Drafters.DeckSize)
            return $"A deck here has {Drafters.DeckSize} cards at the least.";
        if (deck.Sum(x => (long)x.Count) > 100)
            return "That is too many cards for one deck.";
        foreach (var x in deck.GroupBy(x => x.Name))
            if (!Starters.Basics.Contains(x.Key) && x.Sum(c => c.Count) > Table[0].Pool.Count(c => c.Name == x.Key))
                return $"You didn\u2019t draft that many of {x.Key}.";
        return null;
    }

    /// <summary>What the player drafted and leaves out of the deck, and basic lands, to be changed for others between games: those cost nothing here.</summary>
    public IReadOnlyList<DeckEntry> Side()
    {
        var pool = Table[0].Pool.GroupBy(x => x.Name).ToDictionary(x => x.Key, x => x.Count());
        foreach (var x in Table[0].Deck ?? [])
            if (pool.ContainsKey(x.Name))
                pool[x.Name] -= x.Count;
        return [.. pool.Where(x => x.Value > 0).Select(x => new DeckEntry(x.Key, x.Value)), .. Starters.Basics.Select(x => new DeckEntry(x, 9))];
    }

    /// <summary>The player's deck is in: the first round is called, everyone against whoever sat across.</summary>
    public void Start(IReadOnlyList<DeckEntry> deck)
    {
        if (Refuses(deck) is { } why)
            throw new RefusedException(why);
        Table[0].Deck = [.. deck.Where(x => x.Count > 0).GroupBy(x => x.Name).Select(x => new DeckEntry(x.Key, x.Sum(c => c.Count)))];
        if (Rounds.Count > 0)
            return;
        Call();
    }

    protected override string NameOf(int seat) => Table[seat].Name;

    public override void Leave()
    {
        base.Leave();
        (Hands, Sealed) = ([], []);
    }

    /// <summary>How many cards one keeps of a pool that was lent.</summary>
    public const int Keeps = 3;

    /// <summary>What the player gets for a place in this draft.</summary>
    public Prize PrizeFor(int place) => Lent ? Prize.Lent(place, Fee) : Split is null ? Prize.For(place, Fee, Pack.IsSmall(Set)) : Prize.Of(Split, place, Pack.IsSmall(Set));

    /// <summary>What the player lays aside of what they have picked, by their places in the pool: the seven don't know, and it costs nothing. The deck is begun from the rest.</summary>
    public void LayAside(IReadOnlyList<int> cards)
    {
        if (Phase is not ("picking" or "building"))
            throw new RefusedException("The deck is handed in already.");
        if (cards is null || cards.Any(x => x < 0 || x >= Table[0].Pool.Count))
            throw new RefusedException("You haven\u2019t picked that.");
        Aside = [.. cards.Distinct().Order()];
    }

    /// <summary>Whether the player has cards of a lent pool still to choose.</summary>
    [JsonIgnore] public bool Choosing => Lent && !Kept && Place is not null;

    /// <summary>What they owe for the cards they would keep, by their places in the pool: for each what it is worth beyond what their place is good for.</summary>
    public int Owed(IReadOnlyList<int> cards, Market market)
    {
        if (!Choosing)
            throw new RefusedException("There is nothing to choose just now.");
        if (cards is null || cards.Count > Keeps || cards.Distinct().Count() < cards.Count || cards.Any(x => x < 0 || x >= Table[0].Pool.Count))
            throw new RefusedException($"{Keeps} cards of your own pool, no more.");
        return cards.Sum(x => Math.Max(0, Worth(Table[0].Pool[x], market) - PrizeFor(Place.Value).Free));
    }

    public static int Worth(PackCard card, Market market) => market.Worth(card.Name, 0, card.Foil);

    public static Draft Load(string text) => Load<Draft>(text);
}

/// <summary>
/// What a place is worth: packs of the set that was drafted, and coins. Where the cards were lent, <see cref="Free"/> is what each
/// of those one keeps may be worth to cost nothing.
/// </summary>
public sealed record Prize(int Place, int Packs, int Coins, string Words, int Free = 0)
{
    /// <param name="fee">What it cost to sit down, which the coins go by.</param>
    /// <param name="small">Whether the packs are eights: then there are twice as many.</param>
    public static Prize For(int place, int fee, bool small = false) => small ? For(place, fee) with { Packs = 2 * For(place, fee).Packs } : place switch
    {
        1 => new(1, 4, Coin(fee, 0.6), "First place! The whole town will hear about it."),
        2 => new(2, 3, Coin(fee, 0.35), "Second place. Only one player did better."),
        3 or 4 => new(place, 2, Coin(fee, 0.2), "A respectable finish."),
        5 or 6 => new(place, 1, 0, "In the middle. A pack to take home."),
        7 => new(7, 0, Coin(fee, 0.07), "Second to last. Somebody did worse."),
        _ => new(8, 0, 5, "Last place, and a coin or two so that you\u2019ll come back."),
    };

    /// <summary>The two ways the packs are shared out where one buys one's own, by what the first places get: nobody else gets anything.</summary>
    public static readonly IReadOnlyList<string> Splits = ["8-4", "4-3-2-2"];

    /// <param name="small">Whether the packs are eights: then there are twice as many.</param>
    public static Prize Of(string split, int place, bool small = false)
    {
        var packs = split.Split('-').Select(int.Parse).ElementAtOrDefault(place - 1) * (small ? 2 : 1);
        return new(place, packs, 0, place switch
        {
            <= 2 => For(place, 0).Words,
            3 or 4 when packs > 0 => "A respectable finish.",
            3 or 4 => "A respectable finish, but the packs go to the first two.",
            8 => "Last place. The cards you drafted are yours all the same.",
            _ => "No packs this time. The cards you drafted are yours all the same.",
        });
    }

    /// <summary>
    /// The prizes of a draft with lent cards. Whoever wins nothing keeps cards worth a little more than they paid to sit down, and would get
    /// less for them in any store: three times two fifths.
    /// </summary>
    public static Prize Lent(int place, int fee) => For(place, fee) with
    {
        Packs = place switch { 1 => 2, 2 => 1, _ => 0 },
        Coins = place switch { 1 => 200, 2 => 100, 3 or 4 => 60, 5 or 6 => 30, 7 => 15, _ => 5 },
        Free = place switch { 1 => 400, 2 => 250, 3 or 4 => 150, 5 or 6 => 100, _ => fee * 2 / 5 },
        Words = place is 5 or 6 ? "Somewhere in the middle." : For(place, fee).Words,
    };

    static int Coin(int fee, double part) => Math.Max(5, (int)Math.Round(fee * part / 5) * 5);
}
