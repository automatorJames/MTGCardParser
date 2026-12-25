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
    static readonly string[] Places = ["dungeon", "house", "wreck", "courier", "castle"], Marks = ["plain", "gold", "ghost", "giant", "tiny"];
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

    /// <summary>
    /// What hangs in a town by what goes on in the player's world: of each kind the first of the drafts that will do, those that are news before
    /// others, and no two with one cause if it can be helped. What is hanging already stays, but for what is <paramref name="over"/>, and
    /// what makes way for news. With no draft of a kind there is one of those there always are.
    /// </summary>
    public IReadOnlyList<Posted> Hang(Random chance, int land, int released, IReadOnlyList<Notice> drafts, IReadOnlyList<Posted> hanging, IReadOnlySet<string> gone, IReadOnlySet<string> done, IReadOnlySet<string> over)
    {
        var board = new List<Posted>();
        foreach (var kind in Kinds)
        {
            var was = hanging.FirstOrDefault(x => x.Bounty.Kind == kind);
            var good = drafts.Where(x => x?.Bounty?.Kind == kind && x.Id is { Length: > 0 and <= 120 } && !gone.Contains(Short(x.Id))).OrderBy(x => !x.Strong).ThenBy(x => board.Any(o => o.Bounty.Cause == x.Bounty.Cause)).ToList();
            if (was is not null && !over.Contains(was.Key) && (was.Strong || good.All(x => !x.Strong)))
                board.Add(was);
            else if ((good.Select(x => Post(chance, x, released)).FirstOrDefault(x => x is not null) ?? Draw(chance, land, released, gone, done).FirstOrDefault(x => x.Bounty.Kind == kind)) is { } next)
                board.Add(next);
        }
        return board;
    }

    /// <summary>What a matter is kept by in the database.</summary>
    public static string Short(string id) => id.Length > 64 ? id[..64] : id;

    static bool Fine(int most, params string[] texts) => texts.All(x => x is { Length: > 0 } && x.Length <= most && !x.Contains('{'));

    /// <summary>Makes a notice of a draft and settles what it pays, or null if it won't do.</summary>
    public Posted Post(Random chance, Notice draft, int released)
    {
        var x = draft.Bounty;
        if (!Fine(80, x.Giver, x.Cause) || !Fine(20, x.Soul) || x.At is { Length: > 40 } || x.Place is { Length: > 160 })
            return null;
        x = x with { Step = Math.Clamp(x.Step, 1, 3) };
        if (Book.Written.FirstOrDefault(o => o.Id == draft.Id) is { } written)
            return written.From > released || written.Kind != x.Kind ? null : Up(written with { Giver = x.Giver, Cause = x.Cause, Soul = x.Soul, At = x.At, Place = x.Place, Step = x.Step });
        if (draft.DeckOf is not null)
        {
            if (x.Wants is null || x.Notice is null || CardOf(chance, draft.DeckOf, released) is not { } card)
                return null;
            string Put(string text) => text?.Replace("{card}", card);
            x = x with { Notice = Put(x.Notice), Name = Put(x.Name), Thanks = Put(x.Thanks), Wants = new Wants(x.Wants.Count, card) };
        }
        if (!Fine(400, x.Notice) || !Fine(140, x.Name, x.Thanks))
            return null;
        switch (x.Kind)
        {
            case Hunt:
                if (Book.Of(x.Creature) is not { } creature || creature.From > released || !Marks.Contains(x.Mark) || !Fine(140, x.Title, x.Greet, x.Beaten))
                    return null;
                var strength = Strong(creature, x.Mark);
                return Up(x with { From = creature.From, Strength = strength, Reward = Pays(strength) });
            case Fetch:
                if (!Fine(140, x.Look, x.Joke, x.Found, x.At) || x.Picture is null || x.Where != "open" && !Places.Contains(x.Where))
                    return null;
                return Up(x with { Reward = new(x.Where switch { "dungeon" => 90, "house" => 60, _ => 75 }) });
            case Collect:
                return x.Wants is { Count: > 0 and <= 8 } ? Up(x with { Reward = new(15) }) : null;
            default:
                return null;
        }
        Posted Up(Bounty b) => new($"{Short(draft.Id)}-{Guid.NewGuid().ToString("N")[..8]}", b with { Id = Short(draft.Id) }, Sought(Settle(chance, b.Reward, released), b)) { Strong = draft.Strong };
    }

    /// <summary>A card somebody plays that one can come by: no land, and not a rare one unless there is nothing else.</summary>
    string CardOf(Random chance, string who, int released)
    {
        var deck = BountyBook.Book.Of(who) is null ? HallPlayers.All.FirstOrDefault(x => x.Name == who)?.At(released).Deck : Rivals.At(who, released)?.Deck;
        var all = (deck ?? []).Where(x => pool.Card(x.Name) is { } card && !card.Types.Contains("Land") && calendar.IsOut(x.Name, released)).Select(x => x.Name).ToList();
        var easy = all.Where(x => pool.Card(x).Rarity is "common" or "uncommon").ToList();
        return all.Count == 0 ? null : Pick(chance, easy.Count > 0 ? easy : all);
    }

    /// <summary>The tiny are a little weaker than they were, and the giant a little stronger.</summary>
    static int Strong(Creature creature, string mark) => Math.Clamp(creature.Strength + mark switch { "giant" => 1, "tiny" => -1, _ => 0 }, 1, 5);
    static BountyReward Pays(int strength) => strength switch { 1 => new(35), 2 => new(55), 3 => new(85, "uncommon"), 4 => new(120, "uncommon"), _ => new(160, "rare") };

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
        var strength = Strong(creature, mark);
        return new Bounty
        {
            Id = "made-hunt", Kind = Hunt, From = creature.From, Creature = creature.Name, Name = name, Title = Pick(chance, words.Titles), Mark = mark, Strength = strength, Giver = Pick(chance, Book.Givers),
            Notice = Capital(Pick(chance, words.Notices).Replace("{creature}", creature.Name).Replace("{name}", name)),
            Greet = Pick(chance, words.Greet), Beaten = Pick(chance, words.Beaten), Thanks = Pick(chance, words.Thanks),
            Reward = Pays(strength),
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
            && (wants.Rarity is null || wants.Rarity == rarity) && (wants.NameHas is null || card.Name.Contains(wants.NameHas, StringComparison.OrdinalIgnoreCase)) && (wants.Artist is null || Artist(card.Name) == wants.Artist)
            && (wants.Set is null || calendar.Sets.FirstOrDefault(x => x.Code == copy.Set)?.Name == wants.Set);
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
