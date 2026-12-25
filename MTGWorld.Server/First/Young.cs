namespace MTGWorld.Server;

/// <summary>
/// The decks of the little ones met in the first minutes of a new game (the client's src/world/first/cast.ts, by the same names), one in
/// each color. More than half of every deck is land, and the rest is what somebody small would put in one: the big ones, and what looks nice.
/// Whatever they stake is of the player's own color and good enough for their deck. They roam nowhere, and count among no set's creatures.
/// </summary>
public static class Young
{
    public static readonly IReadOnlyList<Rival> All =
    [
        new("Lion Cub", "Roar Practice", "4 Pearled Unicorn; 2 Mesa Pegasus; 1 Serra Angel; 1 Northern Paladin; 2 Holy Strength; 4 Healing Salve; 2 Guardian Angel; 24 Plains"),
        new("Crown Prince of Atlantis", "I Shall Be King", "4 Merfolk of the Pearl Trident; 1 Lord of Atlantis; 2 Sea Serpent; 1 Water Elemental; 2 Phantom Monster; 2 Flight; 2 Jump; 2 Twiddle; 24 Island"),
        new("Baron's Nephew", "Past My Bedtime", "4 Scathe Zombies; 1 Frozen Shade; 2 Bog Wraith; 1 Sengir Vampire; 2 Unholy Strength; 3 Fear; 3 Raise Dead; 24 Swamp"),
        new("Shivan Hatchling", "Hot! Hot! Hot!", "3 Mons's Goblin Raiders; 2 Gray Ogre; 4 Hill Giant; 1 Dragon Whelp; 1 Stone Giant; 3 Firebreathing; 2 Burrowing; 24 Mountain"),
        new("Bear Cub", "All the Big Ones", "3 Grizzly Bears; 2 War Mammoth; 2 Ironroot Treefolk; 3 Craw Wurm; 2 Giant Growth; 2 Web; 2 Stream of Life; 24 Forest"),
    ];

    static readonly Dictionary<string, Rival> ByName = All.ToDictionary(x => x.Name);
    public static Rival Of(string name) => ByName.GetValueOrDefault(name);
}
