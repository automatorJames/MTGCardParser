using System.Text.Json;
using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

/// <summary>What a town may hang on its board, and what a card must be to be taken for a collection. Chance comes from the caller.</summary>
public sealed class BountyBoards(ICalendar calendar, Printings printings, Market market, CardPool pool, CardCatalog catalog)
{
    public const string Hunt = "hunt", Fetch = "fetch", Collect = "collect";
    /// <summary>What is paid for cards that are sought, in hundredths of their worth: more than any store gives (<see cref="Terms.Best"/>), and less than any asks for one.</summary>
    public const int Share = 80;
    static readonly string[] Kinds = [Hunt, Fetch, Collect];
    static readonly string[] Places = ["dungeon", "house", "wreck", "courier", "castle"];
    static readonly (string Letter, string Word)[] Colors = [("W", "white"), ("U", "blue"), ("B", "black"), ("R", "red"), ("G", "green")];

    /// <summary>How often a bounty is made up although there are written ones left.</summary>
    const double Made = 0.12;

    /// <summary>The lands without a color, where whatever roams anywhere may be hunted from a town.</summary>
    static bool Anyones(int land) => land >= 5;

    static BountyBook Book => BountyBook.Book;

    /// <summary>
    /// Three bounties, one of each kind, out of what is out and hasn't been had: <paramref name="gone"/> are the ids of those done, held or
    /// hanging elsewhere, and <paramref name="done"/> those of them that were done, whose lost things may be lost again. A creature hunted
    /// from a town is one of its land.
    /// </summary>
    public IReadOnlyList<Posted> Draw(Random chance, int land, int released, IReadOnlySet<string> gone, IReadOnlySet<string> done) => [.. Kinds.Select(kind =>
    {
        var left = Book.Written.Where(x => x.Kind == kind && x.From <= released && !gone.Contains(x.Id) && (kind != Hunt || AtHome(Book.Of(x.Creature), land))).ToList();
        var made = left.Count == 0 || chance.NextDouble() < Made ? Make(chance, kind, land, released, done) : null;
        var bounty = made ?? (left.Count > 0 ? left[chance.Next(left.Count)] : null);
        return bounty is null ? null : new Posted(made is null ? bounty.Id : $"{bounty.Id}-{Guid.NewGuid().ToString("N")[..8]}", bounty, Sought(Settle(chance, bounty.Reward, released), bounty));
    }).Where(x => x is not null)];

    static bool AtHome(Creature x, int land) => x is not null && (Anyones(land) || x.Home.Contains(land));

    /// <summary>Pinned up before cards were paid for by their worth, it is paid like the others.</summary>
    public static BountyPrize Sought(BountyPrize prize, Bounty bounty) => bounty.Kind == Collect ? prize with { Share = Share } : prize;

    /// <summary>Settles on the very card and pack a reward is to be.</summary>
    public BountyPrize Settle(Random chance, BountyReward reward, int released)
    {
        var prize = new BountyPrize(reward.Coins);
        if (reward.Card is not null && market.Draw(chance, reward.Card == "rare" ? 2 : 1, released) is { } card)
            prize = prize with { Card = card.Name, Set = printings.Any(chance, card.Name, released), Foil = Condition.IsFoil(chance) };
        if (reward.Pack > 0 && calendar.Sets[chance.Next(Math.Min(released, calendar.Sets.Count - 1) + 1)] is var set)
            prize = prize with { Pack = set.Code, PackName = set.Name };
        return prize;
    }

    static T Pick<T>(Random chance, IReadOnlyList<T> from) => from[chance.Next(from.Count)];
    static string Capital(string x) => char.ToUpper(x[0]) + x[1..];

    /// <summary>Makes one that nobody has written, or null if there is nothing to make it of.</summary>
    Bounty Make(Random chance, string kind, int land, int released, IReadOnlySet<string> done) => kind switch
    {
        Hunt => MakeHunt(chance, land, released),
        Fetch => LoseAgain(chance, done),
        _ => MakeCollection(chance, released),
    };

    static Bounty MakeHunt(Random chance, int land, int released)
    {
        var all = Book.Creatures.Where(x => x.From <= released && AtHome(x, land)).ToList();
        if (all.Count == 0)
            return null;
        var (creature, mark, name) = (Pick(chance, all), Pick(chance, [.. Book.MadeHunts.Keys]), Pick(chance, Book.Names));
        var words = Book.MadeHunts[mark];
        // The tiny are a little weaker than they were, and the giant a little stronger.
        var strength = Math.Clamp(creature.Strength + mark switch { "giant" => 1, "tiny" => -1, _ => 0 }, 1, 5);
        return new Bounty
        {
            Id = "made-hunt", Kind = Hunt, From = creature.From, Creature = creature.Name, Name = name, Title = Pick(chance, words.Titles), Mark = mark, Strength = strength, Giver = Pick(chance, Book.Givers),
            Notice = Capital(Pick(chance, words.Notices).Replace("{creature}", creature.Name).Replace("{name}", name)),
            Greet = Pick(chance, words.Greet), Beaten = Pick(chance, words.Beaten), Thanks = Pick(chance, words.Thanks),
            Reward = strength switch { 1 => new(35), 2 => new(55), 3 => new(85, "uncommon"), 4 => new(120, "uncommon"), _ => new(160, "rare") },
        };
    }

    static Bounty LoseAgain(Random chance, IReadOnlySet<string> done)
    {
        var all = Book.Written.Where(x => x.Kind == Fetch && done.Contains(x.Id)).ToList();
        if (all.Count == 0)
            return null;
        var (was, again) = (Pick(chance, all), Book.LostAgain);
        var thing = was.Name.StartsWith("The ") || was.Name.StartsWith("A ") ? char.ToLower(was.Name[0]) + was.Name[1..] : was.Name;
        return was with
        {
            Id = "made-" + was.Id, Name = again.Name.Replace("{thing}", was.Name), Where = Pick(chance, Places),
            Notice = Pick(chance, again.Notices).Replace("{thing}", thing), Found = Pick(chance, again.Found), Thanks = Pick(chance, again.Thanks),
            Reward = was.Reward with { Coins = was.Reward.Coins * 3 / 4, Card = null, Pack = 0 },
        };
    }

    Bounty MakeCollection(Random chance, int released)
    {
        var (asked, color) = (Pick(chance, Book.MadeCollections), Pick(chance, Colors));
        var x = asked.Wants;
        return new Bounty
        {
            Id = "made-collect", Kind = Collect, Name = asked.Name.Replace("{color}", Capital(color.Word)), Giver = Pick(chance, Book.Givers), Notice = asked.Notice.Replace("{color}", color.Word), Thanks = asked.Thanks,
            Wants = new Wants(x.Count, Color: x.AnyColor ? color.Letter : null, Type: x.Type, Rarity: x.Rarity, Different: x.Different), Reward = new(asked.Coins, asked.Card),
        };
    }

    /// <summary>Whether a copy will do. Fakes won't, nor what was left at an inn, which isn't at hand.</summary>
    public bool Fits(Wants wants, Copy copy)
    {
        if (copy.Fake || copy.Stored)
            return false;
        if (wants.Card is not null)
            return copy.Name == wants.Card;
        if (pool.Card(copy.Name) is not { } card)
            return false;
        // How rare it was in the set the copy is from, if that is one of the game's.
        var rarity = (calendar as Calendar)?.RarityIn(card.Name, copy.Set) switch { 0 => "common", 1 => "uncommon", 2 => "rare", _ => card.Rarity };
        return (wants.Color is null || card.Colors.Contains(wants.Color)) && (wants.Type is null || card.Types.Contains(wants.Type)) && (wants.Subtype is null || Subtypes(card).Contains(wants.Subtype))
            && (wants.Rarity is null || wants.Rarity == rarity) && (wants.NameHas is null || card.Name.Contains(wants.NameHas, StringComparison.OrdinalIgnoreCase)) && (wants.Artist is null || Artist(card.Name) == wants.Artist);
    }

    static IEnumerable<string> Subtypes(PoolCard card) => card.TypeLine.Split("//").SelectMany(x => x.Split('\u2014').Skip(1)).SelectMany(x => x.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    string Artist(string card) => catalog.Lookup([card]).TryGetValue(card, out var entry) && entry.GetProperty("faces")[0].TryGetProperty("artist", out var artist) ? artist.GetString() : null;

    /// <summary>Which of these copies, handed over together, are what is asked for: refuses if they aren't.</summary>
    public void Check(Wants wants, IReadOnlyList<Copy> copies)
    {
        if (copies.Count != wants.Count)
            throw new RefusedException($"They asked for {wants.Count}, not {copies.Count}.");
        if (copies.FirstOrDefault(x => !Fits(wants, x)) is { } wrong)
            throw new RefusedException($"{wrong.Name} isn\u2019t what they asked for.");
        if (wants.Different && copies.Select(x => x.Name).Distinct().Count() < copies.Count)
            throw new RefusedException("They asked for different ones.");
    }
}
