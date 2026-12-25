using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>
/// What a new mage sets out with: a deck of forty in their color, always the same one, and a handful of cards from
/// anywhere, never the same. The decks are made of cards printed in Alpha and Beta, sound but plain: each has one rare.
/// Colors are numbered as in the client: white, blue, black, red, green.
/// </summary>
public static class Starters
{
    public const int Coins = 200;

    /// <summary>How many cards of each rarity (common, uncommon, rare) come with the deck.</summary>
    public static readonly int[] Extras = [8, 4, 2];

    /// <summary>The most any of them may be worth: nobody throws in a Black Lotus.</summary>
    public const int Dearest = 150;

    public static readonly string[] Names = ["Order of the Lark", "Low Tide", "Things in the Fen", "Loud Neighbors", "Deep Woods"];
    public static readonly string[] Basics = ["Plains", "Island", "Swamp", "Mountain", "Forest"];

    static readonly string[] Spells =
    [
        "3 Benalish Hero; 4 Mesa Pegasus; 3 Pearled Unicorn; 3 White Knight; 2 Samite Healer; 2 Serra Angel; 2 Swords to Plowshares; 1 Disenchant; 1 Holy Strength; 1 Wall of Swords; 1 Crusade",
        "4 Merfolk of the Pearl Trident; 2 Prodigal Sorcerer; 1 Phantom Monster; 1 Air Elemental; 2 Water Elemental; 2 Sea Serpent; 1 Wall of Air; 1 Wall of Water; 1 Phantasmal Forces; 2 Unsummon; 1 Counterspell; 1 Power Sink; 1 Psionic Blast; 1 Control Magic; 1 Flight; 1 Mahamoti Djinn",
        "3 Drudge Skeletons; 3 Scathe Zombies; 2 Black Knight; 2 Frozen Shade; 2 Bog Wraith; 2 Sengir Vampire; 1 Hypnotic Specter; 3 Terror; 2 Dark Ritual; 1 Drain Life; 1 Raise Dead; 1 Nightmare",
        "2 Mons's Goblin Raiders; 2 Goblin Balloon Brigade; 2 Ironclaw Orcs; 3 Gray Ogre; 3 Hurloon Minotaur; 2 Uthden Troll; 2 Hill Giant; 1 Stone Giant; 3 Lightning Bolt; 2 Fireball; 1 Shivan Dragon",
        "3 Llanowar Elves; 3 Grizzly Bears; 2 Scryb Sprites; 3 Giant Spider; 2 War Mammoth; 2 Ironroot Treefolk; 2 Craw Wurm; 1 Thicket Basilisk; 3 Giant Growth; 1 Regrowth; 1 Force of Nature",
    ];

    /// <summary>The forty cards of a color's deck: twenty-three spells and seventeen basic lands.</summary>
    public static IReadOnlyList<DeckEntry> Deck(int color) =>
        [.. Spells[color].Split("; ").Select(x => new DeckEntry(x[(x.IndexOf(' ') + 1)..], int.Parse(x[..x.IndexOf(' ')]))), new DeckEntry(Basics[color], 17)];

    /// <summary>Cards that come free, as many as one likes: every shop keeps a box of them by the door.</summary>
    public static bool IsFree(string name) => name.Replace("Snow-Covered ", "") is var plain && (Basics.Contains(plain) || plain == "Wastes");
}
