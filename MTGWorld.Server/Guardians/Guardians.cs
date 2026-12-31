using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Play;

namespace MTGWorld.Server;

/// <summary>
/// The fourteen, and what each of them duels with once so many sets are out. A deck was written for a whole stage of the game,
/// and nothing may show a card of a set that isn't out: until it is, another of its color, kind and cost that is about as good
/// stands in for it, and for a land a basic one. Only the cheat is exempt. That is what makes it one.
/// </summary>
public sealed class Guardians(CardPool pool, CardCatalog catalog, DeckCatalog decks, Market market, ICalendar calendar)
{
    /// <summary>The set of the last guardian to be beaten. Any after that comes out for what else a player does.</summary>
    public const int Exodus = 14;

    public static readonly Guardian[] All = [.. PassesGuardians.All, .. KeepsGuardians.All];
    /// <summary>Those who lodge in the keeps, who are none of the fourteen but are met, dueled and fitted out the same way.</summary>
    public static readonly Guardian[] Lodgers = MTGWorld.Server.Lodgers.All;
    static readonly Dictionary<string, Guardian> ByKey = All.Concat(Lodgers).ToDictionary(x => x.Key);
    public static Guardian Of(string key) => ByKey.GetValueOrDefault(key ?? "") ?? throw new RefusedException("Nobody of that name stands guard.");

    /// <summary>What a duel with one is called among a player's duels, and whose it was by that.</summary>
    public const string Prefix = "guardian/";
    public static Guardian Named(string rival) => rival?.StartsWith(Prefix) == true ? ByKey.GetValueOrDefault(rival[Prefix.Length..]) : null;

    /// <summary>Early (0) while fewer than four sets have followed the first, late (2) from Mirage on.</summary>
    public static int Stage(int released) => released < 4 ? 0 : released < 9 ? 1 : 2;
    public static GuardianStage At(Guardian x, int released) => Stage(released) switch { 0 => x.Early, 1 => x.Middle, _ => x.Late };

    /// <summary>Who stands in for whom if they can, before the ratings are asked, which don't know that a deck of burn wants to burn.</summary>
    static readonly Dictionary<string, string[]> Before = """
        Chain Lightning: Lightning Bolt, Disintegrate | Incinerate: Chain Lightning, Lightning Bolt, Disintegrate, Fireball | Lava Burst: Disintegrate, Fireball | Kaervek's Torch: Fireball, Disintegrate
        Erhnam Djinn: Giant Spider, War Mammoth | Argothian Pixies: Scryb Sprites | Whirling Dervish: Elvish Archers, Grizzly Bears | Kird Ape: Goblin Balloon Brigade, Grizzly Bears | Rabid Wombat: Cockatrice
        Serendib Efreet: Phantom Monster | Flying Men: Merfolk of the Pearl Trident | Azure Drake: Phantom Monster | Boomerang: Unsummon | Force of Will: Counterspell, Power Sink | Lat-Nam's Legacy: Braingeyser, Unsummon | Binding Grasp: Control Magic, Steal Artifact | Ray of Command: Unsummon
        Juzám Djinn: Bog Wraith | Dark Banishing: Terror, Paralyze | Hymn to Tourach: Drain Life, Mind Twist | Contagion: Pestilence, Drain Life | Diabolic Edict: Terror, Dark Banishing
        Thunder Spirit: White Knight, Pearled Unicorn | Osai Vultures: Mesa Pegasus | Exile: Swords to Plowshares, Disenchant | Kismet: Icy Manipulator | Spirit Link: Holy Strength | Icatian Town: Crusade | Jasmine Boreal: Pearled Unicorn, Giant Spider
        Su-Chi: Clockwork Beast, Obsianus Golem | Yotian Soldier: Living Wall | Aeolipile: Rod of Ruin, Lightning Bolt | Serrated Arrows: Rod of Ruin, Icy Manipulator | Fellwar Stone: Celestial Prism | Nature's Lore: Wild Growth, Regrowth | Phyrexian War Beast: Clay Statue, Juggernaut, Obsianus Golem
        Dragon Engine: Clay Statue, Juggernaut, Obsianus Golem | Sir Shandlar of Eberyn: Craw Wurm | Jester's Cap: The Hive, Jayemdae Tome
        """.Split(['|', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToDictionary(x => x[..x.IndexOf(':')], x => x[(x.IndexOf(':') + 2)..].Split(", "));

    readonly Ratings _ratings = new(pool, catalog, decks, market);
    readonly System.Collections.Concurrent.ConcurrentDictionary<(string, int), Rival> _fitted = [];

    /// <summary>One of them as an opponent, with a deck of cards that are out.</summary>
    public Rival Fitted(Guardian x, int released) => _fitted.GetOrAdd((x.Key, Math.Min(released, Exodus)), _ => Fit(x, released));

    /// <summary>How they begin, for the match.</summary>
    public static Challenge Challenge(Guardian x, int released, string place)
    {
        var a = At(x, released).Ahead;
        return new Challenge(Prefix + x.Key, x.Name, 5, 20, Balance.Guardian, a.Life, new SeatAhead(a.Lands, a.Cards, a.Play ?? []), a.House is null ? null : [a.House], place);
    }

    Rival Fit(Guardian x, int released)
    {
        var stage = At(x, released);
        var deck = new Rival(x.Name, stage.DeckName, stage.Deck).Deck;
        var kept = deck.Where(c => calendar.IsOut(c.Name, released)).ToDictionary(c => c.Name, c => c.Count);
        string[] own = [.. deck.Where(c => Starters.IsFree(c.Name)).OrderByDescending(c => c.Count).Select(c => c.Name)];
        // One who plays no color is as well served by any land as by another, and takes some of each.
        string[] basics = own.Length > 0 ? own : ["Island", "Mountain", "Plains", "Swamp", "Forest"];
        var lands = 0;
        // One of everything stays one of everything.
        var most = deck.All(c => c.Count == 1 || Starters.IsFree(c.Name)) ? 1 : 4;
        foreach (var gone in deck.Where(c => !calendar.IsOut(c.Name, released)))
        {
            var left = gone.Count;
            if (pool.Card(gone.Name).Types.Contains("Land"))
            {
                // Two colors have as many of the one as of the other in their place.
                for (; left > 0; left--)
                    Add(basics[lands++ % basics.Length], 1);
                continue;
            }
            foreach (var name in Before.GetValueOrDefault(gone.Name, []).Where(c => calendar.IsOut(c, released)).Concat(StandIns(gone.Name, released)))
            {
                var some = Math.Min(left, most - kept.GetValueOrDefault(name));
                if (some > 0)
                    Add(name, some);
                if ((left -= Math.Max(0, some)) == 0)
                    break;
            }
            if (left > 0)
                Add(basics[0], left);
        }
        return new Rival(Prefix + x.Key, stage.DeckName, string.Join("; ", kept.Select(c => $"{c.Value} {c.Key}")));

        void Add(string name, int count) => kept[name] = kept.GetValueOrDefault(name) + count;
    }

    /// <summary>The cards that are out and might be played in place of one that isn't, the best match first.</summary>
    IEnumerable<string> StandIns(string name, int released)
    {
        var (was, rated) = (pool.Card(name), _ratings.Of(name));
        return market.Values.Where(x => x.Price > 0 && !x.Joke && calendar.IsOut(x.Name, released)).Select(x => pool.Card(x.Name))
            .Where(x => x is not null && !x.Types.Contains("Land") && x.Types.Contains("Creature") == was.Types.Contains("Creature") && x.Colors.ToHashSet().SetEquals(was.Colors) && Math.Abs(x.ManaValue - was.ManaValue) <= 2)
            .Select(x => (x.Name, Off: Math.Abs(_ratings.Of(x.Name).Score - rated.Score) + Math.Max(1.1 * (x.ManaValue - was.ManaValue), 0.7 * (was.ManaValue - x.ManaValue)) + (x.Types.ToHashSet().SetEquals(was.Types) ? 0 : 0.5)))
            .OrderBy(x => x.Off).ThenBy(x => x.Name, StringComparer.Ordinal).Select(x => x.Name);
    }
}
