using System.Text.Json;

namespace MTGWorld.Server;

/// <summary>What a bounty is said to pay: coins, a card of a rarity, packs.</summary>
public sealed record BountyReward(int Coins, string Card = null, int Pack = 0);

/// <summary>What a card must be to be taken: all that is given has to hold. Either <see cref="Card"/> by its name, or the rest.</summary>
public sealed record Wants(int Count, string Card = null, string Color = null, string Type = null, string Subtype = null, string Rarity = null, string NameHas = null, string Artist = null, bool Different = false, string Set = null);

/// <summary>
/// A bounty as the client writes it (src/world/bounties/written.ts): a creature to be beaten (hunt), a thing to be brought
/// back (fetch) or cards to be handed over (collect). What isn't of its kind is null.
/// </summary>
public sealed record Bounty
{
    public string Id { get; init; }
    public string Kind { get; init; }
    /// <summary>The place of the set from which on it may be offered.</summary>
    public int From { get; init; }
    public string Name { get; init; }
    public string Giver { get; init; }
    public string Notice { get; init; }
    public string Thanks { get; init; }
    public BountyReward Reward { get; init; }

    public string Creature { get; init; }
    public string Title { get; init; }
    public string Mark { get; init; }
    public int Strength { get; init; }
    public string Greet { get; init; }
    public string Beaten { get; init; }

    public string Where { get; init; }
    public string Look { get; init; }
    public JsonElement? Picture { get; init; }
    public string Joke { get; init; }
    public string Found { get; init; }

    public Wants Wants { get; init; }

    /// <summary>Of one with a cause in the player's own world: what that is, who of the town hung it up, where one is to go and how that is said, and which it is of a chain.</summary>
    public string Cause { get; init; }
    public string Soul { get; init; }
    public string At { get; init; }
    public string Place { get; init; }
    public int Step { get; init; }
}

/// <summary>
/// A notice as the page would have it (src/world/bounties/causes.ts), which alone knows what goes on in the player's world and who lives there. What it
/// pays isn't its affair, nor how strong a creature is, nor which card of the deck of <see cref="DeckOf"/> it asks for. A strong one is news.
/// </summary>
public sealed record Notice(string Id, bool Strong, Bounty Bounty, string DeckOf = null);

/// <summary>
/// What a bounty pays, down to the very card, as it was settled when it was pinned up. For cards handed over it pays by what they
/// are worth: <see cref="Share"/> hundredths of it, and the coins on top.
/// </summary>
public sealed record BountyPrize(int Coins, string Card = null, string Set = null, bool Foil = false, string Pack = null, string PackName = null, int Share = 0)
{
    public bool Foil { get; init; } = Foil && Condition.Foils;

    public int For(int worth) => Coins + worth * Share / 100;
}

/// <summary>A bounty as it hangs on a board: once it is taken, or anything like it, it goes by its key.</summary>
public sealed record Posted(string Key, Bounty Bounty, BountyPrize Prize)
{
    /// <summary>Whether it is news: then it isn't taken down for something that is.</summary>
    public bool Strong { get; init; }
}

/// <summary>What the client knows of creatures and the server would not: who roams where, how strong, and how much life one of them has at the most.</summary>
public sealed record Creature(string Name, int From, int[] Home, int Strength, int Life);

/// <summary>Everything written of bounties, and the words others are made of (tools/bounties.ts in the client writes it from src/world/bounties).</summary>
public sealed record BountyBook(Bounty[] Written, string[] Names, string[] Givers, Dictionary<string, MadeHunt> MadeHunts, LostAgain LostAgain, MadeCollection[] MadeCollections, Creature[] Creatures)
{
    static readonly Lazy<BountyBook> Read = new(() =>
    {
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Bounties", "bounties.json"));
        return JsonSerializer.Deserialize<BountyBook>(file, JsonSerializerOptions.Web);
    });
    public static BountyBook Book => Read.Value;

    readonly Dictionary<string, Creature> _creatures = Creatures.ToDictionary(x => x.Name);
    public Creature Of(string creature) => _creatures.GetValueOrDefault(creature ?? "");
}

public sealed record MadeHunt(string[] Titles, string[] Notices, string[] Greet, string[] Beaten, string[] Thanks);
public sealed record LostAgain(string Name, string[] Notices, string[] Found, string[] Thanks);
public sealed record MadeWants(int Count, string Type = null, string Rarity = null, bool Different = false, bool AnyColor = false);
public sealed record MadeCollection(string Name, string Notice, string Thanks, MadeWants Wants, int Coins, string Card = null);
