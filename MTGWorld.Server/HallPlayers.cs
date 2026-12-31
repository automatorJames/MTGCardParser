using System.Text.RegularExpressions;

namespace MTGWorld.Server;

/// <summary>
/// The townsfolk who sit at the tables of a card shop: what sort of player each is, and what they play. Who of a town is which, and what they
/// say, is the client's (src/world/rooms/regulars.ts), by the same names.
/// </summary>
public static class HallPlayers
{
    const int Antiquities = 2, IceAge = 6, Visions = 10, Tempest = 12, Exodus = 14, Saga = 15;

    public static readonly IReadOnlyList<Waylayer> All =
    [
        new("Goblin's Nephew", "My Uncle's Raiders", "4 Mons's Goblin Raiders; 3 Goblin Balloon Brigade; 2 Goblin King; 4 Ironclaw Orcs; 3 Hurloon Minotaur; 3 Hill Giant; 2 Lightning Bolt; 2 Disintegrate; 17 Mountain",
            (IceAge, "2 Incinerate for 2 Lightning Bolt"), (Exodus, "3 Raging Goblin for 3 Goblin Balloon Brigade")),
        new("Patient Angler", "It Was This Big", "4 Merfolk of the Pearl Trident; 2 Lord of Atlantis; 3 Sea Serpent; 3 Phantom Monster; 2 Prodigal Sorcerer; 2 Water Elemental; 3 Unsummon; 2 Flight; 2 Phantasmal Terrain; 17 Island",
            (Visions, "3 Man-o'-War for 3 Unsummon"), (Tempest, "2 Wind Drake for 2 Flight")),
        new("Sunday Knight", "Chivalry, Weather Permitting", "3 White Knight; 4 Pearled Unicorn; 3 Benalish Hero; 3 Mesa Pegasus; 1 Serra Angel; 2 Samite Healer; 2 Holy Strength; 2 Castle; 2 Swords to Plowshares; 1 Healing Salve; 17 Plains",
            (Visions, "2 Longbow Archer for 2 Benalish Hero"), (Saga, "2 Pegasus Charger for 2 Mesa Pegasus")),
        new("Night-Shift Baker", "Rises Before Dawn", "4 Scathe Zombies; 2 Zombie Master; 3 Drudge Skeletons; 2 Bog Wraith; 2 Frozen Shade; 2 Plague Rats; 2 Black Knight; 2 Terror; 2 Drain Life; 2 Raise Dead; 17 Swamp",
            (Tempest, "2 Gravedigger for 2 Raise Dead")),
        new("Keeper of Large Pets", "Sit. Stay. Trample.", "4 Grizzly Bears; 2 Llanowar Elves; 3 Giant Spider; 3 War Mammoth; 3 Craw Wurm; 3 Ironroot Treefolk; 3 Giant Growth; 1 Gaea's Liege; 1 Hurricane; 17 Forest",
            (Tempest, "2 Trained Armodon for 2 Grizzly Bears")),
        new("Owner of One Dragon", "She Is in Here Somewhere", "1 Shivan Dragon; 4 Wall of Stone; 3 Hurloon Minotaur; 3 Hill Giant; 2 Fire Elemental; 2 Earth Elemental; 2 Stone Giant; 2 Dragon Whelp; 2 Lightning Bolt; 2 Fireball; 17 Mountain",
            (IceAge, "1 Incinerate for 1 Lightning Bolt")),
        new("Person with a Theory", "It Works on Paper", "2 Juggernaut; 3 Obsianus Golem; 2 Clockwork Beast; 2 Living Wall; 1 Icy Manipulator; 1 Rod of Ruin; 2 Prodigal Sorcerer; 3 Phantom Monster; 2 Air Elemental; 1 Mahamoti Djinn; 2 Clone; 2 Unsummon; 17 Island",
            (Antiquities, "1 Clockwork Avian for 1 Clockwork Beast"), (Visions, "2 Man-o'-War for 2 Unsummon")),
        new("Friend of Everyone", "Everybody Gets a Turn", "3 Grizzly Bears; 3 Pearled Unicorn; 2 Scryb Sprites; 2 Mesa Pegasus; 2 Giant Spider; 2 War Mammoth; 1 Serra Angel; 2 Samite Healer; 2 Giant Growth; 2 Healing Salve; 2 Holy Strength; 9 Forest; 8 Plains",
            (Tempest, "2 Trained Armodon for 2 Grizzly Bears")),
    ];

    /// <summary>Who sits in a chair, the first to the fourth, of a town (seatIn in regulars.ts).</summary>
    public static Waylayer In(int town, int chair) => All[(town * 3 + chair * 5) % All.Count];

    /// <summary>The two with a dragon and a theory play the best.</summary>
    public static int Strength(string name) => name is "Owner of One Dragon" or "Person with a Theory" ? 3 : 2;
}

/// <summary>
/// A game at the tables of a town's card shop, for the ante as on any road. Whoever sits there plays the player once a day: their place is
/// hall/3/2/17, for the second chair in town 3 on day 17, and by that it is written down that it was played.
/// </summary>
public sealed partial class HallModule(WorldStore store) : IWorldModule
{
    public string Key => "hall";

    [GeneratedRegex(@"^hall/\d{1,6}/[1-4]/\d{1,6}$")]
    private static partial Regex Chair();

    public Challenge Meet(int player, Challenge with)
    {
        if (with.Place?.StartsWith("hall/") != true)
            return null;
        if (!Chair().IsMatch(with.Place) || HallPlayers.All.FirstOrDefault(x => x.Name == with.Rival) is not { } who)
            throw new RefusedException("There is nobody in that chair.");
        var (released, played) = store.Together(w => (w.Released(player), Played(w, player).Contains(with.Place)));
        if (played)
            throw new RefusedException("You have dueled this player today already. Come back tomorrow.");
        var foe = with.Foe?.Trim() is { Length: > 0 } name ? name[..Math.Min(name.Length, 60)] : $"The {who.Name}";
        return new Challenge(who.Name, foe, HallPlayers.Strength(who.Name), 16, Place: with.Place, Key: with.Place) { Own = who.At(released) };
    }

    static IReadOnlyList<string> Played(Work w, int player) =>
        w.Query<string>("select top 40 json_value(Detail, '$.key') from WorldDeed where PlayerId = @player and Kind = 'duel' and json_value(Detail, '$.key') like 'hall/%' order by DeedId desc", new { player });

    /// <summary>The chairs that were lately played against, each with its day.</summary>
    public object View(int player) => store.Together(w => Played(w, player)) is { Count: > 0 } all ? all : null;
}
