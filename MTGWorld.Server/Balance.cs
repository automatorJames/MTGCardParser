using MTGDuel.Server.Decks;
using MTGDuel.Server.Play;

namespace MTGWorld.Server;

/// <summary>What one side of a duel begins with, as the screen before it tells: life, basic lands and other permanents in play, cards more in hand.</summary>
/// <param name="Worn">Equipment with a rule of its own (<see cref="Gear"/>), by name.</param>
public sealed record SideView(int Life, int Lands, int Cards, IReadOnlyList<string> InPlay, IReadOnlyList<string> Worn = null)
{
    public SeatAhead Ahead() => Lands > 0 || Cards > 0 || InPlay.Count > 0 || Worn is { Count: > 0 } ? new SeatAhead(Lands, Cards, InPlay, Worn) : null;

    public static SideView Of(SeatSetup seat, int usual) => new(seat.Life ?? usual, seat.Ahead?.Lands ?? 0, seat.Ahead?.Cards ?? 0, seat.Ahead?.InPlay ?? [], seat.Ahead?.Worn);
}

/// <summary>
/// The numbers duels are played by, all in one place. tools/world/scales plays the decks against one another by them, to see
/// how long the games are and how hard.
/// </summary>
public static class Balance
{
    /// <summary>The kinds of duel (<see cref="Challenge.Kind"/>). One that isn't known here is played as on the road; for <see cref="Fun"/> neither stakes a card.</summary>
    public const string Road = "road", Guardian = "guardian", Night = "night", Fun = "fun";

    /// <summary>A mage's life on the road, and for how many towns at most they have one more each.</summary>
    public const int RoadLife = 8, MostLinks = 5;

    /// <summary>How many basic lands of their own library both sides have in play as a duel on the road begins, unless the player would rather begin with none (<see cref="WorldStore.RoadLands"/>).</summary>
    public const int RoadLands = 2;

    /// <summary>What towns do for whoever goes to a guardian: with a link to one of them there is a card more in hand, with so many another, and with so many a land out already.</summary>
    public const int SecondCardLinks = 3, LandLinks = 5;

    /// <summary>The life of a whole game, as guardians, tournaments and drafts are played.</summary>
    public const int TableLife = 20;

    /// <summary>The life a creature duels with, by that of its body (10 to 40).</summary>
    public static int CreatureLife(int life) => 4 + (int)Math.Round(Math.Clamp(life, 1, 60) / 4.0, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Burn that can go to the face in the first turns, and for how much. Three Bolts are a newcomer's eight life, and nothing to be done about it, so
    /// nobody met on the road has as much of it as that in the whole deck (RivalTests): two Bolts, or one and a Blast. Guardians and tables are played with twenty life, and are free to burn.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, int> QuickBurn = new Dictionary<string, int>
    {
        ["Lightning Bolt"] = 3, ["Chain Lightning"] = 3, ["Incinerate"] = 3, ["Hammer of Bogardan"] = 3, ["Carbonize"] = 3, ["Fiery Temper"] = 3, ["Urza's Rage"] = 3, ["Black Vise"] = 3,
        ["Psionic Blast"] = 4, ["Fireblast"] = 4, ["Rhystic Lightning"] = 4, ["Goblin Grenade"] = 5, ["Shock"] = 2, ["Seal of Fire"] = 2, ["Firebolt"] = 2, ["Kindle"] = 2, ["Flame Burst"] = 2,
        ["Scorching Lava"] = 2, ["Guerrilla Tactics"] = 2, ["Parch"] = 2, ["Tribal Flames"] = 2, ["Scent of Cinder"] = 2, ["Aeolipile"] = 2, ["Assault // Battery"] = 2,
        // Those after Scourge.
        ["Shrapnel Blast"] = 5, ["Galvanic Blast"] = 4, ["Boros Charm"] = 4, ["Heartfire"] = 4, ["Improvised Club"] = 4, ["Stoke the Flames"] = 4, ["Lava Spike"] = 3,
        ["Lightning Helix"] = 3, ["Rift Bolt"] = 3, ["Shard Volley"] = 3, ["Skullcrack"] = 3, ["Bump in the Night"] = 3, ["Searing Spear"] = 3, ["Volcanic Hammer"] = 3,
        ["Lightning Strike"] = 3, ["Collateral Damage"] = 3, ["Atarka's Command"] = 3, ["Incendiary Flow"] = 3, ["Wizard's Lightning"] = 3, ["Roil Eruption"] = 3,
        ["Vibrant Outburst"] = 3, ["Stingerquill Charm"] = 3, ["No Admittance"] = 3, ["Pyrite Spellbomb"] = 2, ["Magma Jet"] = 2, ["Glacial Ray"] = 2, ["Surging Flame"] = 2,
        ["Sudden Shock"] = 2, ["Tarfire"] = 2, ["Punishing Fire"] = 2, ["Burst Lightning"] = 2, ["Arc Trail"] = 2, ["Pillar of Flame"] = 2, ["Wild Slash"] = 2,
        ["Reality Hemorrhage"] = 2, ["Omen of the Forge"] = 2, ["Play with Fire"] = 2, ["Sacred Fire"] = 2, ["Ranger's Firebrand"] = 2, ["Slick Sequence"] = 2,
        ["Channeled Dragonfire"] = 2, ["Plasma Bolt"] = 2, ["Boulder Dash"] = 2, ["Tome Blast"] = 2, ["Stinging Vitriol"] = 2,
    };
    public const int MostQuickBurn = RoadLife - 1;
    public static int Burns(IEnumerable<DeckEntry> deck) => deck.Sum(x => x.Count * QuickBurn.GetValueOrDefault(x.Name));

    /// <summary>What the player and who they play begin with.</summary>
    /// <param name="links">With how many towns the player has a link.</param>
    /// <param name="road">How many lands both have in play on the road, by the player's choice (<see cref="WorldStore.RoadLands"/>).</param>
    public static (SideView Yours, SideView Theirs) Sides(Challenge with, int links, int road = RoadLands)
    {
        var (lands, cards, inPlay) = (with.Ahead?.Lands ?? 0, with.Ahead?.Cards ?? 0, with.Ahead?.InPlay ?? []);
        return with.Kind == Guardian
            ? (new(with.Carried ?? TableLife, links >= LandLinks ? 1 : 0, (links >= 1 ? 1 : 0) + (links >= SecondCardLinks ? 1 : 0), []), new(TableLife + Math.Clamp(with.More, -10, 40), lands, cards, inPlay))
            : (new(with.Carried ?? RoadLife + Math.Clamp(links, 0, MostLinks), road, 0, []), new(CreatureLife(with.Life) + Math.Clamp(with.More, 0, 40), road + lands, cards, inPlay));
    }
}
